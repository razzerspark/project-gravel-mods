using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public static class ActivityTests
    {
        private static readonly DateTime Start = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static List<string> Run(string tempFolder)
        {
            var failed = new List<string>();
            string root = null;
            try
            {
                root = Path.Combine(Path.GetFullPath(tempFolder), "activity-tests-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(root);
                RunCheck(failed, "Concurrent writes", () => ConcurrentWrites(Path.Combine(root, "concurrent"), failed));
                RunCheck(failed, "Filters and paging", () => Filters(Path.Combine(root, "filters"), failed));
                RunCheck(failed, "Rotation and damaged lines", () => Rotation(Path.Combine(root, "rotation"), failed));
                RunCheck(failed, "Old files", () => Retention(Path.Combine(root, "retention"), failed));
                RunCheck(failed, "Exports", () => Exports(failed));
                RunCheck(failed, "Empty folder and clear", () => Empty(Path.Combine(root, "empty"), failed));
            }
            catch (Exception ex)
            {
                failed.Add("Test setup failed: " + ex.GetType().Name);
            }
            finally
            {
                if (root != null && Directory.Exists(root))
                {
                    try { Directory.Delete(root, true); }
                    catch (Exception ex) { failed.Add("Test cleanup failed: " + ex.GetType().Name); }
                }
            }
            return failed;
        }

        private static void RunCheck(List<string> failed, string name, Action action)
        {
            try { action(); }
            catch (Exception ex) { failed.Add(name + " threw " + ex.GetType().Name + "."); }
        }

        private static void Check(List<string> failed, bool condition, string message)
        {
            if (!condition) failed.Add(message);
        }

        private static ActivityEvent Event(int number)
        {
            return new ActivityEvent
            {
                Utc = Start.AddSeconds(number), Session = "session-a",
                Type = ActivityTypes.All[0], Player = "player-a", Vehicle = "vehicle-a",
                FleetNumber = "F01", Result = "ok", Reason = "", Admin = ""
            };
        }

        private static ActivityQuery All()
        {
            return new ActivityQuery { Take = 20000 };
        }

        private static void ConcurrentWrites(string folder, List<string> failed)
        {
            var errors = new List<Exception>();
            using (var start = new ManualResetEvent(false))
            using (var store = new ActivityStore(folder, 64 * 1024 * 1024, 0))
            {
                var threads = new Thread[4];
                for (int t = 0; t < threads.Length; t++)
                {
                    int group = t;
                    threads[t] = new Thread(() =>
                    {
                        try
                        {
                            start.WaitOne();
                            for (int i = 0; i < 2500; i++)
                                store.Add(Event(group * 2500 + i));
                        }
                        catch (Exception ex) { lock (errors) { errors.Add(ex); } }
                    });
                    threads[t].IsBackground = true;
                    threads[t].Start();
                }
                start.Set();
                foreach (Thread thread in threads) thread.Join();
                Check(failed, errors.Count == 0, "A producer thread failed.");
                store.Flush();
                Check(failed, store.Find(All()).TotalMatches == 10000, "Flush lost concurrent events.");
                // Dispose must persist events even without a final Flush.
                store.Add(Event(10000));
            }

            using (var reopened = new ActivityStore(folder, 64 * 1024 * 1024, 0))
            {
                ActivityPage page = reopened.Find(All());
                Check(failed, page.TotalMatches == 10001 && page.Events.Count == 10001,
                    "Reopening did not recover all 10,001 events.");
                Check(failed, page.Events.Select(e => e.Id).Distinct().Count() == 10001 &&
                    page.Events.All(e => !string.IsNullOrEmpty(e.Id)), "Event IDs were missing or duplicated.");
                Check(failed, page.Events.Select(e => e.Utc).Distinct().Count() == 10001,
                    "Concurrent event timestamps were lost or duplicated.");
                Check(failed, page.Events.Select(e => e.Utc).SequenceEqual(
                    page.Events.Select(e => e.Utc).OrderByDescending(d => d)), "Events were not newest first.");
                Check(failed, page.Events.Count > 0 && page.Events[0].Utc == Start.AddSeconds(10000),
                    "The newest event was missing.");
            }
        }

        private static void Filters(string folder, List<string> failed)
        {
            using (var store = new ActivityStore(folder, 1024 * 1024, 0))
            {
                ActivityEvent a = Event(10);
                a.Player = "Alpha";
                a.Vehicle = "Loader";
                a.Session = "SESSION-X";
                a.Type = "blocked";
                a.Reason = "Capacity reached";
                a.FleetNumber = "EX01";
                a.Admin = "Moderator";
                store.Add(a);
                Check(failed, !string.IsNullOrEmpty(a.Id), "Add did not generate an ID.");
                a.Player = "Changed";
                ActivityEvent b = Event(20);
                b.Session = "session-x";
                store.Add(b);
                store.Add(Event(30));
                ActivityEvent clean = Event(40);
                clean.Reason = "a\r\nb\tc" + new string('x', 400);
                clean.Player = null;
                store.Add(clean);

                // Include queued entries as well as committed entries.
                Check(failed, store.Find(All()).TotalMatches == 4, "Queued events were missing from Find.");
                store.Flush();
                var queries = new[]
                {
                    new ActivityQuery { Player = "ALPHA" },
                    new ActivityQuery { Vehicle = "loader" },
                    new ActivityQuery { Session = "SESSION-X", Player = "alpha" },
                    new ActivityQuery { Type = "BLOCKED" },
                    new ActivityQuery { Text = "LPH" },
                    new ActivityQuery { Text = "OAD" },
                    new ActivityQuery { Text = "CAPACITY" },
                    new ActivityQuery { Text = "ex01" },
                    new ActivityQuery { Text = "MODERATOR" },
                    new ActivityQuery { FromUtc = Start.AddSeconds(10), ToUtc = Start.AddSeconds(10) }
                };
                for (int i = 0; i < queries.Length; i++)
                {
                    ActivityPage result = store.Find(queries[i]);
                    Check(failed, result.TotalMatches == 1 && result.Events.Count == 1 &&
                        result.Events[0].Id == a.Id, "Filter " + i + " returned the wrong events.");
                }

                Check(failed, store.Find(new ActivityQuery { Session = "session-x" }).TotalMatches == 2,
                    "Session matching was not case insensitive.");
                Check(failed, store.Find(new ActivityQuery { Player = "Alp" }).TotalMatches == 0,
                    "Player filter was not an exact match.");
                Check(failed, store.Find(new ActivityQuery { Vehicle = "Load" }).TotalMatches == 0,
                    "Vehicle filter was not an exact match.");
                Check(failed, store.Find(new ActivityQuery { Session = "session" }).TotalMatches == 0,
                    "Session filter was not an exact match.");
                Check(failed, store.Find(new ActivityQuery { Type = "block" }).TotalMatches == 0,
                    "Type filter was not an exact match.");
                Check(failed, store.Find(new ActivityQuery { Player = "Alpha", Type = "spawn" }).TotalMatches == 0,
                    "Combined filters did not use AND.");
                Check(failed, store.Find(new ActivityQuery { ToUtc = Start }).TotalMatches == 0,
                    "An out-of-range date filter matched events.");
                Check(failed, store.Sessions().Count == 2, "Sessions did not remove case-insensitive duplicates.");

                ActivityPage page = store.Find(new ActivityQuery { Skip = 1, Take = 2 });
                Check(failed, page.TotalMatches == 4 && page.Events.Count == 2 &&
                    page.Events[0].Utc == Start.AddSeconds(30) && page.Events[1].Utc == Start.AddSeconds(20),
                    "Paging did not return the correct events and total.");
                Check(failed, store.Find(new ActivityQuery { Skip = 4, Take = 2 }).Events.Count == 0,
                    "Paging past the end returned events.");
                ActivityPage newest = store.Find(new ActivityQuery { Take = 1 });
                Check(failed, newest.Events.Count == 1 && newest.Events[0].Reason.Length == 300 &&
                    newest.Events[0].Reason.StartsWith("a  b c", StringComparison.Ordinal) &&
                    newest.Events[0].Player == "", "Value cleaning was incorrect.");
            }
        }

        private static void Rotation(string folder, List<string> failed)
        {
            string current = Path.Combine(folder, "activity.jsonl");
            using (var store = new ActivityStore(folder, 800, 0))
            {
                for (int i = 0; i < 40; i++)
                    store.Add(Event(i));
                store.Flush();
                string[] archives = Directory.GetFiles(folder, "activity-*.jsonl");
                Check(failed, archives.Length > 1, "The activity file did not rotate repeatedly.");
                Check(failed, File.Exists(current), "Rotation did not start a new current file.");
                Check(failed, store.Find(All()).TotalMatches == 40, "Rotation lost events.");
                foreach (string file in archives)
                {
                    using (var stream = File.OpenRead(file))
                    {
                        Check(failed, stream.Length > 800, "A file rotated before passing its size limit.");
                        Check(failed, stream.ReadByte() != 239 || stream.ReadByte() != 187 ||
                            stream.ReadByte() != 191, "An activity file had a UTF-8 BOM.");
                    }
                }
            }

            if (!File.Exists(current)) File.WriteAllText(current, "", new UTF8Encoding(false));
            File.AppendAllText(current, "{\"Id\":\"broken", new UTF8Encoding(false));

            using (var store = new ActivityStore(folder, 800, 0))
            {
                Check(failed, store.Find(All()).TotalMatches == 40, "A damaged line broke Find.");
                store.Add(Event(100));
                store.Flush();
                Check(failed, store.Find(All()).TotalMatches == 41,
                    "Writing after a damaged final line lost an event.");
                Check(failed, store.Find(new ActivityQuery { FromUtc = Start.AddSeconds(100) }).TotalMatches == 1,
                    "Date filtering after rotation was incorrect.");
                Check(failed, store.Find(new ActivityQuery { FromUtc = Start.AddSeconds(100) }).TotalMatches == 1,
                    "Cached date filtering was incorrect.");
            }
        }

        private static void Retention(string folder, List<string> failed)
        {
            Directory.CreateDirectory(folder);
            string old = Path.Combine(folder, "activity-20200101-000000.jsonl");
            string oldSuffix = Path.Combine(folder, "activity-20200101-000000-2.jsonl");
            string recent = Path.Combine(folder, "activity-20200110-000000.jsonl");
            string unrelated = Path.Combine(folder, "other.jsonl");
            string current = Path.Combine(folder, "activity.jsonl");
            string nested = Path.Combine(folder, "nested");
            Directory.CreateDirectory(nested);
            string nestedOld = Path.Combine(nested, "activity-20200101-000000.jsonl");
            foreach (string path in new[] { old, oldSuffix, recent, unrelated, current, nestedOld })
                File.WriteAllText(path, "", new UTF8Encoding(false));

            using (var store = new ActivityStore(folder, 1024, 0))
                Check(failed, store.RemoveOld(Start.AddDays(10)) == 0 && File.Exists(old),
                    "keepDays = 0 did not preserve old files.");

            using (var store = new ActivityStore(folder, 1024, 3))
            {
                Check(failed, store.RemoveOld(Start.AddDays(10)) == 2, "Retention returned the wrong count.");
                Check(failed, !File.Exists(old) && !File.Exists(oldSuffix) && File.Exists(recent),
                    "Retention deleted or kept the wrong archive.");
                Check(failed, File.Exists(current) && File.Exists(unrelated) && File.Exists(nestedOld),
                    "Retention deleted a current, unrelated or nested file.");
            }
        }

        private static void Exports(List<string> failed)
        {
            ActivityEvent e = Event(1);
            e.Id = "id-a";
            e.Player = "=1+1";
            e.Vehicle = "+1";
            e.Session = "-1";
            e.Admin = "@value";
            e.Reason = "A \"quote\", comma";
            var events = new[] { e };
            string csv = ActivityStore.ToCsv(events);
            Check(failed, csv.Contains("\"'=1+1\"") && csv.Contains("\"'+1\"") &&
                csv.Contains("\"'-1\"") && csv.Contains("\"'@value\""), "CSV formula protection failed.");
            Check(failed, csv.Contains("\"A \"\"quote\"\", comma\""), "CSV quoting failed.");
            Check(failed, csv.StartsWith("\"Id\",\"Utc\"", StringComparison.Ordinal), "CSV headings were missing.");
            var items = new JavaScriptSerializer().Deserialize<List<ActivityEvent>>(ActivityStore.ToJson(events));
            Check(failed, items.Count == 1 && items[0].Id == e.Id && items[0].Reason == e.Reason,
                "JSON export did not round-trip.");
            Check(failed, ActivityStore.ToText(events).Contains("Player: =1+1"),
                "Text export did not include the player.");
        }

        private static void Empty(string folder, List<string> failed)
        {
            using (var store = new ActivityStore(folder, 1024, 0))
            {
                ActivityPage page = store.Find(new ActivityQuery());
                Check(failed, page.Events.Count == 0 && page.TotalMatches == 0 &&
                    store.Sessions().Count == 0, "An empty folder did not return empty results.");
                Check(failed, ActivityStore.ToJson(page.Events) == "[]" &&
                    ActivityStore.ToText(page.Events) == "", "Empty exports were incorrect.");
                store.Flush();
                store.Add(Event(1));
                store.Flush();
                store.Add(Event(2));
                string unrelated = Path.Combine(folder, "keep.txt");
                File.WriteAllText(unrelated, "keep");
                store.Clear();
                Check(failed, store.Find(All()).TotalMatches == 0 && store.Sessions().Count == 0,
                    "Clear did not remove saved and queued events.");
                Check(failed, File.Exists(unrelated), "Clear removed an unrelated file.");
                store.Add(Event(3));
            }
            using (var reopened = new ActivityStore(folder, 1024, 0))
                Check(failed, reopened.Find(All()).TotalMatches == 1, "Clear or Dispose left incorrect data.");
        }
    }
}
