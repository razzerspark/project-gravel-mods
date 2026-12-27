using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

static partial class Core {
    public static bool HealthList() {
        var data=Download("mods.json",null);
        return global::Book.Read(Encoding.UTF8.GetString(data).TrimStart('\uFEFF'))!=null;
    }
    public static bool HealthSettings() {
        return File.ReadAllLines(SettingsFile).Any(line => line.Contains("=") && Defaults.Any(d => d[0]==line.Split('=')[0].Trim()));
    }
}
class HealthRow {
    public string Title,Text,Route;
    public int Level;
    public HealthRow(string title,int level,string text,string route="") { Title=title; Level=level; Text=text; Route=route; }
    public string Mark { get { return Level==3 ? "NOT CHECKED" : Level==0 ? "FINE" : Level==2 ? "BROKEN" : "LOOK AT THIS"; } }
    public static HealthRow Probe(string title,Func<HealthRow> work) {
        try { var row=work(); if (row!=null) { row.Title=title; return row; } } catch { }
        return new HealthRow(title,3,"Required data could not be read.");
    }
}
class GravelHealth {
    public List<HealthRow> Rows=new List<HealthRow>(), Details=new List<HealthRow>();
    void Check(string title,Func<HealthRow> f) { Rows.Add(HealthRow.Probe(title,f)); }
    static HealthRow Skip(string reason) { return new HealthRow("",3,reason); }
    static HealthRow Good(string text) { return new HealthRow("",0,text); }
    static HealthRow Look(string text,string route) { return new HealthRow("",1,text,route); }
    static HealthRow Bad(string text,string route) { return new HealthRow("",2,text,route); }
    static HealthRow ModState(Mod m,Core.Report now) {
        string installed=Core.Installed(m.Id);
        if (installed=="") return Bad("Missing mod details.","mods");
        if (!Core.Fits(m)) return Bad("This mod does not fit your game.","mods");
        if (installed!=m.Version) return Look("Version differs from the update list.","mods");
        var payload=Core.Resource(Path.GetFileName(m.File));
        if (payload==null) return null;
        using (var zip=new ZipArchive(new MemoryStream(payload),ZipArchiveMode.Read)) {
            if (!zip.Entries.Any(e => e.Name=="mod.toml")) return null;
            foreach (var e in zip.Entries) {
                if (e.Name!=e.FullName || e.Name=="." || e.Name=="..") return null;
                var item=new FileInfo(Path.Combine(Core.ModDir(m.Id),e.Name));
                if (!item.Exists || item.Length==0) return Bad("A mod file is missing or empty.","mods");
            }
        }
        if (now.Refused(m)) return Bad("The loader refused this mod.","mods");
        if (!now.LoaderRan || now.Log=="") return Look("No loader record yet.","mods");
        return now.Loaded(m)?Good("Files, version, game and last load match."):Look("Last load not confirmed.","mods");
    }
    public void Scan(bool network) {
        Rows.Clear(); Details.Clear();
        string path=Core.Game;
        bool found=Core.IsGame(path);
        Check("Game folder",() => found?Good("Dirt Town found."):Bad("Dirt Town was not found.","settings"));
        Check("Game version",() => !found?Skip("Game folder unavailable."):Core.Build()==""?Look("Unknown game version.","updates"):Good("Known game version."));
        Check("Mod loader",() => !found?Skip("Game folder unavailable."):Core.LoaderVersion()==Core.Book.LoaderVersion?Good("Loader version matches."):Bad("Loader missing or different.","mods"));
        Check("Installed mods",() => {
            if (!found || !Directory.Exists(Core.Mods)) return found ? Look("No managed mods found.","mods") : Skip("Game folder unavailable.");
            var dirs=Directory.GetDirectories(Core.Mods);
            var now=Core.Now();
            foreach (var m in Core.Book.Mods) {
                if (!dirs.Contains(Core.ModDir(m.Id),StringComparer.OrdinalIgnoreCase)) continue;
                Details.Add(HealthRow.Probe(m.Name,() => ModState(m,now)));
            }
            if (Details.Count==0) return Look("No managed mods found.","mods");
            int worst=Details.Any(d => d.Level==2)?2:Details.Any(d => d.Level==1)?1:Details.Any(d => d.Level==3)?3:0;
            return new HealthRow("",worst,worst==0?"All installed mods passed.":"Check individual mods.","details");
        });
        Check("Other loaders",() => !found || Core.LoaderVersion()==""?Skip("No loader to compare."):Core.Rival()==""?Good("No conflict detected."):Bad("Another loader was detected.","mods"));
        Check("Hotkeys",() => !found?Skip("Game folder unavailable."):Core.Clashes().Count==0?Good("No shared keys detected."):Look("Two actions share a key.","settings"));
        Check("Settings",() => Core.HealthSettings()?Good("Settings are readable."):Bad("No recognised settings found.","settings"));
        Check("Folder access",() => {
            if (!found) return Skip("Game folder unavailable.");
            if (File.Exists(Path.Combine(path,"project_gravel_test.tmp"))) return Skip("Check file already exists.");
            return Core.CanWrite()?Good("Write check passed."):Bad("Write check failed.","");
        });
        Check("Disk space",() => {
            if (!found) return Skip("Game folder unavailable.");
            long space=new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))).AvailableFreeSpace;
            return space<512L*1024*1024?Look("Less than 512 MB free.",""):Good("At least 512 MB free.");
        });
        Check("Last backup",() => {
            var store=Vault.Store;
            var latest=store.All().OrderByDescending(b => b.Utc).FirstOrDefault();
            if (latest==null) return Look("No backup found.","backups");
            if (!store.Verify(latest.Id).Good) return Bad("Backup verification failed.","backups");
            return DateTime.UtcNow-latest.Utc>TimeSpan.FromDays(7)?Look("Last backup over a week ago.","backups"):Good("Latest backup verified.");
        });
        Check("Workshop",() => {
            if (!found) return Skip("Game folder unavailable.");
            Core.CountShop();
            if (Core.ShopAll==0) return Skip("No Workshop entries to check.");
            return new HealthRow("",0,Core.ShopOn+" of "+Core.ShopAll+" enabled","workshop");
        });
        Check("Update list",() => {
            if (!network) return Skip("Network check disabled.");
            try { return Core.HealthList()?Good("Update list reachable."):Skip("Update list unreadable."); }
            catch (System.Net.WebException) { return Skip("Offline or GitHub unreachable."); }
            catch (Oops error) { return Skip(error.Message.StartsWith("Could not reach")?"Offline or GitHub unreachable.":"Update list unavailable or unreadable."); }
        });
    }
}
partial class Window {
    GravelHealth lastHealth;
    bool healthPending, healthDetails;
    void ReadHealth() {
        if (healthPending) return;
        AppDomain.CurrentDomain.SetData("PG.Health.Levels",null);
        healthPending=true; healthDetails=false;
        string source=Core.Game;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate {
            var data=new GravelHealth();
            try { data.Scan(true); } catch { data=null; }
            try { BeginInvoke((Action)delegate {
                healthPending=false;
                lastHealth=Core.Game==source ? data : null;
                if (lastHealth!=null) AppDomain.CurrentDomain.SetData("PG.Health.Levels",lastHealth.Rows.Select(row => row.Level).ToArray());
                Invalidate();
            }); } catch (InvalidOperationException) { }
        });
    }
    void HealthPage() {
        Title(healthDetails?"INSTALLED MODS":"HEALTH CHECK",1060);
        Hollow("health back","BACK",1390,175,163,46,16,() => { if (healthDetails) healthDetails=false; else Back(); });
        Solid("health refresh","CHECK AGAIN",1076,175,290,46,16,ReadHealth,!healthPending);
        if (healthPending || lastHealth==null) { T(healthPending?"Checking your installation...":"I could not check that.",text,19,Grey,268,273); return; }
        float y=247;
        foreach (var row in (healthDetails?lastHealth.Details:lastHealth.Rows).Take(12)) {
            var item=row; var c=item.Level==0?Green:item.Level==1?Orange:item.Level==3?Grey:Red;
            Box(268,y,1284,50,9,Panel_,Edge);
            N(Lang.Of(item.Title),bold,17,White,285,y+25,238);
            T(item.Level==0?"+":item.Level==3?"–":"!",bold,21,c,532,y+25);
            T(item.Mark,head,15,c,557,y+25,0,200);
            T(item.Text,text,16,White,770,y+25,0,534);
            if (item.Route!="") Hollow("health "+y,item.Route=="details"?"DETAILS":item.Route=="updates"?"CHECK FOR UPDATES":item.Route.ToUpperInvariant(),1312,y+3,222,44,14,() => {
                if (item.Route=="details") healthDetails=true;
                else if (item.Route=="updates") CheckAll();
                else Go(item.Route);
            });
            y+=56;
        }
    }
}
