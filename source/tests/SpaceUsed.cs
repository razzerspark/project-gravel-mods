using System.IO;
static class SpaceUsedTests {
    public static void Run(string root) {
        string path=Path.Combine(root,"space-test");
        RunTests.Ok("No folder created",!SpaceUsed.Read(path,()=>false).Present && !Directory.Exists(path));
        Directory.CreateDirectory(Path.Combine(path,"sub"));
        File.WriteAllBytes(Path.Combine(path,"a"),new byte[12]);
        File.WriteAllBytes(Path.Combine(path,"sub","b"),new byte[9]);
        var data=SpaceUsed.Read(path,()=>false);
        RunTests.Ok("Logical total",data.Bytes==21 && !data.Partial);
        RunTests.Ok("Cancellation marked",SpaceUsed.Read(path,()=>true).Partial);
    }
}
