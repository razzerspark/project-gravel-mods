static class ReasonTests {
    public static void Run() {
        RunTests.Ok("Nothing to undo",GreyReason.For("gm undo",false,"zones")[1].Contains("undo"));
        RunTests.Ok("An unknown button claims no task",!GreyReason.For("something new",false,"zones")[1].Contains("task"));
        RunTests.Ok("Numeric edge",GreyReason.For("less z9",false,"zones")[1].Contains("limit"));
        RunTests.Ok("Preset picker",GreyReason.For("less site 1",false,"sites")[2]=="presets");
        RunTests.Ok("Missing path",GreyReason.For("launch",false,"mods")[2]=="settings");
        RunTests.Ok("Busy overrides launch",GreyReason.For("launch",true,"mods")[2]=="");
        RunTests.Ok("Host Tools",GreyReason.For("light z 4",false,"zones")[2]=="mods");
    }
}
