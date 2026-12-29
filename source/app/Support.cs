// Only known fields cross this boundary. No source log line is copied.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

class SupportBundle {
    static readonly string[] ids={"host_tools","vehicle_whitelist","zz_q_vehicle","force_despawn","site_paint","live_dash","crew_sync","blocked_attempts_log"};
    static readonly string[] probes={"Game folder","Game version","Mod loader","Installed mods","Other loaders","Hotkeys","Settings","Folder access","Disk space","Last backup","Workshop","Update list"};
    static readonly string[] faults={"IOException","UnauthorizedAccessException","InvalidDataException","ArgumentException","FileNotFoundException","NullReferenceException","InvalidOperationException","WebException","OutOfMemoryException","FormatException","TimeoutException","IndexOutOfRangeException","ObjectDisposedException"};
    readonly Dictionary<string,string> parts=new Dictionary<string,string>();
    static string VersionText(string raw) { return Regex.IsMatch(raw??"",@"\A\d{1,3}(\.\d{1,3}){1,2}\z") ? raw : "unknown"; }
    static string[] Lines(string text) { return (text??"").Replace("\r","").Split('\n'); }
    public static SupportBundle Make(string report,int[] levels) {
        var result=new SupportBundle(); var input=Lines(report);
        var summary=new List<string> {"Project Gravel "+VersionText(Core.Version), Environment.Is64BitOperatingSystem?"Windows 64-bit":"Windows 32-bit"};
        foreach (string flag in new[]{"Dirt Town: not found","Mods started with the game: yes","Mods started with the game: no","The app is not the newest version."})
            if (input.Contains(flag) || input.Contains("- "+flag)) summary.Add(flag);
        foreach (var line in input) {
            if (line.StartsWith("Loader: ",StringComparison.Ordinal)) { summary.Add("Loader "+VersionText(line.Substring(8))); break; }
        }
        var mods=new List<string>();
        foreach (string id in ids) {
            var found=input.FirstOrDefault(s => s.StartsWith(id+" ",StringComparison.Ordinal));
            if (found==null) continue;
            var fields=found.Substring(id.Length+1).Split(',');
            string status=fields.Length==2 && new[]{" loaded"," not loaded"," switched itself off"}.Contains(fields[1])?fields[1]:" unknown";
            mods.Add(id+" "+VersionText(fields[0])+status);
        }
        var errors=new List<string>(); bool section=false;
        foreach (string s in input) {
            if (s.StartsWith("== ",StringComparison.Ordinal)) section=s=="== Faults in the app ==";
            else if (section && !string.IsNullOrWhiteSpace(s) && s!="none") {
                var kind=faults.FirstOrDefault(k => s.Contains(" "+k+":"));
                errors.Add(kind ?? "Other error");
            }
        }
        var health=new List<string>();
        if (levels!=null && levels.Length==probes.Length)
            for (int i=0;i<levels.Length;i++) health.Add(probes[i]+" - "+(levels[i]==0?"Fine":levels[i]==2?"Broken":"Review or unknown"));
        result.parts["report.txt"]=string.Join("\r\n",summary.Take(10).ToArray());
        result.parts["mods.txt"]=mods.Count==0?"No recognised entries":string.Join("\r\n",mods.ToArray());
        result.parts["errors.txt"]=errors.Count==0?"No recorded errors":string.Join("\r\n",errors.Skip(Math.Max(0,errors.Count-20)).ToArray());
        if (health.Count>0) result.parts["health.txt"]=string.Join("\r\n",health.ToArray());
        return result;
    }
    public string Preview() { return string.Join("\r\n\r\n",parts.Select(p => "== "+p.Key+" ==\r\n"+p.Value).ToArray()); }
    public byte[] Pack() {
        using (var data=new MemoryStream()) {
            using (var zip=new ZipArchive(data,ZipArchiveMode.Create,true)) foreach (var part in parts) {
                var entry=zip.CreateEntry(part.Key); byte[] b=Encoding.UTF8.GetBytes(part.Value);
                using (var stream=entry.Open()) stream.Write(b,0,b.Length);
            }
            if (data.Length>=1000000) throw new InvalidDataException();
            return data.ToArray();
        }
    }
    public void Save() {
        var bytes=Pack();
        string dir=Files.In("reports"); Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,"Project-Gravel-"+Guid.NewGuid().ToString("N").Substring(0,10)+".zip");
        using (var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write)) output.Write(bytes,0,bytes.Length);
        Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+path+"\"") { UseShellExecute=true });
    }
}

partial class Window {
    SupportBundle bundle;
    void BeginSupport() {
        bundle=SupportBundle.Make(problem,AppDomain.CurrentDomain.GetData("PG.Health.Levels") as int[]);
        reportLines=bundle.Preview().Replace("\r","").Split('\n'); scroll["report"]=0; Invalidate();
    }
    void EndSupport() {
        bundle=null; reportLines=problem.Replace("\r","").Split('\n'); scroll["report"]=0; Invalidate();
    }
}
