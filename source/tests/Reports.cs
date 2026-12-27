using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public static class ReportsTests
    {
        private const string SessionId = "session-test";
        private const string ScriptName = "<script>alert(1)</script>";
        private static readonly DateTime Start = new DateTime(2026, 12, 26, 21, 28, 0, DateTimeKind.Utc);

        public static List<string> Run(string tempFolder)
        {
            var failures = new List<string>();
            // These tests do not need to write any files.
            RunCase(failures, "Empty session", TestEmpty);
            RunCase(failures, "Session filtering and counters", TestCounters);
            RunCase(failures, "Peak players", TestPeak);
            RunCase(failures, "Top vehicles", TestTop);
            RunCase(failures, "Report formats", TestFormats);
            RunCase(failures, "Report comparison", TestCompare);
            return failures;
        }

        private static SessionInfo Info()
        {
            return new SessionInfo
            {
                Id = SessionId, HostName = "Test host", SiteName = "Test site",
                Notes = "Test notes", AppVersion = "1.0", GameBuild = "test-build",
                StartUtc = Start, EndUtc = Start.AddMinutes(90)
            };
        }

        private static ActivityEvent Event(string type, string player = "",
            string vehicle = "", string session = SessionId, string result = "ok")
        {
            return new ActivityEvent
            {
                Session = session, Type = type, Player = player, Vehicle = vehicle,
                Utc = Start.AddMinutes(5), Result = result
            };
        }

        private static void TestEmpty(List<string> failures)
        {
            SessionInfo info = Info();
            SessionReport report = SessionReports.Build(info, new ActivityEvent[0]);
            Expect(failures, report.Length == TimeSpan.FromMinutes(90), "Incorrect session length");
            Expect(failures, report.UniquePlayers == 0, "Empty session has players");
            Expect(failures, !report.PeakPlayers.HasValue, "Empty session has an invented peak");
            Expect(failures, report.Spawned == 0 && report.QRequests == 0 && report.QFailed == 0 &&
                report.Blocked == 0 && report.Returned == 0 && report.Recovered == 0 &&
                report.CleanedUp == 0 && report.Restrictions == 0 && report.ModErrors == 0,
                "Empty session has nonzero counters");
            Expect(failures, report.TopVehicles.Count == 0 && report.TopBlocked.Count == 0,
                "Empty session has top vehicles");
            Expect(failures, SessionReports.ToText(report).Contains("Peak players: not recorded"),
                "Text does not show unknown peak");
            Expect(failures, SessionReports.ToCsv(report).Contains("\"Peak players\",\"not recorded\""),
                "CSV does not show unknown peak");
            Expect(failures, SessionReports.ToHtml(report).Contains("not recorded"),
                "HTML does not show unknown peak");
            var json = Json(report);
            Expect(failures, json.ContainsKey("PeakPlayers") && json["PeakPlayers"] == null,
                "JSON unknown peak is not null");
            Expect(failures, (string)json["PeakPlayersStatus"] == "not recorded",
                "JSON does not label unknown peak");
            Expect(failures, SessionReports.Build(info, null).UniquePlayers == 0,
                "Null event collection is not treated as empty");
        }

        private static void TestCounters(List<string> failures)
        {
            var events = new List<ActivityEvent>
            {
                Event("spawn", "Player-A", "Loader"),
                Event("spawn", "player-a", "Loader"),
                Event("spawn", ScriptName, "Dumper"),
                Event("q_request", "PLAYER-A"),
                Event("q_failed", "player-a", result: "failed"),
                Event("blocked", ScriptName, "Dumper", result: "blocked"),
                Event("blocked", "", "Loader", result: "blocked"),
                Event("return", "Player-A"),
                Event("recovery", "Player-A"),
                Event("cleanup"),
                Event("restriction"),
                Event("mod_error", result: "failed"),
                Event("join", "Player-B"),
                Event("leave", "player-b"),
                Event("owner_change"),
                Event("permission_change"),
                Event("protection"),
                Event("lockdown"),
                Event("config_change"),
                Event("join", " "),
                null
            };

            foreach (string type in ActivityTypes.All)
                events.Add(Event(type, "Excluded", "Excluded vehicle", "other-session"));
            events.Add(Event("spawn", "Excluded", "Excluded vehicle", "SESSION-TEST"));

            SessionReport report = SessionReports.Build(Info(), events);
            Expect(failures, report.UniquePlayers == 3, "Unique players are not case-insensitive or session-filtered");
            Expect(failures, report.Spawned == 3, "Incorrect Spawned counter");
            Expect(failures, report.QRequests == 1, "Incorrect QRequests counter");
            Expect(failures, report.QFailed == 1, "Incorrect QFailed counter");
            Expect(failures, report.Blocked == 2, "Incorrect Blocked counter");
            Expect(failures, report.Returned == 1, "Incorrect Returned counter");
            Expect(failures, report.Recovered == 1, "Incorrect Recovered counter");
            Expect(failures, report.CleanedUp == 1, "Incorrect CleanedUp counter");
            Expect(failures, report.Restrictions == 1, "Incorrect Restrictions counter");
            Expect(failures, report.ModErrors == 1, "Incorrect ModErrors counter");
            Expect(failures, report.TopVehicles.All(n => n.Name != "Excluded vehicle") &&
                report.TopBlocked.All(n => n.Name != "Excluded vehicle"),
                "Top vehicles include another session");
            Expect(failures, !SessionReports.ToHtml(report).Contains(ScriptName),
                "Player name appears as active HTML");
        }

        private static void TestPeak(List<string> failures)
        {
            SessionInfo info = Info();
            info.Counts = new List<PlayerCount>();
            Expect(failures, !SessionReports.Build(info, null).PeakPlayers.HasValue, "Empty samples give a peak");
            info.Counts.Add(null);
            Expect(failures, !SessionReports.Build(info, null).PeakPlayers.HasValue, "Null samples give a peak");
            info.Counts.Add(new PlayerCount { Utc = Start, Players = 0 });
            Expect(failures, SessionReports.Build(info, null).PeakPlayers == 0, "Recorded zero is not a known peak");
            info.Counts.Add(new PlayerCount { Utc = Start.AddMinutes(10), Players = 7 });
            info.Counts.Add(new PlayerCount { Utc = Start.AddMinutes(20), Players = 4 });
            SessionReport report = SessionReports.Build(info, null);
            Expect(failures, report.PeakPlayers == 7, "Peak is not the largest sample");
            Expect(failures, SessionReports.ToText(report).Contains("Peak players: 7"), "Text shows wrong peak");
            Expect(failures, Convert.ToInt32(Json(report)["PeakPlayers"], CultureInfo.InvariantCulture) == 7,
                "JSON shows wrong peak");
        }

        private static void TestTop(List<string> failures)
        {
            var events = new List<ActivityEvent>();
            foreach (string type in new[] { "spawn", "blocked" })
            {
                foreach (string name in new[] { "Zulu", "Echo", "Delta", "Charlie", "Bravo", "Alpha" })
                    events.Add(Event(type, "", name));
                events.Add(Event(type, "", "Zulu"));
                events.Add(Event(type, "", ""));
            }
            SessionReport report = SessionReports.Build(Info(), events);
            string[] expected = { "Zulu", "Alpha", "Bravo", "Charlie", "Delta" };
            Expect(failures, report.TopVehicles.Select(n => n.Name).SequenceEqual(expected),
                "Top vehicles are not limited or sorted correctly");
            Expect(failures, report.TopBlocked.Select(n => n.Name).SequenceEqual(expected),
                "Top blocked are not limited or sorted correctly");
            Expect(failures, report.TopVehicles.Count == 5 && report.TopVehicles[0].Count == 2 &&
                report.TopVehicles.Skip(1).All(n => n.Count == 1), "Incorrect top vehicle totals");
            Expect(failures, report.TopBlocked.Count == 5 && report.TopBlocked[0].Count == 2 &&
                report.TopBlocked.Skip(1).All(n => n.Count == 1), "Incorrect top blocked totals");
            Expect(failures, report.Spawned == 8 && report.Blocked == 8,
                "Unnamed vehicles are not counted in summary totals");
        }

        private static void TestFormats(List<string> failures)
        {
            SessionInfo info = Info();
            info.HostName = ScriptName;
            info.SiteName = "Test & \"quoted\" <site>";
            info.Notes = "First line\r\nSecond line";
            info.Counts = new List<PlayerCount> { new PlayerCount { Utc = Start, Players = 2 } };
            SessionReport report = SessionReports.Build(info, new[]
            {
                Event("spawn", ScriptName, "=1+1"),
                Event("spawn", "Player-A", "+Test"),
                Event("spawn", "Player-A", "-Test"),
                Event("spawn", "Player-A", "@Test"),
                Event("spawn", "Player-A", "Test, \"quoted\""),
                Event("blocked", ScriptName, ScriptName, result: "blocked")
            });

            string text = SessionReports.ToText(report);
            string html = SessionReports.ToHtml(report);
            string csv = SessionReports.ToCsv(report);
            string local = Start.ToLocalTime().ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture);

            Expect(failures, text.Contains("different names") && html.Contains("different names"),
                "Text or HTML does not explain different names");
            Expect(failures, text.Contains(local) && html.Contains(local) && csv.Contains(local),
                "Local date format is incorrect");
            Expect(failures, text.Contains("Top blocked vehicles") && text.Contains("=1+1"),
                "Text is missing top vehicles");
            Expect(failures, html.StartsWith("<!DOCTYPE html>", StringComparison.Ordinal) &&
                html.Contains("</html>") && html.Contains("PROJECT GRAVEL SESSION REPORT"),
                "HTML is not a complete page");
            Expect(failures, html.IndexOf("<script", StringComparison.OrdinalIgnoreCase) < 0 &&
                html.Contains("&lt;script&gt;alert(1)&lt;/script&gt;"),
                "HTML does not escape hostile names");
            Expect(failures, html.Contains("Test &amp; &quot;quoted&quot; &lt;site&gt;"),
                "HTML does not escape special characters");
            Expect(failures, html.Contains("@media print") && !html.Contains("https://") &&
                !html.Contains("http://"), "HTML print styling or offline requirement is missing");

            Expect(failures, csv.StartsWith("\"Section\",\"Name\",\"Value\"\r\n", StringComparison.Ordinal),
                "CSV header is not fully quoted");
            foreach (string value in new[] { "=1+1", "+Test", "-Test", "@Test" })
                Expect(failures, csv.Contains("\"'" + value + "\""), "CSV formula not protected: " + value);
            Expect(failures, csv.Contains("\"Test, \"\"quoted\"\"\""),
                "CSV does not double quotes");
            Expect(failures, csv.Contains("\"First line\r\nSecond line\""), "CSV does not preserve quoted newlines");

            var json = Json(report);
            var details = (Dictionary<string, object>)json["Info"];
            Expect(failures, (string)details["StartUtc"] == Start.ToString("o", CultureInfo.InvariantCulture),
                "JSON start is not preserved in UTC");
            Expect(failures, (string)details["EndUtc"] == info.EndUtc.ToString("o", CultureInfo.InvariantCulture),
                "JSON end is not preserved in UTC");
            Expect(failures, (string)details["HostName"] == ScriptName,
                "JSON does not preserve the original value");
            Expect(failures, Convert.ToInt32(json["Spawned"], CultureInfo.InvariantCulture) == 5 &&
                Convert.ToInt32(json["UniquePlayers"], CultureInfo.InvariantCulture) == 2,
                "JSON summary counters are wrong");
            Expect(failures, json.ContainsKey("TopVehicles") && json.ContainsKey("TopBlocked"),
                "JSON is missing top vehicle lists");
        }

        private static void TestCompare(List<string> failures)
        {
            SessionInfo beforeInfo = Info();
            beforeInfo.Counts = new List<PlayerCount> { new PlayerCount { Utc = Start, Players = 2 } };
            SessionInfo afterInfo = Info();
            afterInfo.EndUtc = Start.AddMinutes(120);
            afterInfo.Counts = new List<PlayerCount> { new PlayerCount { Utc = Start, Players = 5 } };
            SessionReport before = SessionReports.Build(beforeInfo, new[] { Event("spawn", "Player-A", "Loader") });
            SessionReport after = SessionReports.Build(afterInfo, new[]
            {
                Event("blocked", "Player-A", "Loader"),
                Event("blocked", "Player-B", "Loader")
            });
            List<ReportChange> changes = SessionReports.Compare(before, after);
            ExpectChange(failures, changes, "Length (minutes)", 90, 120);
            ExpectChange(failures, changes, "UniquePlayers", 1, 2);
            ExpectChange(failures, changes, "PeakPlayers", 2, 5);
            ExpectChange(failures, changes, "Spawned", 1, 0);
            ExpectChange(failures, changes, "Blocked", 0, 2);
            Expect(failures, changes.Count == 5, "Comparison contains unchanged metrics");
            Expect(failures, SessionReports.Compare(before, before).Count == 0, "Identical reports have changes");
            SessionReport unknown = SessionReports.Build(Info(), null);
            Expect(failures, !SessionReports.Compare(before, unknown).Any(c => c.What == "PeakPlayers") &&
                !SessionReports.Compare(unknown, before).Any(c => c.What == "PeakPlayers"),
                "Comparison invents a value for an unknown peak");
        }

        private static Dictionary<string, object> Json(SessionReport report)
        {
            return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(
                SessionReports.ToJson(report));
        }

        private static void ExpectChange(List<string> failures, List<ReportChange> changes,
            string what, double before, double after)
        {
            Expect(failures, changes.Any(c => c.What == what && c.Before == before && c.After == after),
                "Missing or incorrect comparison: " + what);
        }

        private static void RunCase(List<string> failures, string name, Action<List<string>> test)
        {
            try { test(failures); }
            catch (Exception ex) { failures.Add(name + ": unexpected " + ex.GetType().Name + " - " + ex.Message); }
        }

        private static void Expect(List<string> failures, bool condition, string message)
        {
            if (!condition) failures.Add(message);
        }
    }
}
