// Live Dash on a phone: the code, who gets in, and the rule in the Windows firewall.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

static class PhoneTests {
    static int port;
    static string Ask(string what, string host = null, string method = "GET", int wait = 0, string more = "") {
        using (var c = new TcpClient()) {
            c.Connect("127.0.0.1", port); c.ReceiveTimeout = 4000; var s = c.GetStream(); var b = Encoding.ASCII.GetBytes(method + " " + what + " HTTP/1.1\r\nHost: " + (host ?? "127.0.0.1:" + port) + "\r\n" + more + "\r\n"); s.Write(b, 0, b.Length);
            var o = new MemoryStream(); var part = new byte[4096]; var until = DateTime.UtcNow.AddMilliseconds(wait); try { int k; while ((k = s.Read(part, 0, part.Length)) > 0) { o.Write(part, 0, k); if (wait > 0 && (DateTime.UtcNow > until || Encoding.ASCII.GetString(o.ToArray()).Contains("data: "))) break; } } catch (IOException) { } return Encoding.UTF8.GetString(o.ToArray());
        }
    }
    static string Code(string answer) { return answer.Length > 12 ? answer.Substring(9, 3) : ""; }

    public static void Run() {
        Action<string, bool> ok = (n, v) => RunTests.Ok("Phone: " + n, v);
        // one code, as another program makes and reads it (segno 1.6, version 3, M). The rest was read back by zxing while it was made
        var m = Qr.Make("PROJECT GRAVEL"); int n_ = m.GetLength(0); ok("size of a short code", n_ == 29); ok("size of a long code", Qr.Make(new string('x', 63)).GetLength(0) == 37);
        ok("three corners", m[0, 0] && m[0, 28] && m[28, 0] && !m[1, 1] && m[3, 3] && !m[7, 7] && m[21, 8]); bool threw = false; try { Qr.Make(new string('x', 107)); } catch (ArgumentException) { threw = true; } ok("too long is said", threw);

        foreach (var a in new[] { "192.168.1.20", "10.0.0.5", "172.16.0.9", "172.31.255.1" }) ok("home: " + a, Dash.HomeAddress(IPAddress.Parse(a)));
        foreach (var a in new[] { "8.8.8.8", "172.32.0.1", "172.15.0.1", "192.169.1.1", "100.64.0.1", "::1", "127.0.0.1" }) ok("not home: " + a, !Dash.HomeAddress(IPAddress.Parse(a)));
        ok("the real one first", Dash.Likely("Wi-Fi Intel AX200", NetworkInterfaceType.Wireless80211, true) > Dash.Likely("vEthernet (WSL) Hyper-V Virtual Ethernet Adapter", NetworkInterfaceType.Ethernet, false) && Dash.Likely("Ethernet Realtek", NetworkInterfaceType.Ethernet, true) > Dash.Likely("NordLynx NordVPN Tunnel", NetworkInterfaceType.Ethernet, true));
        ok("a key", Dash.KeyLike("abcdefghij234567abcd") && !Dash.KeyLike("abcdefghij234567abc") && !Dash.KeyLike("abcdefghij234567abc1") && !Dash.KeyLike(null));

        string home = Core.Home, had = Core.Set.ContainsKey("dash port") ? Core.Set["dash port"] : "8527"; Core.Home = Path.Combine(Path.GetTempPath(), "gravel phone " + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Core.Home); if (!Core.Set.ContainsKey("dash on")) Core.Set["dash on"] = "false"; Core.Set["dash port"] = "43127"; try {
            Dash.Start(); Dash.PhoneStart(); var door = (TcpListener)typeof(Dash).GetField("door", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null); port = ((IPEndPoint)door.LocalEndpoint).Port; Func<string> key = () => (string)typeof(Dash).GetField("key", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null); string k = key();
            ok("open", Dash.PhoneOpen && port != 43127 && Dash.KeyLike(k)); ok("kept but not readable", !File.Exists(Path.Combine(Core.Home, "phone.txt")) || !File.ReadAllText(Path.Combine(Core.Home, "phone.txt")).Contains(k));
            foreach (var p in new[] { "/", "/live-dash/index.html", "/api/live-dash/events", "/api/live-dash/map", "/abcdefghij234567abcd/live-dash/index.html", "/" + k.Substring(1) + "/", "//" + k + "/live-dash/index.html" }) { var a = Ask(p); ok("nothing without the key: " + p, Code(a) == "403" && !a.Contains(k) && !a.Contains("dash.js")); }
            ok("scanned", Ask("/" + k).Contains("Location: /" + k + "/live-dash/index.html\r\n")); ok("the page", Ask("/" + k + "/live-dash/index.html").Contains("js/phone.js"));
            foreach (var f in new[] { "js/phone.js", "js/dash.js", "css/dash.css", "assets/icon.png", "preview.html" }) ok("file " + f, Code(Ask("/" + k + "/live-dash/" + f)) == "200");
            ok("no other file", Code(Ask("/" + k + "/live-dash/../settings.ini")) == "404" && Code(Ask("/" + k + "/settings.ini")) == "404"); ok("only looking", Code(Ask("/" + k + "/live-dash/index.html", null, "POST")) == "405" && Code(Ask("/" + k + "/api/live-dash/map", null, "PUT")) == "405");
            ok("a web site that points here", Code(Ask("/" + k + "/live-dash/index.html", "evil.example:" + port)) == "403" && Code(Ask("/" + k + "/live-dash/index.html", null, "GET", 0, "Origin: http://evil.example\r\n")) == "403"); ok("the map", Ask("/" + k + "/api/live-dash/map").Contains("\"state\""));
            var live = Ask("/" + k + "/api/live-dash/events", null, "GET", 3000); ok("live, with the time of this PC", live.Contains("data: {\"state\":") && live.Contains("\"now\":"));

            // a phone that watches is counted, and a new code cuts it off
            using (var c = new TcpClient("127.0.0.1", port)) { var b = Encoding.ASCII.GetBytes("GET /" + k + "/api/live-dash/events HTTP/1.1\r\nHost: 127.0.0.1:" + port + "\r\n\r\n"); c.GetStream().Write(b, 0, b.Length); for (int i = 0; i < 40 && Dash.Phones < 1; i++) Thread.Sleep(50); ok("counted", Dash.Phones >= 1); Dash.ChangeKey(); for (int i = 0; i < 80 && Dash.Phones > 0; i++) Thread.Sleep(50); ok("cut off", Dash.Phones == 0 && Dash.Watching == 0); }
            ok("a new key", key() != k && Code(Ask("/" + k + "/live-dash/index.html")) == "403" && Code(Ask("/" + key() + "/live-dash/index.html")) == "200");
            int was = port; port = 43127; ok("the PC's own door is as before", Code(Ask("/live-dash/index.html")) == "200" && Code(Ask("/" + key() + "/live-dash/index.html")) == "404"); port = was;
            Dash.PhoneStop(); bool shut = false; try { Ask("/"); } catch (SocketException) { shut = true; } ok("shut", shut && !Dash.PhoneOpen && Dash.Serving); Dash.PhoneStart(); Dash.Stop(); ok("shut with Live Dash", !Dash.PhoneOpen && !Dash.Serving);
        } finally { Dash.Stop(); Core.Set["dash port"] = had; try { Directory.Delete(Core.Home, true); } catch (IOException) { } Core.Home = home; Thread.Sleep(1200); }      // its threads close first

        // the rule in the firewall: only on GitHub's own Windows, never on the PC of somebody who builds this
        if (Environment.OSVersion.Platform != PlatformID.Win32NT || Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == null) return; string exe = @"C:\Pretend\Löader & Söhne (x86)\Project Gravel.exe";
        ok("no rule yet", Firewall.Look(exe) == Firewall.Way.Missing || Firewall.Look(exe) == Firewall.Way.Open); Console.WriteLine("  firewall before: " + Firewall.Look(exe)); try { Firewall.Write(exe, true); } catch { foreach (var x in new[] { new object[] { "Name", Firewall.Rule }, new object[] { "ApplicationName", exe }, new object[] { "Protocol", 6 }, new object[] { "RemoteAddresses", "LocalSubnet" }, new object[] { "Direction", 1 }, new object[] { "Action", 1 }, new object[] { "Profiles", 0x7fffffff }, new object[] { "Enabled", true } }) { var o = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule")); try { if ((string)x[0] == "RemoteAddresses") o.GetType().InvokeMember("Protocol", System.Reflection.BindingFlags.SetProperty, null, o, new object[] { 6 }); o.GetType().InvokeMember((string)x[0], System.Reflection.BindingFlags.SetProperty, null, o, new[] { x[1] }); Console.WriteLine("  firewall takes " + x[0]); } catch (Exception e) { Console.WriteLine("  firewall refuses " + x[0] + ": " + e.GetBaseException().Message); } } throw; }
        ok("rule is there", Firewall.HasRule(exe) && Firewall.Look(exe) == Firewall.Way.Open); ok("not for another app", !Firewall.HasRule(exe + "x"));
        Firewall.Write(exe, true); var all = (System.Collections.IEnumerable)Read(Read(Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2")), "Rules"), null); int count = 0; foreach (var r in all) if ((Read(r, "Name") as string) == Firewall.Rule) { count++; ok("only the same network", (Read(r, "RemoteAddresses") as string) == "LocalSubnet" && (int)Read(r, "Protocol") == 6 && string.Equals(Read(r, "ApplicationName") as string, exe, StringComparison.OrdinalIgnoreCase)); } ok("only once", count == 1);
        var block = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("netsh", "advfirewall firewall add rule name=\"Project Gravel test block\" dir=in action=block program=\"" + exe + "\"") { UseShellExecute = false }); block.WaitForExit(); Console.WriteLine("  firewall blocked: " + Firewall.Look(exe)); ok("a NO from before is seen", Firewall.Look(exe) == Firewall.Way.Blocked || Firewall.Look(exe) == Firewall.Way.Open && count == 0); Firewall.Write(exe, true); ok("and taken away", Firewall.Look(exe) == Firewall.Way.Open);
        Firewall.Write(exe, false); ok("taken out again", !Firewall.HasRule(exe));
    }
    static object Read(object o, string name) { return name == null ? o : o.GetType().InvokeMember(name, System.Reflection.BindingFlags.GetProperty, null, o, null); }
}
