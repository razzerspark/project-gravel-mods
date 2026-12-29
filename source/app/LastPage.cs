using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;

// Navigation only. Never store draft fields, actions, players or game commands.
class LastPage {
    public string Page,Query,Players,Fleet,Source,Workshop,Category,Rule;
    public bool Biggest,AllLog;
    public int Days;
    public long Date;
    public float Offset,Left,Right;
    public static float SafeOffset(float n) { return n>=0 && n<=10000000?n:0; }
    public static string Pick(string value,params string[] allowed) { return allowed.Contains(value)?value:allowed[0]; }
    public static string Scrub(string text) {
        if (string.IsNullOrEmpty(text) || text.Length>128 || text.Any(char.IsControl)) return "";
        return text;
    }
    public static string Secure(string text) {
        try { return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(Scrub(text)),null,DataProtectionScope.CurrentUser)); }
        catch { return ""; }
    }
    public string Search() {
        try { return Scrub(Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Query),null,DataProtectionScope.CurrentUser))); }
        catch { return ""; }
    }
}
partial class Window {
    bool CanResume(string id) {
        if (id=="home" || id=="help" || id=="credits") return true;
        if (string.IsNullOrEmpty(id) || !VisibleSections().Any(section => section.Children.Where((v,i) => i%2==0).Contains(id))) return false;
        if (SimpleMenu && (id=="zones" || id=="rules" || id=="limits" || id=="say")) return false;
        if ((id=="fleet" || id=="here") && (game==null || game.State=="guest")) return false;
        if (id=="pick") return Core.Installed("zz_q_vehicle")!="";
        if (id=="vehicles") return Core.Installed("vehicle_whitelist")!="";
        if (id=="paint") return Core.Installed("site_paint")!="";
        return true;
    }
    static bool HasQuery(string id) {
        return new[]{"fleet","pick","vehicles","limits","people","workshop","events"}.Contains(id);
    }
    string LastScroll() { return page=="groups"?"grouplist":page; }
    void RememberPage() {
        if (Environment.GetEnvironmentVariable("PG_TOUR")!=null) return;
        try {
            string route=qFor!="" || listFor!="" || carSession!=""?"home":Route;
            var info=new LastPage { Page=route, Query=HasQuery(route)?LastPage.Secure(find):"",
                Players=some,Fleet=part,Source=from,Workshop=shopShow,Category=kindOf,Rule=rulesTab,
                Biggest=shopBig,AllLog=allTime,Days=days,Date=day.Ticks,Offset=Off(LastScroll()),
                Left=Off("who"),Right=Off("latest") };
            Files.Put(Files.In("last-page.json"),Files.Json().Serialize(info));
        } catch (Exception error) { Problem.Note(error); }
    }
    void ResumePage() {
        if (Environment.GetEnvironmentVariable("PG_TOUR")!=null || Core.Game=="" || People.Damaged) return;
        try {
            string file=Files.In("last-page.json");
            if (!File.Exists(file) && !File.Exists(file+".bak")) return;
            var info=Files.Get<LastPage>(file);
            if (info==null || !CanResume(info.Page)) { Root("home"); return; }
            OpenRoute(info.Page);
            some=LastPage.Pick(info.Players,"ALL","HERE NOW","TRUSTED","STOPPED");
            part=LastPage.Pick(info.Fleet,"ALL","UNUSED","ROLLED","OWNER LEFT","PROTECTED");
            from=LastPage.Pick(info.Source,"ALL","MODS","GAME");
            shopShow=LastPage.Pick(info.Workshop,"ALL","ON","OFF");
            rulesTab=LastPage.Pick(info.Rule,"each","type","keep");
            kindOf=info.Category!=null && KindsOf.ContainsKey(info.Category)?info.Category:"ALL";
            shopBig=info.Biggest; allTime=info.AllLog;
            days=new[]{0,1,7,30}.Contains(info.Days)?info.Days:0;
            if (info.Days==-1 && info.Date>=new DateTime(1900,1,1).Ticks && info.Date<=DateTime.Today.Ticks) {
                days=-1; day=new DateTime(info.Date).Date;
            }
            if (HasQuery(info.Page)) box.Text=info.Search();
            scroll[LastScroll()]=LastPage.SafeOffset(info.Offset);
            scroll["who"]=LastPage.SafeOffset(info.Left);
            scroll["latest"]=LastPage.SafeOffset(info.Right);
            Look(true);
        } catch { Root("home"); }
    }
}
