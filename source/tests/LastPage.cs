static class LastPageTests {
    public static void Run() {
        RunTests.Ok("Valid offset",LastPage.SafeOffset(450)==450);
        RunTests.Ok("Invalid offset",LastPage.SafeOffset(float.NaN)==0 && LastPage.SafeOffset(-3)==0);
        RunTests.Ok("Obsolete filter",LastPage.Pick("removed","ALL","ON")=="ALL");
        RunTests.Ok("Controls rejected",LastPage.Scrub("a\nb")=="");
        RunTests.Ok("Unreadable query",new LastPage {Query="!"}.Search()=="");
        var item=Files.Json().Deserialize<LastPage>(Files.Json().Serialize(new LastPage {Page="events",Offset=77,Category="HOST"}));
        RunTests.Ok("Event filter round trip",item.Page=="events" && item.Offset==77 && item.Category=="HOST");
    }
}
