using System;
using System.IO;
using System.Linq;

static class HealthTests {
    public static void Run(PretendGame game) {
        game.Start();
        var data=new GravelHealth();
        if (Core.Home!=game.Home || Core.Game!=game.Game) throw new Exception("Pretend game only");
        string path=Path.Combine(game.Game,"version.dll");
        string saved=path+"."+Guid.NewGuid().ToString("N");
        bool existed=File.Exists(path);
        if (existed) File.Move(path,saved);
        try {
            data.Scan(false);
            RunTests.Ok("Missing loader",data.Rows[2].Level==2);
            File.WriteAllText(path,"DT-MOD-LOADER-VERSION="+Core.Book.LoaderVersion);
            data.Scan(false);
            RunTests.Ok("Matching loader",data.Rows[2].Level==0);
        } finally {
            if (File.Exists(path)) File.Delete(path);
            if (existed) File.Move(saved,path);
        }
        RunTests.Ok("Twelve checks",data.Rows.Count==12);
        RunTests.Ok("Known test folder",data.Rows[0].Level==0);
        RunTests.Ok("No network check cannot pass",data.Rows.Last().Level==3);
        RunTests.Ok("Grey mark",data.Rows.Last().Mark=="NOT CHECKED");
        foreach (var row in data.Rows) {
            foreach (int state in new[]{0,1,2,3}) {
                var result=HealthRow.Probe(row.Title,() => new HealthRow("",state,"example"));
                RunTests.Ok(row.Title,result.Level==state && result.Title==row.Title && result.Mark!="");
            }
            RunTests.Ok(row.Title+" unreadable",HealthRow.Probe(row.Title,() => { throw new Exception(); }).Level==3);
        }
    }
}
