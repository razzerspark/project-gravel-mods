// Site Paint · razzerspark. Uses the Window's scaled drawing surface and focus spots.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

partial class Window {
    class RoadStamp {
        public string Name, Title;                        // Title: only for a picture
        public bool Pic { get { return Name[0]=='#'; } }
        public string Shown { get { return Pic?Title:Name[0]=='@'?Name.Substring(1).Replace("|"," · "):Lang.Of(Name); } }
        public List<Color> Own;                           // a colour for each line of a picture
        public Bitmap Drawn; public string DrawnAs;
        public int Colour;
        public List<float[]> Lines = new List<float[]>();
    }
    class RoadBook {
        public List<RoadStamp> All = new List<RoadStamp>();
        public List<Color> Colours = new List<Color>();
        Dictionary<char,List<float[]>> alphabet = new Dictionary<char,List<float[]>>();
        public RoadBook(string file) {
            var rows = File.ReadAllLines(file);
            if (rows.First() != "SP1" || rows.Last() != "end") throw new InvalidDataException();
            foreach (var row in rows.Skip(1).Take(rows.Length-2)) {
                var a = row.Split('\t');
                if (a[0]=="rgb") { Colours.Add(ColorTranslator.FromHtml("#"+a[1])); continue; }
                bool glyph = a[0]=="glyph";
                var lines = a.Skip(glyph?2:3).Select(l=>l.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray()).ToList();
                if (lines.Count<1 || lines.Count>60 || lines.Any(l=>l.Length!=(glyph?4:5) || l.Any(v=>float.IsNaN(v)||Math.Abs(v)>8) || (!glyph && l[4]<=0))) throw new InvalidDataException();
                if (glyph) alphabet.Add(a[1][0],lines);
                else if (a[0]=="stamp" && int.Parse(a[2])>=0 && int.Parse(a[2])<5)
                    All.Add(new RoadStamp {Name=a[1],Colour=int.Parse(a[2]),Lines=lines});
                else throw new InvalidDataException();
            }
            if (All.Count!=37 || Colours.Count!=5 || alphabet.Count!=40) throw new InvalidDataException();
        }
        public RoadStamp Picture(string id) {
            var rows=File.ReadAllLines(Pictures.PathOf(id)); var head=rows[0].Split('\t');
            if (head.Length!=2 || head[0]!="PIC1" || rows.Last()!="end" || rows.Length<3 || rows.Length-2>Pictures.Most) throw new InvalidDataException();
            var s=new RoadStamp {Name="#"+id,Title=head[1],Own=new List<Color>()};
            foreach (var row in rows.Skip(1).Take(rows.Length-2)) { var a=row.Split(','); if (a.Length!=6) throw new InvalidDataException(); s.Lines.Add(a.Take(5).Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray()); s.Own.Add(ColorTranslator.FromHtml("#"+a[5])); }
            return s;
        }
        public RoadStamp Words(string name) {
            var stamp=new RoadStamp {Name=name};
            var rows=name.Substring(1).Split('|');
            float y=rows.Length==2?2.4f:0;
            foreach (var row in rows) {
                if (row.Length<1 || row.Length>10 || rows.Length>2 || row.Any(c=>c!=' '&&!alphabet.ContainsKey(c))) throw new Oops("Use capitals, digits, spaces or - / ! ?");
                float n=1.55f*row.Length-.55f,w=Math.Min(.92f,3.52f/n),x=-w*n/2;
                foreach (char ch in row) {
                    if (ch!=' ') foreach (var l in alphabet[ch])
                        stamp.Lines.Add(new[]{x+l[0]*w/8,y+l[1]*.24f,x+l[2]*w/8,y+l[3]*.24f,w*.17f});
                    x+=1.55f*w;
                }
                y=0;
            }
            if (stamp.Lines.Count>60 || stamp.Lines.Count==0) throw new Oops("Shorten the sign to fit 60 strokes.");
            return stamp;
        }
    }
    RoadBook road;
    RoadStamp choiceRoad;
    List<RoadStamp> ownPics = new List<RoadStamp>(); bool ownRead;
    void ReadOwnPics() { ownPics.Clear(); foreach (var id in Pictures.Ids()) try { ownPics.Add(road.Picture(id)); } catch { } ownRead=true; }
    // folders: arrows, words, numbers, lines and signs, and what the host made. A number is painted as words of one's own, so the mod needs nothing new
    int roadFolder; const int NumbersIn=2, MineIn=4; static readonly string[] RoadFolders={"Arrows","Words","Numbers","Lines and signs","Mine"};
    readonly Dictionary<string,RoadStamp> roadNumbers=new Dictionary<string,RoadStamp>();
    RoadStamp RoadNumber(string n){RoadStamp s;string k="@"+n;if(!roadNumbers.TryGetValue(k,out s))roadNumbers[k]=s=road.Words(k);return s;}
    List<RoadStamp> RoadIn(int f){var a=road.All;return f==0?a.Take(8).ToList():f==1?a.Skip(8).Where(s=>s.Name==s.Name.ToUpperInvariant()).ToList():f==3?a.Skip(8).Where(s=>s.Name!=s.Name.ToUpperInvariant()).ToList():f==MineIn?ownPics.ToList():new List<RoadStamp>();}
    internal static string[] RoadRow(int page,bool two){return Enumerable.Range(page*10+1,10).Select(n=>two?n.ToString("00"):n.ToString()).ToArray();}
    void PickNumber(string n){if(!RoadOn("own words"))Safe(()=>Core.PutIni("site_paint","own words","true"));choiceRoad=RoadNumber(n);roadRepeat=0;Invalidate();}
    void NumberTiles(string title,string says,string[] all,float y){
        T(title,head,18,White,268,y);T(says,text,16,Grey,268+Wide(title,head,18)+14,y);
        for(int i=0;i<all.Length;i++){string n=all[i],id="sp num "+n;var s=RoadNumber(n);int x=268+i*78,w=72,t=(int)y+16;bool on=choiceRoad.Name==s.Name;Box(x,t,w,90,7,Color.FromArgb(83,66,52),on?Yellow:Hot(id)?White:Edge,on?4:1);
            float wide=s.Lines.Max(l=>Math.Max(Math.Abs(l[0]),Math.Abs(l[2]))+l[4])*2,tall=s.Lines.Max(l=>Math.Max(l[1],l[3])+l[4]),k=Math.Min((w-18)/wide,60/tall);
            var was=g.Fix(x+w/2f,t+45,true);using(var p=new Pen(road.Colours[roadColour==0?s.Colour:roadColour-1])){p.StartCap=p.EndCap=LineCap.Round;foreach(var l in s.Lines){p.Width=Math.Max(1,2*k*l[4]);g.DrawLine(p,x+w/2f+l[0]*k,t+45+tall*k/2-l[1]*k,x+w/2f+l[2]*k+.001f,t+45+tall*k/2-l[3]*k);}}g.Transform=was;
            Spot_(id,x,t,w,90,()=>PickNumber(n));}
    }
    void NumbersFolder(){
        NumberTiles("Numbers","For bays, lanes and sites",RoadRow(roadPage,false),349);NumberTiles("Vehicle numbers","The same, with a zero in front",RoadRow(roadPage,true),487);
        var own=game==null?new List<string>():game.Machines.Select(m=>Fleet.No(m.Serial)).Where(n=>n!=""&&n.Length<=10&&n.All(c=>c>='A'&&c<='Z'||c>='0'&&c<='9')).Distinct().OrderBy(n=>n,StringComparer.Ordinal).Take(10).ToList();
        if(own.Count>0)NumberTiles("From your fleet","The numbers your vehicles have now",own.ToArray(),625);
        else{T("From your fleet",head,18,White,268,625);T("Host a game, and the numbers of your vehicles show up here.",text,16.5f,Grey,268,660);}
        T("Any other number or word: click OWN WORDS.",text,16,Grey,268,790);
    }
    int roadPage,roadSize=1,roadColour,roadRepeat,roadHistory;
    string roadRun="", roadSite="", roadKey="", roadLive="";
    bool roadWords,roadUndo;
    string[] roadRows = new string[0];
    string RoadFile(string name) { return Path.Combine(Core.ModDir("site_paint"),name); }
    DateTime roadRefresh;
    string roadPath;
    void ReadRoad() {
        string path=RoadFile("stamps.txt");
        if (DateTime.UtcNow<roadRefresh && roadPath==path) return;
        roadRefresh=DateTime.UtcNow.AddMilliseconds(500);
        roadLive="";roadRows=new string[0];roadWords=roadUndo=false;
        if (road==null || roadPath!=path) {
            road=null; road=new RoadBook(path);roadPath=path;choiceRoad=road.All[0];
        }
        try {
            if((DateTime.UtcNow-File.GetLastWriteTimeUtc(RoadFile("state.txt"))).TotalSeconds>3)return;
            var s=File.ReadAllLines(RoadFile("state.txt"));
            if (s.Length!=3 || s[2]!="end" || !s[0].StartsWith("run\t") || !running) return;
            string run=s[0].Substring(4);
            var a=s[1].Split('\t');
            ulong tmp;
            if (a.Length!=6 || !ulong.TryParse(run,out tmp) || !ulong.TryParse(a[0],out tmp)) return;
            var rows=File.ReadAllLines(RoadFile("history-"+a[0]+".txt"));
            if (rows.Length<3 || rows[0]!=s[0] || rows[1]!="site\t"+a[0] || rows.Last()!="end") return;
            if (rows.Skip(2).Take(rows.Length-3).Any(l=>l.Split('\t').Length!=7)) return;
            if (run!=roadRun || roadSite!=a[0]) { roadHistory=0;roadRepeat=0;roadSize=1;roadColour=0; }
            roadRun=run;roadSite=a[0];roadKey=a[1];roadWords=a[2]=="1";roadUndo=a[3]=="1";
            roadLive=a[4];
            roadRows=rows.Skip(2).Take(rows.Length-3).Reverse().ToArray();
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    void SendRoad(string undo) {
        string run=roadRun,site=roadSite;
        roadRefresh=DateTime.MinValue;ReadRoad();
        if (roadLive=="" || run!=roadRun || site!=roadSite) throw new Oops("Wait for the host on foot.");
        string rev=(DateTime.UtcNow.Ticks-621355968000000000L).ToString(CultureInfo.InvariantCulture);
        string cmd;
        if (undo!=null) {
            if (!roadUndo) throw new Oops("The game has not noticed yet. Try again in a moment.");
            if (roadRows.Length==0 || undo!=RoadUndoId()) throw new Oops("Check the latest stamp first.");
            cmd="undo\t"+rev+"\t"+site+"\t"+undo+"\tREMOVE ALL INCLUDING HAND PAINT";
        } else {
            if (choiceRoad.Name.StartsWith("@")&&!roadWords) throw new Oops("The game has not noticed yet. Try again in a moment.");
            cmd="pick\t"+rev+"\t"+site+"\t"+choiceRoad.Name+"\t"+roadSize+"\t"+(roadColour-1)+"\t"+roadRepeat*10;
        }
        if (undo==null&&choiceRoad.Pic) { string own=choiceRoad.Name.Substring(1); File.Copy(Pictures.PathOf(own),RoadFile("pic-"+own+".txt"),true); }
        var p=RoadFile("pick.txt");var temp=p+".new";
        File.WriteAllText(temp,"run\t"+run+"\n"+cmd+"\nend\n",new UTF8Encoding(false));
        if (File.Exists(p)) File.Replace(temp,p,null); else File.Move(temp,p);
    }
    static bool RoadOn(string name) { return Core.On(Core.GetIni("site_paint",name)??"false"); }
    string RoadUndoId(){return roadRows.Length+"\t"+roadRows[0].Split('\t')[0];}
    void RoadTile(RoadStamp s,int x,int y,int w,int h,bool selected,string id) {
        Box(x,y,w,h,9,Color.FromArgb(83,66,52),selected?Yellow:Hot(id)?White:Edge,selected?4:1);
        using(var hatch=new HatchBrush(HatchStyle.Percent20,Color.FromArgb(40,0,0,0),Color.Transparent))
            g.FillRectangle(hatch,x+5,y+5,w-10,h-10);
        float height=s.Lines.Max(l=>Math.Max(l[1],l[3])+l[4]);
        float k=Math.Min((w-16)/4f,(h-36)/Math.Max(.5f,height));
        float centre=x+w/2f, bottom=y+(h-24+height*k)/2;
        if (s.Pic) {                                      // drawn once, then kept
            string as_=w+"x"+h+"@"+scale; int iw=Math.Max(1,(int)((w-10)*scale)), ih=Math.Max(1,(int)((h-34)*scale));
            if (s.DrawnAs!=as_) { if (s.Drawn!=null) s.Drawn.Dispose(); s.Drawn=new Bitmap(iw,ih); s.DrawnAs=as_; float wide=s.Lines.Max(l=>Math.Max(Math.Abs(l[0]),Math.Abs(l[2]))+l[4])*2, z=Math.Min(iw/wide,ih/height);
                using(var c=Graphics.FromImage(s.Drawn)) { c.SmoothingMode=SmoothingMode.AntiAlias; for(int i=0;i<s.Lines.Count;i++) { var l=s.Lines[i]; using(var b=new SolidBrush(s.Own[i])) c.FillRectangle(b,iw/2f+(l[0]-l[4])*z,ih/2f+(height/2-l[1]-l[4]*.9f)*z,(l[2]-l[0]+2*l[4])*z,l[4]*1.8f*z); } } }
            g.DrawImage(s.Drawn,x+5f,y+5f,w-10f,h-34f);
        } else using(var p=new Pen(road.Colours[roadColour==0?s.Colour:roadColour-1])) {
            p.StartCap=p.EndCap=LineCap.Round;
            var was=g.Fix(centre,y+(h-24)/2f,true); foreach(var l in s.Lines) {
                p.Width=Math.Max(1,2*k*l[4]);
                g.DrawLine(p,centre+l[0]*k,bottom-l[1]*k,centre+l[2]*k+.001f,bottom-l[3]*k);
            } g.Transform=was;
        }
        Box(x+4,y+h-28,w-8,24,3,Dark,null);
        T(s.Pic?s.Title:s.Name.StartsWith("@")?"Own words":s.Name,bold,15,selected?Yellow:White,x+w/2,y+h-16,1,w-15);
    }
    void RoadTabs(string id,string[] values,int current,int y,Action<int> pick) {
        int w=460/values.Length;
        for(int j=0;j<values.Length;j++){int n=j;Tab("sp "+id+n,values[n],1080+w*n,y,w-4,38,current==n,()=>{pick(n);Invalidate();});}
    }
    void RoadText() {
        if (!RoadOn("own words")) Core.PutIni("site_paint","own words","true");      // whoever writes a sign wants signs of their own
        AskLine("Own words","Use capitals, digits, spaces or - / ! ?","","NEXT",first=>{
            if(first.Contains("|"))throw new Oops("Use capitals, digits, spaces or - / ! ?");
            var a=first.Trim().ToUpperInvariant();road.Words("@"+a);
            AskLine("Second line","Leave blank for one line.","","PREVIEW",second=>{
                if(second.Contains("|"))throw new Oops("Use capitals, digits, spaces or - / ! ?");
                var b=second.Trim().ToUpperInvariant();
                choiceRoad=road.Words("@"+a+(b==""?"":"|"+b));roadRepeat=0;Invalidate();
            },false,10);
        },false,10);
    }
    void RoadPicture() {
        string f; using (var d=new OpenFileDialog {Title="Choose a picture",Filter="Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif",CheckFileExists=true}) { if (d.ShowDialog(this)!=DialogResult.OK) return; f=d.FileName; }
        TakePicture(f);
    }
    void TakePicture(string f) {
        string id=Pictures.Add(f); ReadOwnPics(); choiceRoad=ownPics.FirstOrDefault(s=>s.Name=="#"+id)??choiceRoad; roadRepeat=0; roadFolder=MineIn; roadPage=Math.Max(0,ownPics.IndexOf(choiceRoad))/12; Say("Added. This is how it will look on the ground."); Invalidate();
    }
    // the name of this page and mod in the colours of the spray cans, letter by letter, so that it stands out
    static readonly Color[] Cans = { Color.FromArgb(255,92,77), Color.FromArgb(255,150,40), Color.FromArgb(255,208,40), Color.FromArgb(110,214,96), Color.FromArgb(72,184,255), Color.FromArgb(206,120,255) };
    float Sprayed(string s, Face f, float px, float x, float middle, float room = 0) {
        s = Fit(s, f, ref px, room); int n = 0; for (int i = 0; i < s.Length; i++) { if (s[i] == ' ') continue; float at = i == 0 ? 0 : Raw(s.Substring(0, i + 1), f, px) - Raw(s.Substring(i, 1), f, px); g.Put(s.Substring(i, 1), f, px, Cans[n++ % Cans.Length], x + at, middle, 0, Tight); }
        return x + Raw(s, f, px);
    }
    void Steps(bool live) {                               // the whole thing in three short steps
        string[] t={"Pick a stamp","Press USE STAMP",live?Lang.Of("In the game, on foot: face the way to paint, press [key] twice").Replace("[key]",roadKey):"In the game: host, and get out on foot"}; float x=267;
        for(int i=0;i<3;i++){ Box(x,238,28,28,6,i==2&&!live?Orange:Yellow,null); T((i+1).ToString(),bold,17,Dark,x+14,252,1); x+=38; string s=Lang.Of(t[i]); T(s,bold,17.5f,i==2&&!live?Orange:White,x,252); x+=Raw(s,bold,17.5f)+34; }
    }
    bool RoadKeys(Keys k) {
        if(page!="paint" || ask!=null || busy) return false;
        var list=spots.Where(s=>s.Id.StartsWith("sp ")).ToList();
        if(list.Count==0)return false;
        int pos=list.FindIndex(s=>s.Id==focus);
        if(k==Keys.Tab || k==(Keys.Shift|Keys.Tab)) {
            int step=k==Keys.Tab?1:-1;
            focus=list[pos<0?(step==1?0:list.Count-1):(pos+step+list.Count)%list.Count].Id;
            Invalidate();return true;
        }
        if(pos>=0 && (k==Keys.Enter || k==Keys.Space)){list[pos].Do();Invalidate();return true;}
        return false;
    }
    string RoadName(string n) { if (n!=""&&n[0]=='#') { var s=ownPics.FirstOrDefault(p=>p.Name==n); return s!=null?s.Title:Lang.Of("Own picture"); } return n.StartsWith("@")?n.Substring(1).Replace("|"," · "):Lang.Of(n); }
    void SitePaintPage() {
        Title("SITE PAINT",1370,true);Hollow("sp back","BACK",1390,175,163,46,16,Back);
        try {ReadRoad();} catch(Exception){road=null;}
        if(road!=null&&!ownRead)ReadOwnPics();
        if(road==null){T("Check the Site Paint stamp file.",text,19,Orange,267,260);return;}
        bool live=roadLive!="";
        Steps(live); var tiles=RoadIn(roadFolder); int pages=roadFolder==NumbersIn?10:Math.Max(1,(tiles.Count+11)/12); if(roadPage>=pages)roadPage=pages-1;
        for(int f=0;f<RoadFolders.Length;f++){int n=f;Tab("sp folder "+f,RoadFolders[f].ToUpperInvariant(),268+f*155,274,149,46,roadFolder==f,()=>{roadFolder=n;roadPage=0;Invalidate();});}
        if(roadFolder==NumbersIn)NumbersFolder(); else if(tiles.Count==0)T("Your pictures come here. Click OWN PICTURE and pick one, like your logo.",text,17,Grey,268,360);
        for(int i=0;i<12&&12*roadPage+i<tiles.Count;i++){
            var s=tiles[12*roadPage+i];int x=268+i%4*196,y=330+i/4*168;
            string id="sp tile "+s.Name;
            RoadTile(s,x,y,184,158,s==choiceRoad,id);
            if(focus==id)Box(x+5,y+5,174,148,7,null,White,2);
            Spot_(id,x,y,184,158,()=>{choiceRoad=s;if(road.All.IndexOf(s)<0||road.All.IndexOf(s)>=8)roadRepeat=0;Invalidate();});
        }
        Hollow("sp prev","<",268,844,54,48,18,()=>{roadPage--;Invalidate();},roadPage>0);
        T((roadPage+1)+" / "+pages,bold,18,White,359,868,1);
        Hollow("sp next",">",396,844,54,48,18,()=>{roadPage++;Invalidate();},roadPage<pages-1);
        Hollow("sp picture","OWN PICTURE",628,844,184,48,16,()=>Safe(RoadPicture));
        Hollow("sp words","OWN WORDS",460,844,158,48,16,()=>Safe(RoadText));
        Solid("sp use","USE STAMP",822,844,222,48,17,()=>Safe(()=>{SendRoad(null);Say("Chosen. Press the paint key twice in the game.");}),live);
        Box(1064,282,489,627,14,Panel_,Edge);
        RoadTile(choiceRoad,1080,294,146,126,true,"sp preview");
        T("Selected stamp",bold,16,Grey,1240,316);
        N(choiceRoad.Shown,bold,18,White,1240,350,292);
        T("In game",bold,15,Grey,1240,380);
        N(!live?"—":RoadName(roadLive),text,16,Yellow,1240,404,290);
        RoadTabs("size",new[]{"Small","Normal","Large"},roadSize,436,n=>roadSize=n);
        if(choiceRoad.Pic)T("A picture keeps its own colours.",text,16,Grey,1080,505); else RoadTabs("colour",new[]{"Auto","White","Yellow","Red","Blue","Green"},roadColour,486,n=>roadColour=n);
        bool arrow=road.All.IndexOf(choiceRoad)>=0&&road.All.IndexOf(choiceRoad)<8;
        if(arrow)RoadTabs("repeat",new[]{"Once","Every 10 m","Every 20 m","Every 30 m"},roadRepeat,536,n=>roadRepeat=n);
        else if(choiceRoad.Pic)Hollow("sp drop","REMOVE THIS PICTURE",1080,536,456,38,15,()=>{ var s=choiceRoad; Ask("Remove this picture?","It goes from this list. What is painted on your site stays, and so does your own file.","REMOVE",()=>Safe(()=>{ File.Delete(Pictures.PathOf(s.Name.Substring(1))); choiceRoad=road.All[0]; ReadOwnPics(); Invalidate(); })); });
        else T("Repeat is for arrows only.",text,16,Grey,1080,554);
        T("History",bold,18,White,1080,609);
        Hollow("sp newer","<",1400,590,62,35,16,()=>{roadHistory-=4;Invalidate();},roadHistory>0);
        Hollow("sp older",">",1470,590,62,35,16,()=>{roadHistory+=4;Invalidate();},roadHistory+4<roadRows.Length);
        if(roadHistory>=roadRows.Length)roadHistory=0;
        for(int i=0;i<4&&i+roadHistory<roadRows.Length;i++){
            var a=roadRows[i+roadHistory].Split('\t');long ms;
            if(!long.TryParse(a[0],out ms)||ms<0||ms>253402300799999L)continue;
            string date=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(ms).ToLocalTime().ToString("dd/MM HH:mm");
            N(date+"    "+RoadName(a[4]),text,16,White,1080,653+i*40,446);
        }
        Hollow("sp undo","UNDO LAST",1080,842,456,46,16,()=>{
            string token=RoadUndoId(),run=roadRun,site=roadSite;
            Safe(()=>{ if(!RoadOn("undo last")) Core.PutIni("site_paint","undo last","true"); });      // the question below says what it does
            Ask("Undo the last stamp?","This removes ALL paint, including what players sprayed by hand. Only earlier stamps on this list will be painted again.","REMOVE ALL AND REPAINT",()=>Safe(()=>{
                if(run!=roadRun||site!=roadSite)throw new Oops("Check the latest stamp first.");
                SendRoad(token);
            }));
        },live&&roadRows.Length>0);
        var flat=g.Transform; g.ResetTransform(); g.Plain(); foreach(var sp in spots.Where(q=>q.Id==focus && q.Id.StartsWith("sp ")))
            Box(sp.At.X-2,sp.At.Y-2,sp.At.Width+4,sp.At.Height+4,8,null,White,2);
        g.Transform=flat;
    }
}
