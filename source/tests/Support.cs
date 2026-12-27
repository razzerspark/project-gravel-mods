using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

static class SupportTests {
    public static void Run() {
        foreach (string name in new[]{"DemoMinerQQ","76561190000000001","https://example.invalid/webhook/DemoKey","192.0.2.17",@"C:\Users\DemoUserQQ\Game","DemoPCQQ","DemoChatQQ","DemoNoteQQ"}) {
            string[] samples={name.ToLowerInvariant(),name.ToUpperInvariant(),name.Insert(name.Length/2,"\r\n")};
            foreach (string sample in samples) {
                string input="Loader: "+sample+"\n== Faults in the app ==\n  IOException: "+sample+
                    "\n== Mods in the mods folder ==\nhost_tools "+sample+", loaded\n"+sample+"\nsite_paint 0.1, loaded";
                var bundle=SupportBundle.Make(input,new int[12]);
                string preview=bundle.Preview();
                var file=bundle.Pack();
                RunTests.Ok("Small",file.Length<1000000);
                using (var zip=new ZipArchive(new MemoryStream(file),ZipArchiveMode.Read)) {
                    RunTests.Ok("Entry count",zip.Entries.Count==4);
                    foreach (var e in zip.Entries) using (var sr=new StreamReader(e.Open())) {
                        string body=sr.ReadToEnd();
                        RunTests.Ok("Preview matches",preview.Contains("== "+e.Name+" ==\r\n"+body));
                        RunTests.Ok("No raw value",body.Replace("\r","").Replace("\n","").IndexOf(name,StringComparison.OrdinalIgnoreCase)<0);
                    }
                }
            }
        }
    }
}
