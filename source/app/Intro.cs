// Project Gravel – the opening shot. All positions use the window's 1585 by 910 sheet, and the scene stands 41 higher on it.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Window {
    Intro intro;
    void StartIntro() {
        try {
            if (!Intro.Allowed()) return;
            intro = new Intro(this);
            intro.Start();
        } catch { FinishIntro(); }
    }
    void FinishIntro() {
        var old = intro;
        intro = null;
        if (old != null) old.Dispose();
    }
    bool PaintIntro(Graphics surface) {
        if (intro == null) return false;
        try {
            if (intro.Paint(surface)) return true;
        } catch { } // A missing drawing resource must never prevent the normal page.
        FinishIntro();
        return false;
    }

    sealed class Intro : IMessageFilter, IDisposable {
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SystemParametersInfo(uint action, uint size, out int value, uint flags);
        internal static bool Allowed() {
            if (!Core.On(Core.Set["start animation"]) || Core.On(Core.Set["contrast"]) ||
                SystemInformation.HighContrast || Array.IndexOf(Environment.GetCommandLineArgs(), "--after-update") >= 0) return false;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return true;
            int enabled;
            return SystemParametersInfo(0x1042, 0, out enabled, 0) && enabled != 0; // SPI_GETCLIENTAREAANIMATION
        }

        readonly Window host;
        readonly Timer timer = new Timer { Interval = 16 };
        readonly Stopwatch clock = new Stopwatch();
        long warmup;
        Bitmap page;
        Graphics canvas;
        IntroArt art;
        internal Intro(Window window) { host = window; }
        internal void Start() {
            Application.AddMessageFilter(this);
            host.Disposed += Closed;
            timer.Tick += Tick;
        }
        void Closed(object sender, EventArgs e) { host.FinishIntro(); }
        void Tick(object sender, EventArgs e) {
            if (clock.ElapsedMilliseconds >= IntroArt.Duration) host.FinishIntro();
            host.Invalidate();
        }
        public bool PreFilterMessage(ref Message m) {
            switch (m.Msg) {
                case 0x100: case 0x104: // key or system key, before shortcuts
                case 0x201: case 0x204: case 0x207: case 0x20B: // any mouse button
                case 0xA1: case 0xA4: case 0xA7: case 0xAB: // including the resize border
                    host.FinishIntro();
                    host.Invalidate();
                    return true;
            }
            return false;
        }
        internal bool Paint(Graphics surface) {
            if (clock.ElapsedMilliseconds >= IntroArt.Duration) return false;
            var size = host.ClientSize;
            if (size.Width < 1 || size.Height < 1) return false;
            // Prepare the ordinary first page once. The logo is drawn separately until docked.
            if (page == null) {
                clock.Start();
                timer.Start();
                page = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                canvas = Graphics.FromImage(page);
                host.PaintPage(canvas);
                art = new IntroArt(host.Pic("logo"));
                // Cold fonts can take most of the entry beat. Recover that time gradually,
                // without extending the deadline or replaying missed frames.
                warmup = Math.Min(750, clock.ElapsedMilliseconds);
            }
            if (size != page.Size) {              // a window that opens maximised gets its size after the first picture
                var next = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                canvas.Dispose(); page.Dispose();
                page = next;
                canvas = Graphics.FromImage(page);
                host.PaintPage(canvas);
            }
            if (clock.ElapsedMilliseconds >= IntroArt.Duration) return false;
            var state = surface.Save();
            long now = clock.ElapsedMilliseconds;
            long lost = Math.Max(0, warmup - 65);
            long catchUp = lost * Math.Max(0, 1350 - now) / (1350 - warmup);
            try { art.Draw(surface, page, host.scale, (now - catchUp) * IntroArt.Drawn / IntroArt.Duration); }
            finally { surface.Restore(state); }
            return true;
        }
        public void Dispose() {
            Application.RemoveMessageFilter(this);
            host.Disposed -= Closed;
            timer.Stop();
            timer.Dispose();
            if (art != null) art.Dispose();
            if (canvas != null) canvas.Dispose();
            if (page != null) page.Dispose();
        }
    }
}

// The logo and first page belong to the caller. Reuse the palette and geometry for every frame.
sealed class IntroArt : IDisposable {
    internal const int Drawn = 1820, Duration = 2450;      // drawn for 1.82 s, played slower so that people can enjoy it
    readonly Image logo;
    readonly SolidBrush[] paint = new SolidBrush[10];
    readonly PointF[][] points = new PointF[15][];
    static readonly Color black = Color.FromArgb(11,12,15);
    const int Ink=0, Coal=1, Steel=2, Edge=3, Light=4, Gold=5, Honey=6, Rust=7, Dust=8, Shade=9;
    Graphics g;

    readonly float[] noise = new float[1024];
    internal IntroArt(Image image) {
        if (image == null) throw new ArgumentNullException("image");
        logo = image;
        int[] palette = {0x0B0C0F,0x26282D,0x43464D,0x999FA6,0xFFF8E6,0xFFBA00,0xFFD04D,0xC5750A,0xAD8855,0x17181C};
        try {
            for (int i=0; i<palette.Length; i++) paint[i] = new SolidBrush(Color.FromArgb(palette[i] | unchecked((int)0xff000000)));
            for (int i=3; i<points.Length; i++) points[i] = new PointF[i];
            var seed = new Random(477);
            for (int i=0; i<noise.Length; i++) noise[i]=(float)seed.NextDouble();
        } catch { Dispose(); throw; }
    }
    public void Dispose() { foreach (var b in paint) if (b != null) b.Dispose(); }
    static float Clip(float x) { return Math.Max(0, Math.Min(1,x)); }
    static float Ease(float x) { x=Clip(x); return x*x*(3-2*x); }
    static float Out(float x) { x=1-Clip(x); return 1-x*x*x; }
    void Shape(int c, params float[] xy) {
        var p=points[xy.Length/2];
        for(int i=0;i<p.Length;i++) p[i]=new PointF(xy[2*i],xy[2*i+1]);
        g.FillPolygon(paint[c],p);
    }
    void Disc(int c,float x,float y,float r) { g.FillEllipse(paint[c],x-r,y-r,2*r,2*r); }
    void Pivot(float x,float y,float r) {
        Disc(Ink,x,y,r+5); Disc(Gold,x,y,r); Disc(Ink,x,y,r*.71f);
        Disc(Steel,x,y,r*.51f); Disc(Edge,x-2,y-2,r*.31f);
    }
    // Side plate turns about the main pin. Its cutting edge and the stream share the same transform.
    void Bucket(float x,float y,float angle,float t) {
        Shape(Gold,x-34,y-12,x+148,y-478,x+286,y-478,x+45,y+13,x+9,y+35);
        Shape(Rust,x+12,y-19,x+232,y-478,x+275,y-478,x+40,y+1);
        Shape(Ink,x+12,y-103,x+139,y-425,x+179,y-425,x+35,y-103);
        Shape(Steel,x-126,y-66,x-66,y-405,x-28,y-405,x-102,y-62);
        Shape(Gold,x-146,y-175,x-90,y-461,x-10,y-461,x-92,y-165);
        Shape(Ink,x-153,y-151,x-151,y-183,x-91,y-170,x-94,y-139);
        Shape(Gold,x-134,y-86,x-123,y-117,x+64,y-130,x+48,y-99);
        Pivot(x+51,y-114,21);
        var state=g.Save();
        g.TranslateTransform(x,y); g.RotateTransform(angle);
        // The load recedes towards the lip as the cutting edge rotates down.
        for(int j=0;j<38;j++) {
            float flow=Ease((t-.425f-.18f*noise[j])/ .155f);
            if(flow>=1) continue;
            float px0=-210+116*noise[j+38];
            float py0=127-noise[j+76]*57+(float)Math.Abs(px0+148)*.4f;
            Rock(px0+(-245-px0)*flow,py0+(141-py0)*flow,10+noise[j+114]*12,j%6==0?Light:j%3==0?Steel:Edge,j+flow);
        }
        Shape(Gold,-133,47,-106,-18,-62,-36,24,-30,67,25,84,74,80,137,58,181,21,210,-40,226,-179,213,-252,175,-247,150,-135,143);
        Shape(Rust,-238,172,-129,174,64,127,54,174,16,202,-42,217,-177,204);
        Shape(Ink,-231,161,-127,129,-62,27,26,13,65,69,62,127,38,168,-3,188,-90,192,-178,184);
        Shape(Steel,-209,162,-117,137,-51,38,20,26,53,73,48,125,22,161,-23,178,-145,175);
        Shape(Coal,-164,158,-109,143,-42,49,16,38,42,76,35,121,9,149,-28,162);
        Shape(Gold,-95,130,-40,53,5,48,-56,132);
        Shape(Gold,-44,129,12,56,24,80,-13,128);
        Shape(Ink,-260,145,-168,147,-146,174,-190,197,-280,170);
        Shape(Gold,-280,155,-183,152,-172,171,-207,181,-284,166);
        Shape(Honey,-286,153,-222,150,-209,159,-284,163);
        Shape(Gold,-265,179,-197,185,-209,200,-273,189);
        Shape(Gold,-252,202,-193,202,-203,215,-259,212);
        Pivot(-79,4,25); Pivot(0,0,32);
        g.Restore(state);
        double a=angle*Math.PI/180;
        float px=x-79*(float)Math.Cos(a)-4*(float)Math.Sin(a), py=y-79*(float)Math.Sin(a)+4*(float)Math.Cos(a);
        Shape(Ink,x-144,y-96,x-103,y-105,px+19,py,px-18,py+8);
        Shape(Gold,x-133,y-91,x-111,y-96,px+12,py-3,px-10,py+5);
        Pivot(px,py,19); Pivot(x-122,y-96,24);
    }
    void Rock(float x,float y,float r,int colour,float spin) {
        float a=(float)Math.Cos(spin)*r, b=(float)Math.Sin(spin)*r;
        var p=points[5];
        p[0]=new PointF(x-a,y-b); p[1]=new PointF(x-.45f*a+.78f*b,y-.45f*b-.78f*a);
        p[2]=new PointF(x+.57f*a+.69f*b,y+.57f*b-.69f*a);
        p[3]=new PointF(x+a-.32f*b,y+b+.32f*a); p[4]=new PointF(x-.32f*a-.84f*b,y-.32f*b+.84f*a);
        g.FillPolygon(paint[colour],p);
        if(r>7) {
            var face=points[3]; face[0]=p[0];face[1]=p[1];face[2]=p[2];
            g.FillPolygon(paint[colour==Light?Edge:colour==Gold?Honey:colour+1],face);
        }
    }
    static float Tilt(float t) { return 18-61*Ease((t-.385f)/.36f); }
    static float Height(float t) { return 181-560*(1-Out((t-.184f)/.34f))-565*Ease((t-.744f)/.278f); }
    void Gravel(float t) {
        float fade=1-Ease((t-1.22f)/.23f);
        for (int i=0;i<104;i++) {
            int k=i*6;
            float pour=.461f+noise[k]*.313f, age=t-pour;
            if(age<0) continue;
            float turn=Tilt(pour)*.017453293f, c=(float)Math.Cos(turn),s=(float)Math.Sin(turn);
            float fromX=900-249*c-143*s, fromY=Height(pour)-249*s+143*c;
            float drift=2*noise[k+1]-1, r=(6+noise[k+2]*15)*fade;
            float land=664-noise[k+3]*77*(1-Math.Abs(drift));
            float f=age/(float)Math.Sqrt((land-fromY)/4900);
            float x=fromX+(790+183*drift-fromX)*Math.Min(1,f), y=fromY+(land-fromY)*Math.Min(1,f*f);
            float bounce=Clip((f-1)*1.5f);
            y-=bounce*(1-bounce)*115;
            x+=drift*60*bounce;
            float hit=Out((t-.96f)/.44f);
            x+=hit*drift*215;
            y-=hit*(1-hit)*135*noise[k+5];
            int colour=i%11==0?Gold:i%6==0?Light:i%3==0?Edge:i%2==0?Steel:Coal;
            Rock(x,y,r,colour,noise[k+4]*5+Math.Min(f,1.55f)*drift*4);
        }
    }
    void Plume(float t) {
        for(int i=0;i<74;i++) {
            int k=622+i*5;
            float p=Clip((t-.954f-.095f*noise[k])/(.32f+.19f*noise[k+1]));
            if(p<=0 || p>=1) continue;
            float side=i%2==0?-1:1;
            float x=793+side*(128+noise[k+2]*179+Out(p)*(150+noise[k+3]*259));
            float y=636-Out(p)*(16+noise[k+4]*102);
            paint[Dust].Color=Color.FromArgb((int)(67*(1-p)),181,146,99);
            Disc(Dust,x,y,7+p*(27+noise[k+1]*76));
            Rock(x,y-4*p*(1-p)*noise[k+2]*168,(1-p)*(4+noise[k+4]*11),i%4==0?Gold:Steel,7*p);
        }
    }
    internal void Draw(Graphics surface,Image page,float end,long ms) {
        g=surface;
        float t=ms*.001f, slide=Ease((t-1.325f)/.495f);
        float wide=Math.Min(page.Width/1585f,page.Height/910f), scale=wide+(end-wide)*slide;      // the logo ends where and as big as the page has it
        g.Clear(black);
        if(slide>0) g.DrawImageUnscaled(page,0,0);
        g.TranslateTransform((page.Width-1585*scale)/2*(1-slide),(page.Height-910*scale)/2*(1-slide));
        g.ScaleTransform(scale,scale);
        g.TranslateTransform(0,-41);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        if(slide>0) {
            float edge=-800+Ease((t-1.545f)/.275f)*3320;
            Shape(Ink,edge,-800,3950,-800,3950,1930,edge-1250,1930);
        }
        if(t<.56f) {
            for(int i=0;i<3;i++) {
                float p=Out((t-.037f*(2-i))/.205f);
                float x=597+i*102-(1-p)*1040+1050*Ease((t-.321f-.029f*(2-i))/.178f);
                float y=396;
                for(int j=0;j<3;j++) {
                    float length=(1-p)*(315-45*j);
                    float left=x+76-j*30;
                    if(length>0) Shape(j==1?Gold:Rust,left-length,y+41+j*65,left+10,y+41+j*65,left+4,y+46+j*65,left-length,y+44+j*65);
                }
                Shape(Gold,x,y+200,x+94,y,x+174,y,x+80,y+200);
            }
        }
        if(t>.18f && t<1.022f) Bucket(900,Height(t),Tilt(t),t);
        if(t>.46f && t<1.45f) Gravel(t);
        if(t>.954f && t<1.55f) Plume(t);
        if(t>.85f) {
            float stamp=Clip((t-.85f)/.11f);
            float impact=Math.Max(0,t-.96f), ring=(float)Math.Exp(-17*impact);
            float dx=ring*6*(float)Math.Sin(impact*83),dy=ring*15*(float)Math.Cos(impact*65);
            float width=870-654*slide;
            float x=792.5f-666.5f*slide+dx;
            float y=488-402f*Ease((t-1.325f)/.358f)-730*(1-stamp*stamp)+dy;
            g.DrawImage(logo,x-width/2,y-width/6,width,width/3);
        }
    }
}
