// The map lines itself up. The game keeps a picture beside each save, taken from high above the middle of the site, and the save says how high the
// ground is. From both follows where every point of the picture lies, so it can be laid flat over the real place. Both are only ever READ.
// What is not proven is not used: the reason is shown, and the map is lined up by hand as before. Written with AI help.
//
// After a game update, look here. How it is stored (game 8bc760ee0dcf):
//   dirttown.log   "save: loaded at tick .., from <file>.save" and "save: wrote <file>.save" name the save, "site '<name>' loaded in" the site.
//                  Before that: "nx 2720 .. cellSize 0.250 blockCells 32" (cells from one side to the other along x) and "0 of 10096640 cells" (all of them)
//   <name>.save    "DIGSAVEG", then the version, 41, as a number of 4 bytes. Further on a number of 4 bytes: how many blocks follow.
//                  Each block: x and z of the block (4 bytes each, signed, in blocks of 8 m, so x * 8 is metres of the game), a kind (0, 1 or 2), two zeros,
//                  packed length, plain length (4 bytes each), then zlib. Behind it trees and rocks, of any length, so the next block is looked for.
//                  Plain: 32 rows (along z) of 32 cells (along x) of 32 bytes, eight floats. Height of the ground = float 0 + 4 + 5 + 6 + 7:
//                  the rock and four layers on it. Kinds 0 and 2 have 4096 more bytes at the end, which are not needed.
//   <name>.jpg     The camera looks straight down on the middle of the site, 55 degrees from the top of the picture to the bottom.
//                  Right in the picture is +z, up is +x. How high it hangs is not written anywhere: the outline of the site tells.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

class NoGround : Exception { public bool Later; public NoGround(string why,bool later=false) : base(why) { Later=later; } }      // Later: try the same files again

// What the game's log says about the save of a site
class GroundSource {
    public string Save="",Picture=""; public int Wide,Deep;      // metres along x and along z
    public const string None="No save of this site yet. Save your game once, then the map lines itself up.";
    public static GroundSource Find(string log,string site,string folder) {
        var l=(log ?? "").Split('\n'); int at=-1; string begin="site '"+site+"' loaded in";
        for (int i=l.Length-1;i>=0;i--) if (l[i].StartsWith(begin,StringComparison.Ordinal)) { at=i; break; }
        if (at<0) return null; int from=at-1; while (from>=0 && !Regex.IsMatch(l[from],"^site '.*' loaded in")) from--; int to=at+1; while (to<l.Length && !Regex.IsMatch(l[to],"^site '.*' loaded in")) to++;
        var s=new GroundSource(); long nx=0,all=0; string file="";
        for (int i=from+1;i<to;i++) {
            string t=l[i].TrimEnd('\r'); Match m;
            if (i<at && (m=Regex.Match(t,@"\bnx (\d{1,6}) .*?cellSize (\d+\.\d+) blockCells (\d+)")).Success) nx=m.Groups[2].Value=="0.250" && m.Groups[3].Value=="32" ? long.Parse(m.Groups[1].Value) : -1;
            else if (i<at && (m=Regex.Match(t,@"^ground scan \(init\): \d+ of (\d{1,10}) cells")).Success) all=long.Parse(m.Groups[1].Value);
            else if ((m=Regex.Match(t,@"^save: loaded at tick .* from (.+\.save)$")).Success || (m=Regex.Match(t,@"^save: wrote (.+\.save) at tick ")).Success) file=m.Groups[1].Value;
        }
        if (file=="") return null; if (nx<0) throw new NoGround(SiteGround.Changed);
        if (nx==0 || all==0 || all%nx!=0 || nx%32!=0 || all/nx%32!=0) throw new NoGround(SiteGround.Changed);
        // the log names the file, but only one in the game's own folder of saves is opened
        string who=Regex.Match(file,@"[\\/]([^\\/]+)[\\/]saves[\\/][^\\/]+\.save$").Groups[1].Value,name=Regex.Match(file,@"[^\\/]+$").Value; if (who=="" || who==".." || who==".") return null;
        s.Save=Path.Combine(Path.Combine(Path.Combine(folder,who),"saves"),name); s.Picture=Path.ChangeExtension(s.Save,".jpg"); s.Wide=(int)(nx/4); s.Deep=(int)(all/nx/4); return s;
    }
    static string Mark(string f) { var i=new FileInfo(f); return i.Exists?i.Length+"."+i.LastWriteTimeUtc.Ticks:""; }
    public string Stamp() { string a=Mark(Save),b=Mark(Picture); return a=="" || b=="" ? "" : Path.GetFileName(Save)+"|"+a+"|"+b; }
}

// The ground of a site, one height for each square metre
class SiteGround {
    public const int Version=41, Block=8;
    public const string Changed="A game update changed the save, so the map can't line itself up. Line it up by hand.", Broken="Your save could not be read completely. Line it up by hand.",
        Poor="Your save and the picture don't match well enough. Line it up by hand.", Busy="The game is saving right now. I'll try again in a moment.", NoPicture="There is no picture beside this save yet. Save your game once more.";
    public int X0,Z0,Wide,Deep; public float[] High; public bool[] Known;      // [z * Wide + x]; not known: guessed from what is around it

    public static SiteGround Read(Stream input,int wide,int deep) {
        var buf=new byte[1<<20]; int have=0,at=0; bool end=false; Action more=() => { if (at>0) { Buffer.BlockCopy(buf,at,buf,0,have-at); have-=at; at=0; } while (have<buf.Length && !end) { int n=input.Read(buf,have,buf.Length-have); if (n<=0) end=true; have+=n; } };
        more(); if (have<64 || System.Text.Encoding.ASCII.GetString(buf,0,8)!="DIGSAVEG") throw new NoGround(Broken); if (BitConverter.ToInt32(buf,8)!=Version) throw new NoGround(Changed);
        var found=new Dictionary<long,float[]>(); long count=-1; var plain=new byte[36864]; at=23; int x0=int.MaxValue,x1=int.MinValue,z0=x0,z1=x1;
        while (true) {
            if (have-at<65536 && !end) { at-=23; more(); at+=23; }
            if (at+2>=have) break;
            if (buf[at]!=0x78 || buf[at+1]!=1) { at++; continue; }
            int bx=BitConverter.ToInt32(buf,at-19),bz=BitConverter.ToInt32(buf,at-15),kind=buf[at-11],packed=BitConverter.ToInt32(buf,at-8),size=BitConverter.ToInt32(buf,at-4);
            if (kind>2 || buf[at-10]!=0 || buf[at-9]!=0 || size!=(kind==1?32768:36864) || packed<8 || packed>size+64 || Math.Abs((long)bx)>4000 || Math.Abs((long)bz)>4000 || at+packed>have || !Unpack(buf,at,packed,plain,size)) { at++; continue; }
            if (count<0) count=BitConverter.ToUInt32(buf,at-23);
            var h=new float[64];
            for (int z=0;z<32;z++) for (int x=0;x<32;x++) {
                int o=(z*32+x)*32; float v=BitConverter.ToSingle(plain,o); for (int k=4;k<8;k++) v+=BitConverter.ToSingle(plain,o+4*k);
                if (float.IsNaN(v) || Math.Abs(v)>5000) throw new NoGround(Changed); h[(z>>2)*8+(x>>2)]+=v/16;
            }
            long key=((long)bz<<32)|(uint)bx; if (found.ContainsKey(key)) throw new NoGround(Broken); found[key]=h; x0=Math.Min(x0,bx); x1=Math.Max(x1,bx); z0=Math.Min(z0,bz); z1=Math.Max(z1,bz); at+=packed+19; if (at>have) { at=have; }
        }
        if (found.Count==0) throw new NoGround(Changed); if (found.Count!=count) throw new NoGround(Broken);
        // The save has only what somebody touched. Unless that reaches all four edges, nobody knows where the site begins
        if ((x1-x0+1)*Block!=wide || (z1-z0+1)*Block!=deep) throw new NoGround(Poor);
        var g=new SiteGround { X0=x0*Block,Z0=z0*Block,Wide=wide,Deep=deep,High=new float[wide*deep],Known=new bool[wide*deep] };
        foreach (var b in found) { int ox=((int)(uint)b.Key-x0)*Block,oz=((int)(b.Key>>32)-z0)*Block; for (int z=0;z<8;z++) for (int x=0;x<8;x++) { int o=(oz+z)*wide+ox+x; g.High[o]=b.Value[z*8+x]; g.Known[o]=true; } }
        g.Guess(); return g;
    }
    static bool Unpack(byte[] from,int at,int length,byte[] to,int size) {
        try {
            using (var s=new DeflateStream(new MemoryStream(from,at+2,length-6,false),CompressionMode.Decompress)) { int n=0,k; while (n<size && (k=s.Read(to,n,size-n))>0) n+=k; if (n!=size) return false; }
            uint a=1,b=0; for (int i=0;i<size;) { int stop=Math.Min(size,i+3800); for (;i<stop;i++) { a+=to[i]; b+=a; } a%=65521; b%=65521; }
            uint sum=b<<16|a; int e=at+length-4; return sum==((uint)from[e]<<24|(uint)from[e+1]<<16|(uint)from[e+2]<<8|from[e+3]);
        } catch (InvalidDataException) { return false; }
    }
    // Ground that is not in the save lies as high as what is around it: averages of ever bigger squares, then back down
    void Guess() {
        var v=new List<float[]>(); var w=new List<float[]>(); var ws=new List<int>(); var hs=new List<int>(); v.Add((float[])High.Clone()); w.Add(Known.Select(k => k?1f:0f).ToArray()); ws.Add(Wide); hs.Add(Deep);
        while (ws[ws.Count-1]>1 || hs[hs.Count-1]>1) {
            int a=ws[ws.Count-1],b=hs[hs.Count-1],c=(a+1)/2,d=(b+1)/2; var p=v[v.Count-1]; var q=w[w.Count-1]; var n=new float[c*d]; var m=new float[c*d];
            for (int z=0;z<b;z++) for (int x=0;x<a;x++) { int o=(z>>1)*c+(x>>1); n[o]+=p[z*a+x]*q[z*a+x]; m[o]+=q[z*a+x]; } for (int i=0;i<n.Length;i++) if (m[i]>0) { n[i]/=m[i]; m[i]=Math.Min(1,m[i]); } v.Add(n); w.Add(m); ws.Add(c); hs.Add(d);
        }
        for (int l=v.Count-2;l>=0;l--) {
            int a=ws[l],b=hs[l],c=ws[l+1],d=hs[l+1]; var up=v[l+1];
            for (int z=0;z<b;z++) for (int x=0;x<a;x++) if (w[l][z*a+x]<=0) v[l][z*a+x]=At(up,c,d,(x+.5f)/2-.5f,(z+.5f)/2-.5f);
        }
        High=v[0];
    }
    static float At(float[] f,int w,int h,float x,float z) {
        x=Math.Max(0,Math.Min(w-1,x)); z=Math.Max(0,Math.Min(h-1,z)); int a=Math.Min(w-1,(int)x),b=Math.Min(h-1,(int)z),c=Math.Min(w-1,a+1),d=Math.Min(h-1,b+1); float u=x-a,v=z-b;
        return (f[b*w+a]*(1-u)+f[b*w+c]*u)*(1-v)+(f[d*w+a]*(1-u)+f[d*w+c]*u)*v;
    }
    public float Height(double x,double z) { return At(High,Wide,Deep,(float)(x-X0-.5),(float)(z-Z0-.5)); }      // in metres of the game
}

// Where the camera hung, found with the outline of the site
class GroundView {
    public double Eye,Focus,Off; public int W,H; SiteGround ground; byte[] pixels;      // Off: how far the outline is off, in metres
    public static byte[] Pixels(Bitmap b) {
        var d=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb); var all=new byte[b.Width*b.Height*3];
        try { for (int y=0;y<b.Height;y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64()+(long)y*d.Stride),all,y*b.Width*3,b.Width*3); } finally { b.UnlockBits(d); } return all;
    }
    // How far each pixel is from the edge of the site, in pixels. null: there is no site before a plain grey sky
    static float[] Edge(byte[] p,int w,int h) {
        var s=new byte[p.Length]; for (int y=0;y<h;y++) for (int x=0;x<w;x++) for (int c=0;c<3;c++) { int sum=0,n=0; for (int j=Math.Max(0,y-1);j<=Math.Min(h-1,y+1);j++) for (int i=Math.Max(0,x-1);i<=Math.Min(w-1,x+1);i++) { sum+=p[(j*w+i)*3+c]; n++; } s[(y*w+x)*3+c]=(byte)(sum/n); }
        Func<int,bool> grey=i => { int a=s[3*i],b=s[3*i+1],c=s[3*i+2],hi=Math.Max(a,Math.Max(b,c)); return hi>95 && hi-Math.Min(a,Math.Min(b,c))<22; };
        var sky=new bool[w*h]; var next=new Stack<int>(); foreach (int c in new[]{0,w-1,(h-1)*w,h*w-1}) { if (!grey(c)) return null; sky[c]=true; next.Push(c); }
        while (next.Count>0) {
            int i=next.Pop(),x=i%w,y=i/w; for (int k=0;k<4;k++) { int a=x+(k==0?1:k==1?-1:0),b=y+(k==2?1:k==3?-1:0),j=b*w+a; if (a<0 || b<0 || a>=w || b>=h || sky[j] || !grey(j)) continue; if (Math.Abs(s[3*i]-s[3*j])<=3 && Math.Abs(s[3*i+1]-s[3*j+1])<=3 && Math.Abs(s[3*i+2]-s[3*j+2])<=3) { sky[j]=true; next.Push(j); } }
        }
        // trees that lean over the edge are thin, so they are rubbed off: smaller by 5 pixels, then bigger again
        int r=Math.Max(2,h/108); var land=Spread(Spread(sky,w,h,r,true).Select(v => !v).ToArray(),w,h,r,false); if (land.Count(v => v)<w*h/20) return null;
        var outside=Distance(land,w,h); var inside=Distance(land.Select(v => !v).ToArray(),w,h); for (int i=0;i<outside.Length;i++) outside[i]=inside[i]>0?inside[i]:outside[i]; return outside;
    }
    static bool[] Spread(bool[] a,int w,int h,int r,bool rim) {      // every point that has a set one within r, to the side or up and down
        var b=new bool[w*h]; for (int y=0;y<h;y++) { int last=-r-1; for (int x=0;x<w+r;x++) { if (x<w && a[y*w+x]) last=x; if (x-r>=0 && x-last<=2*r) b[y*w+x-r]=true; } }
        var c=new bool[w*h]; for (int x=0;x<w;x++) { int last=-r-1; for (int y=0;y<h+r;y++) { if (y<h && b[y*w+x]) last=y; if (y-r>=0 && y-last<=2*r) c[(y-r)*w+x]=true; } } return c;
    }
    static float[] Distance(bool[] on,int w,int h) {
        var d=on.Select(v => v?0f:1e6f).ToArray(); const float q=1.4142f; Action<int,int,int,float> see=(i,x,j,by) => { if (d[j]+by<d[i]) d[i]=d[j]+by; };
        for (int y=0;y<h;y++) for (int x=0;x<w;x++) { int i=y*w+x; if (x>0) see(i,x,i-1,1); if (y>0) { see(i,x,i-w,1); if (x>0) see(i,x,i-w-1,q); if (x<w-1) see(i,x,i-w+1,q); } }
        for (int y=h-1;y>=0;y--) for (int x=w-1;x>=0;x--) { int i=y*w+x; if (x<w-1) see(i,x,i+1,1); if (y<h-1) { see(i,x,i+w,1); if (x<w-1) see(i,x,i+w+1,q); if (x>0) see(i,x,i+w-1,q); } } return d;
    }
    static double Part(List<double> l,double p) { return l[(int)Math.Min(l.Count-1,p*l.Count)]; }
    public static GroundView Find(SiteGround g,Bitmap picture) {
        var v=new GroundView { W=picture.Width,H=picture.Height,ground=g,pixels=Pixels(picture) }; if (v.H<270 || v.W<v.H || v.W>4096) throw new NoGround(SiteGround.Changed); v.Focus=v.H/2.0/Math.Tan(27.5*Math.PI/180);
        var edge=Edge(v.pixels,v.W,v.H); if (edge==null) throw new NoGround(SiteGround.Poor);
        var rim=new List<double[]>(); var side=new int[4]; double cx=g.Wide/2.0,cz=g.Deep/2.0;      // across, up, height, known, all from the middle of the site
        Action<int,int,int> add=(x,z,n) => { int i=z*g.Wide+x; double a=x==0?0:x==g.Wide-1?g.Wide:x+.5,b=z==0?0:z==g.Deep-1?g.Deep:z+.5; rim.Add(new[]{b-cz,a-cx,g.High[i],g.Known[i]?1:0}); if (g.Known[i]) side[n]++; };
        for (int z=0;z<g.Deep;z++) { add(0,z,0); add(g.Wide-1,z,1); } for (int x=0;x<g.Wide;x++) { add(x,0,2); add(x,g.Deep-1,3); }
        if (side.Count(n => n>=8)<3) throw new NoGround(SiteGround.Poor);
        var sure=rim.Where(p => p[3]>0).ToList(); double top=g.High.Max();
        Func<double[],double,int,int,double> off=(p,eye,a,b) => { double k=v.Focus/(eye-p[2]),x=v.W/2.0+a*k*p[0],y=v.H/2.0-b*k*p[1]; return edge[Math.Max(0,Math.Min(v.H-1,(int)y))*v.W+Math.Max(0,Math.Min(v.W-1,(int)x))]; };
        double big=Math.Max(g.Wide,g.Deep); Func<int,int,double[]> best=(a,b) => {
            double at=0,least=double.MaxValue; Action<double> look=e => { if (e<=top+big*.1) return; double sum=0; foreach (var p in sure) sum+=Math.Min(8,off(p,e,a,b)); sum/=sure.Count; if (sum<least) { least=sum; at=e; } };
            for (double e=big*.4;e<big*2+top;e+=big*.004) look(e); double mid=at; for (int i=-20;i<=20;i++) look(mid+i*big*.0004); return new[]{at,least};
        };
        var right=best(1,1); v.Eye=right[0]; if (v.Eye<=0) throw new NoGround(SiteGround.Poor);
        // The same outline turned or mirrored has to fit clearly worse. If not, this is a game with another camera
        double other=new[]{best(-1,-1)[1],best(1,-1)[1],best(-1,1)[1]}.Min(); var known=sure.Select(p => off(p,v.Eye,1,1)).OrderBy(d => d).ToList(); var far=sure.Select(p => off(p,v.Eye,1,1)*(v.Eye-p[2])/v.Focus).OrderBy(d => d).ToList(); var all=rim.Select(p => off(p,v.Eye,1,1)*(v.Eye-p[2])/v.Focus).OrderBy(d => d).ToList(); double size=v.H/540.0;
        v.Off=Part(all,.95); if (other<right[1]*1.5 || Part(known,.5)>2.5*size || Part(known,.9)>8*size || Part(far,.9)>4 || Part(all,.9)>6) throw new NoGround(SiteGround.Poor); return v;
    }
    public void ToPicture(double x,double z,out double px,out double py) { double k=Focus/(Eye-ground.Height(x,z)); px=W/2.0+k*(z-ground.Z0-ground.Deep/2.0); py=H/2.0-k*(x-ground.X0-ground.Wide/2.0); }
    // The picture as if every spot was seen from straight above. fit: where it lies
    public Bitmap Flat(out MapFit fit) {
        double k=Math.Min(2,4096.0/Math.Max(ground.Wide,ground.Deep)); int w=(int)(ground.Deep*k),h=(int)(ground.Wide*k); var b=new Bitmap(w,h,PixelFormat.Format24bppRgb); var to=new byte[w*3];
        var d=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format24bppRgb);
        try {
            var cu=new double[4]; var cv=new double[4];
            for (int y=0;y<h;y++) {
                for (int x=0;x<w;x++) {
                    double px,py; ToPicture(ground.X0+ground.Wide-(y+.5)/k,ground.Z0+(x+.5)/k,out px,out py); px-=.5; py-=.5; int a=(int)Math.Floor(px),c=(int)Math.Floor(py); Curve(px-a,cu); Curve(py-c,cv);
                    for (int n=0;n<3;n++) { double sum=0; for (int j=0;j<4;j++) { int row=Math.Max(0,Math.Min(H-1,c+j-1))*W; for (int i=0;i<4;i++) sum+=cv[j]*cu[i]*pixels[(row+Math.Max(0,Math.Min(W-1,a+i-1)))*3+n]; } to[3*x+n]=(byte)Math.Max(0,Math.Min(255,sum+.5)); }
                }
                Marshal.Copy(to,0,new IntPtr(d.Scan0.ToInt64()+(long)y*d.Stride),to.Length);
            }
        } finally { b.UnlockBits(d); }
        fit=new MapFit { Scale=1/k,Turn=Math.PI/2,X0=ground.X0+ground.Wide,Z0=ground.Z0 }; return b;
    }
    static void Curve(double t,double[] c) { c[0]=((-.5*t+1)*t-.5)*t; c[1]=(1.5*t-2.5)*t*t+1; c[2]=((-1.5*t+2)*t+.5)*t; c[3]=(.5*t-.5)*t*t; }

    // All of it, from the two files. Nothing here can change them: they are opened for reading, and the game may go on writing
    public static Bitmap Make(GroundSource s,out MapFit fit,out double off) {
        string before=s.Stamp(); if (!File.Exists(s.Save)) throw new NoGround(GroundSource.None); if (before=="") throw new NoGround(SiteGround.NoPicture,true);
        var saved=File.GetLastWriteTimeUtc(s.Save); double age=(DateTime.UtcNow-saved).TotalSeconds; bool old=File.GetLastWriteTimeUtc(s.Picture)<saved.AddSeconds(-1);      // the game writes the picture right after the save
        if (Math.Abs(age)<2 || old && age<30) throw new NoGround(SiteGround.Busy,true); if (old) throw new NoGround(SiteGround.NoPicture,true);
        try {
            SiteGround ground; using (var f=new FileStream(s.Save,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) ground=SiteGround.Read(f,s.Wide,s.Deep);
            byte[] bytes; using (var f=new FileStream(s.Picture,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) { if (f.Length>GravelPhoto.MaxBytes) throw new NoGround(SiteGround.Changed); bytes=new BinaryReader(f).ReadBytes((int)f.Length); }
            GroundView v; using (var picture=GravelPhoto.Decode(bytes,true)) v=Find(ground,picture); if (s.Stamp()!=before) throw new NoGround(SiteGround.Busy,true); off=v.Off; return v.Flat(out fit);
        }
        catch (NoGround) { if (s.Stamp()!=before) throw new NoGround(SiteGround.Busy,true); throw; }
        catch (InvalidDataException) { if (s.Stamp()!=before) throw new NoGround(SiteGround.Busy,true); throw new NoGround(SiteGround.Broken); }
        catch (IOException) { throw new NoGround(SiteGround.Busy,true); }
        catch (UnauthorizedAccessException) { throw new NoGround(SiteGround.Busy,true); }
    }
}

partial class Window {
    bool selfBusy; string selfSay="",selfSite=""; DateTime selfAt,selfLog; GroundSource selfFrom; readonly Dictionary<string,string> selfTried=new Dictionary<string,string>();
    bool SelfTold { get { return selfSay!="" && selfSite==gmSite && gmPicked==null && !gmAdding && (photo==null || photo.Auto) && !gm.ByHand.Contains(gmSite); } }
    bool SelfWaits { get { return GridActive && (handing || lining || gmDrag!=null || markHeld!=null || sketch.Count>0 || previewMap!=null || imageWaiting || gm.Locked); } }      // never while somebody works on the map
    // Looks every few seconds whether the game saved. A map that somebody lined up, or a picture they chose, is left alone unless they ask.
    void MapItself(string site,bool asked) {
        if (gm==null || selfBusy || !GridKnown(site) || !asked && DateTime.UtcNow<selfAt) return; selfAt=DateTime.UtcNow.AddSeconds(5);
        GravelPhoto was; gm.Photos.TryGetValue(site,out was); if (!asked && (was!=null && !was.Auto || gm.ByHand.Contains(site)) || SelfWaits) return;
        if (selfSite!=site) { selfSite=site; selfFrom=null; selfSay=""; selfLog=DateTime.MinValue; }
        string tried; selfTried.TryGetValue(site,out tried); string have=was!=null && was.Auto?was.Stamp:""; bool log=asked || selfFrom==null || DateTime.UtcNow>selfLog; if (log) selfLog=DateTime.UtcNow.AddSeconds(30); var from=selfFrom; string folder=Core.SavesFolder;
        selfBusy=true;
        var t=new Thread(() => {
            string why="",stamp=""; bool later=false,none=false; GravelPhoto fresh=null; Bitmap flat=null;
            try {
                if (log) { string all=""; try { all=Core.ReadShared(Path.Combine(folder,"dirttown.log")); } catch { } var found=GroundSource.Find(all,site,folder); if (found!=null) from=found; }
                if (from==null) throw new NoGround(GroundSource.None,true); stamp=from.Stamp();
                if (!asked && stamp!="" && (stamp==have || stamp==tried)) none=true;
                else { MapFit fit; double off; flat=GroundView.Make(from,out fit,out off); fresh=new GravelPhoto { Auto=true,Ready=true,Checked=true,Stamp=stamp }; fresh.Lay(fit,flat.Width,flat.Height); fresh.Store(flat); }
            }
            catch (NoGround e) { why=e.Message; later=e.Later; }
            catch (Exception e) { Problem.Note(e); why=SiteGround.Broken; fresh=null; }
            try { BeginInvoke((Action)(() => { selfBusy=false; if (selfSite==site) selfFrom=from; if (!none) SelfDone(site,was,fresh,flat,why,stamp,later,asked); if (flat!=null) flat.Dispose(); })); }
            catch (InvalidOperationException) { if (flat!=null) flat.Dispose(); }
        });
        t.IsBackground=true; t.Priority=ThreadPriority.BelowNormal; t.Start(); Invalidate();
    }
    void SelfDone(string site,GravelPhoto was,GravelPhoto fresh,Bitmap flat,string why,string stamp,bool later,bool asked) {
        if (fresh==null) {
            if (!later) selfTried[site]=stamp; if (selfSite==site) selfSay=why; if (asked && GridActive && ask==null) Ask("The map can't line itself up",why,"OK",null); Invalidate(); return;
        }
        GravelPhoto now; gm.Photos.TryGetValue(site,out now); if (now!=was || SelfWaits || !asked && gm.ByHand.Contains(site)) { try { File.Delete(fresh.FileName()); } catch { } return; }      // somebody was quicker
        selfSay=""; bool again=was!=null && was.Auto;
        if (again) { string old=was.FileName(); was.Id=fresh.Id; was.CX=fresh.CX; was.CZ=fresh.CZ; was.Size=fresh.Size; was.Turn=fresh.Turn; was.Mirrored=false; was.Checked=was.Ready=true; was.Hand=false; was.Stamp=fresh.Stamp; was.Pins.Clear(); try { File.Delete(old); } catch { } }
        else {
            bool off=gm.ByHand.Remove(site); gm.Photos[site]=fresh;
            if (asked && was!=null) Safe(() => gmUndo.Change(site,() => { },() => { gm.Photos[site]=was; if (!gm.ByHand.Contains(site)) gm.ByHand.Add(site); GridDirty(); GridSave(); ReadPhoto(); }));
        }
        gm.Used=true; GridDirty(); GridSave();
        if (!GridActive || gmSite!=site || Crew.Role=="guest") return; var picture=new Bitmap(flat); ClearPhoto(); photo=gm.Photos[site]; siteImage=picture; MakeSmaller(); FitPins(); FramePins(); LayNow(); if (!again) ShowPicture(); Invalidate();
    }
    void SelfAsk() {
        string site=gmSite; if (photo==null || photo.Auto) { MapItself(site,true); return; }
        Ask("Line this map up by itself?","This swaps your picture for the one the game made with your save, at its exact place. Zones and drawings stay. Undo brings yours back.","DO IT",() => { if (gmSite==site) MapItself(site,true); });
    }
}
