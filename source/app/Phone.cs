// Project Gravel Mod Manager, Live Dash on a phone or tablet: scan the code, and the same page opens there. It is a second door to the
// little web server of Dash.cs, for the home network only, and shut unless the owner of the PC opens it. It only shows, nothing can be
// sent to it. Who has not scanned the code gets nothing: the address has a key of 20 random letters in it. Made by razzerspark.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

static partial class Dash {
    const string Letters = "abcdefghijklmnopqrstuvwxyz234567"; const int KeyLong = 20, PhoneSeats = 6;
    static TcpListener door; static readonly List<TcpClient> guests = new List<TcpClient>(); static int phones; static string key = "";
    static readonly object nap = new object(); static volatile string[] homes = new string[0]; static string picked = "";      // the addresses of this PC at home, the likeliest first, and the one that was picked by hand
    public static string PhoneTrouble = "";
    public static bool PhoneWanted { get { return Core.On(Core.Set["dash phone"]); } }
    public static bool PhoneOpen { get { return door != null; } }
    public static int Phones { get { return Thread.VolatileRead(ref phones); } }
    public static int Homes { get { return homes.Length; } }
    public static string PhoneAt { get { var l = homes; return l.Length == 0 ? "" : l.Contains(picked) ? picked : l[0]; } }
    public static void NextPlace() { var l = homes; if (l.Length > 1) picked = l[(Array.IndexOf(l, PhoneAt) + 1) % l.Length]; }
    public static string PhoneUrl { get { var l = door; string at = PhoneAt; return l == null || at == "" ? "" : "http://" + at + ":" + ((IPEndPoint)l.LocalEndpoint).Port + "/" + key; } }

    // ---- the key, kept for the next time so that nobody has to scan twice. Locked to the Windows account, and in no report
    static string KeyFile { get { return Path.Combine(Core.Home, "phone.txt"); } }
    public static bool KeyLike(string s) { return s != null && s.Length == KeyLong && s.All(c => Letters.IndexOf(c) >= 0); }
    static string NewKey() { var b = new byte[KeyLong]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return new string(b.Select(x => Letters[x & 31]).ToArray()); }
    static void ReadKey() {
        if (KeyLike(key)) return; try { key = Encoding.ASCII.GetString(ProtectedData.Unprotect(Convert.FromBase64String(File.ReadAllText(KeyFile)), null, DataProtectionScope.CurrentUser)); } catch { key = ""; }
        if (!KeyLike(key)) { key = NewKey(); KeepKey(); }
    }
    static void KeepKey() { try { File.WriteAllText(KeyFile, Convert.ToBase64String(ProtectedData.Protect(Encoding.ASCII.GetBytes(key), null, DataProtectionScope.CurrentUser))); } catch { } }      // not kept: then the code is another one next time
    public static void ChangeKey() { key = NewKey(); KeepKey(); SendAway(); }
    static bool Same(string a, string b) { if (a.Length != b.Length) return false; int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i]; return d == 0; }
    static void SendAway() { lock (gate) { foreach (var c in guests.ToArray()) try { c.Close(); } catch { } guests.Clear(); Monitor.PulseAll(gate); } }

    // ---- on and off
    public static void PhoneStart() {
        if (door != null) return; ReadKey(); FindPlaces(); TcpListener l = null;
        for (int i = 1; i <= 10 && l == null; i++) { int port = Port + i <= 65535 ? Port + i : Port - i; try { l = new TcpListener(IPAddress.Any, port); l.Start(16); } catch (SocketException) { l = null; } }
        if (l == null) { PhoneTrouble = "Other programs use the ports it needs. Restart this PC and try again."; throw new Oops(PhoneTrouble); } PhoneTrouble = ""; door = l;
        new Thread(() => PhoneListen(l)) { IsBackground = true, Name = "phone door" }.Start();
        new Thread(() => { while (true) { lock (nap) { if (door == l) Monitor.Wait(nap, 3000); if (door != l) return; } try { if (door == l) FindPlaces(); } catch { } } }) { IsBackground = true, Name = "phone places" }.Start();
    }
    public static void PhoneStop() { var l = door; lock (nap) { door = null; Monitor.PulseAll(nap); } if (l != null) try { l.Stop(); } catch { } SendAway(); }
    static void PhoneListen(TcpListener l) {
        while (true) {
            TcpClient c; try { c = l.AcceptTcpClient(); } catch { if (door != l) return; Thread.Sleep(50); continue; }
            lock (gate) { if (door != l || guests.Count >= PhoneSeats * 4) { try { c.Close(); } catch { } if (door != l) return; continue; } guests.Add(c); }
            new Thread(() => { try { Serve(c, ((IPEndPoint)l.LocalEndpoint).Port, true); } catch { } finally { lock (gate) guests.Remove(c); try { c.Close(); } catch { } } }) { IsBackground = true, Name = "phone guest" }.Start();
        }
    }
    // what a phone asked for, without the key in front. Nothing for somebody who has not got it
    static string Inside(string path) { var p = path.Split(new[] { '/' }, 3); return p.Length < 2 || !KeyLike(key) || !Same(p[1], key) ? null : "/" + (p.Length > 2 ? p[2] : ""); }
    const string OldCode = "<!doctype html><html lang=en><meta charset=utf-8><meta name=viewport content=\"width=device-width,initial-scale=1\"><title>Scan the new code</title><h1>This code is too old</h1><p>On the PC, open Project Gravel, then Live Dash, then USE MY PHONE. Scan the code you see there.</p></html>";

    // ---- where this PC is on the home network
    public static bool HomeAddress(IPAddress a) { if (a.AddressFamily != AddressFamily.InterNetwork) return false; var b = a.GetAddressBytes(); return b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32; }
    static readonly Regex NotReal = new Regex("virtual|vpn|vmware|hyper-v|vbox|wsl|docker|tap-|tunnel|wireguard|tailscale|zerotier|hamachi|radmin|nord|bluetooth", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public static int Likely(string name, NetworkInterfaceType kind, bool gateway) { return (NotReal.IsMatch(name) ? 0 : 100) + (gateway ? 50 : 0) + (kind == NetworkInterfaceType.Wireless80211 ? 2 : kind == NetworkInterfaceType.Ethernet || kind == NetworkInterfaceType.GigabitEthernet ? 1 : 0); }
    static void FindPlaces() {
        var l = new List<KeyValuePair<int, string>>();
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) try {
            if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; var p = n.GetIPProperties(); bool gateway = p.GatewayAddresses.Any(x => x.Address.AddressFamily == AddressFamily.InterNetwork && !x.Address.Equals(IPAddress.Any));
            int score = Likely(n.Name + " " + n.Description, n.NetworkInterfaceType, gateway); foreach (var a in p.UnicastAddresses) if (HomeAddress(a.Address)) l.Add(new KeyValuePair<int, string>(score, a.Address.ToString()));
        } catch { }
#if TEST
        string pretend = Environment.GetEnvironmentVariable("PG_HOME_ADDRESS"); if (pretend != null) foreach (var x in pretend.Split(',')) l.Add(new KeyValuePair<int, string>(200 - l.Count, x));
#endif
        // the made-up ones only where there is nothing else
        if (l.Any(x => x.Key >= 150)) l = l.Where(x => x.Key >= 150).ToList(); homes = l.OrderByDescending(x => x.Key).ThenBy(x => x.Value, StringComparer.Ordinal).Select(x => x.Value).Distinct().ToArray();
    }
}

// The Windows firewall keeps every phone out until the owner says yes. This reads whether it does, and, only after that yes and
// the yes that Windows itself asks for, writes one rule: this app, from the same home network, nothing else.
static class Firewall {
    public const string Rule = "Project Gravel: Live Dash on your phone"; public enum Way { Unknown, Open, Missing, Blocked }
    const int In = 1, Tcp = 6, AnyProtocol = 256, Allow = 1; const BindingFlags Of = BindingFlags.Public | BindingFlags.Instance;
    static object Get(object o, string name, params object[] with) { return o.GetType().InvokeMember(name, Of | BindingFlags.GetProperty, null, o, with); }
    static void Put(object o, string name, object v) { o.GetType().InvokeMember(name, Of | BindingFlags.SetProperty, null, o, new[] { v }); }
    static object Do(object o, string name, params object[] with) { return o.GetType().InvokeMember(name, Of | BindingFlags.InvokeMethod, null, o, with); }
    static object New(string id) { return Activator.CreateInstance(Type.GetTypeFromProgID(id, true)); }
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetLongPathName(string from, StringBuilder to, int room);
    public static string Me { get { string exe = Application.ExecutablePath; if (Windows) try { var b = new StringBuilder(1024); int n = GetLongPathName(exe, b, b.Capacity); if (n > 0 && n < b.Capacity) return b.ToString(); } catch { } return exe; } }      // the firewall refuses a short name like NAME~1
    static bool Windows { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }
    static bool Ours(object rule, string exe) { try { var a = Get(rule, "ApplicationName") as string; return !string.IsNullOrEmpty(a) && string.Equals(Environment.ExpandEnvironmentVariables(a), exe, StringComparison.OrdinalIgnoreCase) && (int)Get(rule, "Direction") == In; } catch { return false; } }

    public static Way Look(string exe) {
        if (!Windows) return Way.Unknown;
        try {
            var policy = New("HNetCfg.FwPolicy2"); int now = (int)Get(policy, "CurrentProfileTypes"); int guarded = 0; foreach (int p in new[] { 1, 2, 4 }) if ((now & p) != 0 && (bool)Get(policy, "FirewallEnabled", p)) guarded |= p; if (guarded == 0) return Way.Open;
            int open = 0; foreach (object r in (IEnumerable)Get(policy, "Rules")) {
                if (!Ours(r, exe) || !(bool)Get(r, "Enabled")) continue; int what = (int)Get(r, "Protocol"), where = (int)Get(r, "Profiles") & guarded; if (what != Tcp && what != AnyProtocol || where == 0) continue;
                if ((int)Get(r, "Action") != Allow) return Way.Blocked; string from = Get(r, "RemoteAddresses") as string ?? "", ports = Get(r, "LocalPorts") as string ?? "*"; if ((from == "" || from == "*" || from.IndexOf("LocalSubnet", StringComparison.OrdinalIgnoreCase) >= 0) && (ports == "" || ports == "*")) open |= where;
            }
            return open == guarded ? Way.Open : Way.Missing;
        } catch { return Way.Unknown; }                   // it cannot be read here: then it is simply tried
    }
    public static bool HasRule(string exe) { if (!Windows) return false; try { foreach (object r in (IEnumerable)Get(New("HNetCfg.FwPolicy2"), "Rules")) if (Ours(r, exe) && (Get(r, "Name") as string) == Rule) return true; } catch { } return false; }

    // Needs the yes of Windows (administrator). Only rules about this very app are touched: ours, and those that keep it out.
    public static void Write(string exe, bool open) {
        var rules = Get(New("HNetCfg.FwPolicy2"), "Rules"); var old = new List<object>(); foreach (object r in (IEnumerable)rules) if (Ours(r, exe) && ((Get(r, "Name") as string) == Rule || open && (int)Get(r, "Action") != Allow)) old.Add(r);
        foreach (var r in old) { string name = "Project Gravel " + Guid.NewGuid().ToString("N"); Put(r, "Name", name); Do(rules, "Remove", name); }      // a name of its own first: another program's rule could have the same one
        if (!open) return; var n = New("HNetCfg.FWRule"); Put(n, "Name", Rule); Put(n, "Description", "Lets phones and tablets on your own network open Live Dash. Project Gravel Mod Manager added it when you clicked USE MY PHONE.");
        Put(n, "ApplicationName", exe); Put(n, "Protocol", Tcp); Put(n, "RemoteAddresses", "LocalSubnet"); Put(n, "Direction", In); Put(n, "Action", Allow); Put(n, "Profiles", 0x7fffffff); Put(n, "Enabled", true); Do(rules, "Add", n);
    }

    // The app starts itself once more with one of these words, as administrator, only to do the above, and closes again at once.
    public const string OpenWord = "--let-phones-in", ShutWord = "--keep-phones-out";
    public static bool Errand(string[] args, out int code) {
        code = 0; bool open = Array.IndexOf(args, OpenWord) >= 0; if (!open && Array.IndexOf(args, ShutWord) < 0) return false;
        try { Write(Me, open); } catch { code = 1; } return true;
    }
    public static bool Ask(bool open) {                   // true: Windows did it. Waits for the click, so never call it from the window itself
        try { using (var p = Process.Start(new ProcessStartInfo(Me, open ? OpenWord : ShutWord) { UseShellExecute = true, Verb = "runas" })) return p != null && p.WaitForExit(60000) && p.ExitCode == 0; }
        catch (System.ComponentModel.Win32Exception) { return false; }      // NO was clicked
    }
}

partial class Window {
    string phoneStep = ""; bool phoneRule; string qrFor = ""; bool[,] qr;      // what is going on: "" nothing, "look" reading the firewall, "windows" waiting for the yes, "no" it was refused
    string PhoneMark() { return Dash.PhoneOpen + "|" + Dash.Phones + "|" + Dash.PhoneUrl + "|" + phoneStep; }
    void PhoneThread(Action work, Action then) { new Thread(() => { try { work(); } catch { } try { BeginInvoke(then); } catch { } }) { IsBackground = true, Name = "phone" }.Start(); }
    void PhoneKeep(bool on) { Core.Set["dash phone"] = on ? "true" : "false"; Core.SaveSettings(); }

    void PhoneAgain() {                                   // on from last time: only where Windows lets it, so that nothing pops up at the start
        if (!Dash.PhoneWanted || !Dash.Serving || Dash.PhoneOpen || phoneStep != "") return; phoneStep = "look"; var way = Firewall.Way.Unknown;
        PhoneThread(() => way = Firewall.Look(Firewall.Me), () => { phoneStep = way == Firewall.Way.Missing || way == Firewall.Way.Blocked ? "no" : ""; if (phoneStep == "" && Dash.PhoneWanted && Dash.Serving) try { Dash.PhoneStart(); } catch (Oops) { phoneStep = "no"; } Look(true); });
    }
    void PhoneOn() {                                      // one click: it asks Windows only if it has to
        if (phoneStep == "look" || phoneStep == "windows") return; Safe(() => {
            if (!Dash.Serving) DashOn(true); phoneStep = "look"; Look(true); var way = Firewall.Way.Unknown;
            PhoneThread(() => way = Firewall.Look(Firewall.Me), () => { phoneStep = ""; if (way == Firewall.Way.Missing || way == Firewall.Way.Blocked) PhoneWindows(); else PhoneGo(); });
        });
    }
    void PhoneWindows() {
        phoneStep = "no"; PhoneTell("OK, ASK ME", () => {
            phoneStep = "windows"; Look(true); bool yes = false; PhoneThread(() => yes = Firewall.Ask(true), () => { phoneStep = yes ? "" : "no"; if (yes) PhoneGo(); else Look(true); });
        });
    }
    // what the yes to Windows does, and what it does not. Shown before Windows asks, and whenever somebody wants to know
    void PhoneTell(string yes, Action go) {
        if (finding) StopFind(); ask = new Question { Title = "Please allow the connection", Do = go, Paint = q => {
            string[][] say = { new[] { "What it does", "Windows will ask you to click YES. That lets your phone talk to this PC over your own Wi-Fi. Nothing gets installed." },
                new[] { "Is it safe?", "At home, yes. Your phone can only look. It cannot touch your files or your game, and nothing on it gets sent to us." },
                new[] { "Keep in mind", "Do not use it on public Wi-Fi, and do not share your code. Anyone on your Wi-Fi who has it can see your map and the names of the players." },
                new[] { "Unknown publisher?", "Windows says that because we have not paid for a certificate. This app is free." },
                new[] { "Don't trust us? Fair enough", "All our code is public. Give our GitHub link to your AI and ask it what this app does." } };
            const float w = 860, room = w - 84; float h = 172; foreach (var p in say) h += 27 + Tall(p[1], text, 18, room) + 13; float x = W / 2 - w / 2, y = H / 2 - h / 2; Box(x, y, w, h, 20, Panel_, White, 2.4f); T(q.Title.ToUpperInvariant(), head, 28, White, x + 28, y + 29); Rule(x + 1, y + 54, x + w - 1, y + 54, Yellow, 2); float at = y + 82;
            for (int i = 0; i < say.Length; i++) { Dot(x + 34, at, i == 1 ? Green : i == 2 ? Orange : Yellow); T(say[i][0], bold, 20, White, x + 54, at); at = Words(say[i][1], text, 18, White, x + 54, at + 15, room) + 25; }
            if (q.Do != null) { Solid("ask yes", yes, x + w - 268, y + h - 74, 240, 54, 18, () => Answer(q)); Hollow("ask no", "NOT NOW", x + 28, y + h - 74, 170, 54, 17, () => { }); } else Solid("ask yes", "OK", x + w - 198, y + h - 74, 170, 54, 18, () => { });
            Hollow("ask copy", "COPY THE GITHUB LINK", x + (q.Do != null ? 214 : 28), y + h - 74, 270, 54, 17, () => { try { Clipboard.SetText("https://github.com/razzerspark/project-gravel-mods"); Say("The link is copied"); } catch { } ask = q; Invalidate(); }); } }; Invalidate();
    }
    // LIVE DASH on the Dashboard: where should it open?
    void DashWhere() {
        if (finding) StopFind(); ask = new Question { Title = "Live Dash: where?", Do = () => DashFor("pc"), Paint = q => {
            const float w = 1212, h = 372; float x = W / 2 - w / 2, y = H / 2 - h / 2; Box(x, y, w, h, 20, Panel_, White, 2.4f); T(q.Title.ToUpperInvariant(), head, 28, White, x + 28, y + 31); Rule(x + 1, y + 60, x + w - 1, y + 60, Yellow, 2);
            bool hot_ = Hot("ask close"); Box(x + w - 68, y + 10, 42, 42, 8, hot_ ? Faint : Dark, hot_ ? Yellow : Edge); using (var p = new Pen(White, 3)) { g.DrawLine(p, x + w - 55, y + 23, x + w - 39, y + 39); g.DrawLine(p, x + w - 39, y + 23, x + w - 55, y + 39); } Spot_("ask close", x + w - 72, y + 6, 50, 50, () => { });
            Action<string, string, string, float, int, Action> big = (id, name, small, left, what, go) => {
                bool hot2 = Hot(id); Box(left, y + 86, 372, 258, 18, hot2 ? Bright : Yellow, null); float cx = left + 186, cy = y + 168; using (var p = new Pen(Dark, 7) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round }) { if (what == 0) { g.DrawRectangle(p, cx - 30, cy - 52, 60, 104); g.DrawLine(p, cx - 9, cy + 38, cx + 9, cy + 38); } else if (what == 1) { g.DrawRectangle(p, cx - 66, cy - 48, 132, 96); g.DrawLine(p, cx + 50, cy - 8, cx + 50, cy + 8); } else { g.DrawRectangle(p, cx - 72, cy - 50, 144, 84); g.DrawLine(p, cx, cy + 34, cx, cy + 50); g.DrawLine(p, cx - 34, cy + 52, cx + 34, cy + 52); } }
                T(name, head, 32, Dark, cx, y + 262, 1, 340); T(small, bold, 17, Dark, cx, y + 302, 1, 345); Spot_(id, left, y + 86, 372, 258, go); };
            big("ask phone", "PHONE", "Scan a code", x + 28, 0, () => DashFor("")); big("ask pad", "IPAD", "Or tablet. Scan a code", x + 420, 1, () => DashFor("pad")); big("ask yes", "DESKTOP", "Make it yours, then open it", x + w - 400, 2, () => DashFor("pc")); } }; Invalidate();
    }
    // the page to scan a code on, or straight to the monitor: MY DASHBOARD then shows the same device
    void DashFor(string what) { dBig = what; dLying = what != ""; dMenu = false; dTab = "design"; dSel = ""; if (what == "pc") Go("look"); else PhoneCode(); }
    void PhoneGo() { Safe(() => { phoneStep = ""; Dash.PhoneStart(); PhoneKeep(true); }); PhoneThread(() => { bool r = Firewall.HasRule(Firewall.Me); phoneRule = r; }, () => Look(true)); Look(true); }
    void PhoneOff() { Dash.PhoneStop(); phoneStep = ""; PhoneKeep(false); PhoneThread(() => { bool r = Firewall.HasRule(Firewall.Me); phoneRule = r; }, () => Look(true)); Look(true); }
    void PhoneCode() { if (page != "phone") Go("phone"); if (!Dash.PhoneOpen) PhoneOn(); }
    void PhoneForget() { PhoneThread(() => { Firewall.Ask(false); bool r = Firewall.HasRule(Firewall.Me); phoneRule = r; }, () => { Say(phoneRule ? "Windows still has the rule" : "The rule in Windows is gone"); }); }

    void PhonePage() {
        bool open = Dash.PhoneOpen, on = open && Dash.Phones > 0; string url = Dash.PhoneUrl; if (url != qrFor) { qrFor = url; qr = url == "" ? null : Qr.Make(url); }
        bool ipad = dBig == "pad"; Title(ipad ? "LIVE DASH ON YOUR IPAD" : "LIVE DASH ON YOUR PHONE", 1190); T(open ? "On" : "Off", bold, 19, open ? White : Grey, 1290, 199, 2); Toggle("phone on", open, 1310, 185, () => { if (Dash.PhoneOpen) PhoneOff(); else PhoneOn(); }); Hollow("phone back", "BACK", 1390, 175, 163, 46, 16, Back);

        // the code, as big as it gets
        const float x = 267, y = 232, w = 520, h = 588;
        if (qr != null) {
            var whole = g.Fix(x + w / 2, y + w / 2, true); using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, x, y, w, w); var was = g.SmoothingMode; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None; int n = qr.GetLength(0); float s = w / (n + 8);
            using (var p = new System.Drawing.Drawing2D.GraphicsPath()) { for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) if (qr[r, c]) { int more = 1; while (c + more < n && qr[r, c + more]) more++; p.AddRectangle(new RectangleF(x + (c + 4) * s, y + (r + 4) * s, more * s, s)); c += more - 1; } p.FillMode = System.Drawing.Drawing2D.FillMode.Winding; g.FillPath(Brushes.Black, p); } g.SmoothingMode = was; g.Transform = whole;
            Box(x, y + w + 10, w, h - w - 10, 12, Panel_, on ? Green : Yellow, 2); Dot(x + 28, y + w + 39, on ? Green : Yellow); T(on ? Dash.Phones == 1 ? ipad ? "Your iPad is connected" : "Your phone is connected" : Lang.Fill("{0} phones are connected", Dash.Phones) : ipad ? "Waiting for your iPad..." : "Waiting for your phone...", bold, 22, White, x + 48, y + w + 39, 0, 450);
        } else {
            Box(x, y, w, h, 18, Panel_, Edge, 2); Icon_("nav_dash", x + w / 2, y + 150, 110, Yellow); bool busy_ = phoneStep == "look" || phoneStep == "windows";
            Words(busy_ ? phoneStep == "windows" ? "Click YES in the window from Windows. Do you not see it? Look for a flashing icon in the taskbar." : "One moment..." : phoneStep == "no" ? "Windows did not let phones in yet. Click the button, then click YES in the window from Windows." : open ? "This PC is not on a home network. Connect it to your router by cable or Wi-Fi, and the code shows up here." : Dash.PhoneTrouble != "" ? Dash.PhoneTrouble : "Gauges and the map on your phone or tablet, live while you drive. Click the button and scan the code.", bold, 23, phoneStep == "no" ? Orange : White, x + 50, y + 250, w - 100);
            if (!busy_ && !open) Solid("phone start", phoneStep == "no" ? "TRY AGAIN" : "SHOW THE CODE", x + 80, y + 440, w - 160, 84, 26, PhoneOn);
        }

        // three steps, readable from the sofa
        float at = 232; Action<string, string, string> step = (no, big, small) => { Box(811, at, 742, 104, 16, Panel_, Edge); Box(829, at + 20, 64, 64, 10, Yellow, null); T(no, head, 38, Dark, 861, at + 52, 1); T(big, bold, 25, White, 915, at + 37, 0, 620); N(small, text, 18, Grey, 915, at + 73, 620); at += 114; };
        step("1", "Same Wi-Fi as this PC", "Phone or tablet on your home Wi-Fi, not on mobile data.");
        step("2", "Point the camera at the code", "The normal camera app. There is nothing to install.");
        step("3", "Tap the link that pops up", "Does it ask to allow the connection? Tap ALLOW.");

        // when it does not open
        Box(811, 574, 742, 246, 16, Panel_, Edge); T("IT DOES NOT OPEN?", head, 23, White, 832, 606); Rule(832, 630, 1532, 630, Edge); float q = 656; foreach (var t in new[] { "Is the phone on the guest Wi-Fi? Use the normal one.", "A VPN on the phone or this PC? Switch it off and try again.", "Another antivirus or firewall? It has to allow this app too." }) { Dot(840, q, Yellow); N(t, text, 18, White, 860, q, 670); q += 30; }
        Hollow("phone windows", "ASK WINDOWS AGAIN", 832, 752, 250, 52, 15, PhoneWindows, phoneStep != "look" && phoneStep != "windows"); if (Dash.Homes > 1) Hollow("phone other", "TRY ANOTHER CODE", 1094, 752, 232, 52, 15, () => { Dash.NextPlace(); Look(true); Say("This is another code. Scan it."); });
        if (url != "") Hollow("phone copy", "COPY THE LINK", 1338, 752, 194, 52, 15, () => { try { Clipboard.SetText(Dash.PhoneUrl); Say("The link is copied. It only works on your own Wi-Fi."); } catch { } });

        Link("phone safe", "What does Windows ask, and is it safe?", 17, 1150, 606, () => PhoneTell("", null));
        // for the careful
        string note = Core.Installed(Dash.ModId) == "" ? "There is nothing to show yet: the Live Dash mod is not installed. It is one page back." : open ? "It only shows, nobody can change anything with it. To undo it: switch it off at the top, then click TAKE THE RULE OUT OF WINDOWS here." : "It only shows, nobody can change anything with it. It works on your own network only, and only for who has scanned the code."; Words(note, text, 17, Core.Installed(Dash.ModId) == "" ? Orange : Grey, 267, 838, 960);
        Solid("phone look", "CUSTOMISE MY DASHBOARD", 267, 888, 520, 62, 21, () => Go("look"));
        if (open) Hollow("phone new", "NEW CODE", 1390, 832, 163, 46, 15, () => Ask("Make a new code?", "Every phone and tablet that is connected now is cut off and has to scan the new code.", "NEW CODE", () => { Dash.ChangeKey(); Look(true); }));
        else if (phoneRule) Hollow("phone forget", "TAKE THE RULE OUT OF WINDOWS", 1253, 832, 300, 46, 14, PhoneForget);
    }
}
