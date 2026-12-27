using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public static class PresetsTests
    {
        public static List<string> Run(string tempFolder)
        {
            var failures = new List<string>();
            string folder = null;
            try
            {
                folder = Path.Combine(Path.GetFullPath(tempFolder), "presets-test-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                RunCheck(failures, "Save, load, update, duplicate and delete", delegate
                {
                    var store = new PresetStore(Path.Combine(folder, "store"));
                    SitePreset original = Sample();
                    store.Save(original);
                    Assert(!string.IsNullOrEmpty(original.Id), "No id was generated.");
                    Assert(original.ChangedUtc.Kind == DateTimeKind.Utc, "ChangedUtc is not UTC.");
                    Assert(store.All().Count == 1, "Preset was not saved.");
                    SitePreset loaded = store.Get(original.Id);
                    Assert(loaded != null && loaded.Name == original.Name &&
                        loaded.ModSettings["mod-a"]["speed"] == "1", "Preset settings did not load.");
                    loaded.ModSettings["mod-a"]["speed"] = "4";
                    store.Save(loaded);
                    Assert(store.Get(original.Id).ModSettings["mod-a"]["speed"] == "4", "Update was not saved.");
                    SitePreset copy = store.Duplicate(original.Id, "Second preset");
                    Assert(copy != null && copy.Id != original.Id && copy.Name == "Second preset", "Duplicate was not independent.");
                    copy.ModSettings["mod-a"]["speed"] = "9";
                    store.Save(copy);
                    Assert(store.Get(original.Id).ModSettings["mod-a"]["speed"] == "4", "Duplicate changed the source.");
                    Assert(store.Delete(copy.Id), "Delete did not report success.");
                    Assert(store.Get(copy.Id) == null && !store.Delete(copy.Id), "Deleted preset remains.");
                    Assert(store.Get("..\\..\\x") == null && !store.Delete("..\\..\\x"), "Unsafe path was accepted.");
                    Assert(store.All().Count == 1, "Unexpected preset count.");
                });

                RunCheck(failures, "Damaged file is skipped and left alone", delegate
                {
                    string path = Path.Combine(folder, "damaged");
                    var store = new PresetStore(path);
                    var preset = Sample();
                    store.Save(preset);
                    string badFile = Path.Combine(path, "broken.json");
                    File.WriteAllText(badFile, "{broken");
                    var all = store.All();
                    Assert(all.Count == 1 && all[0].Id == preset.Id, "Good preset was not loaded.");
                    Assert(File.ReadAllText(badFile) == "{broken", "Damaged file was changed.");
                });

                RunCheck(failures, "Compare changed, added and removed settings", delegate
                {
                    SitePreset a = Sample();
                    SitePreset b = Sample();
                    a.ModSettings["mod-a"]["removed"] = "old";
                    b.ModSettings["mod-a"]["speed"] = "2";
                    b.ModSettings["mod-a"]["added"] = "new";
                    var diff = PresetStore.Compare(a, b);
                    Assert(diff.Count == 3, "Expected exactly three differences.");
                    Assert(diff.Any(d => d.Where.EndsWith("speed", StringComparison.Ordinal) &&
                        d.Before == "1" && d.After == "2"), "Changed setting missing.");
                    Assert(diff.Any(d => d.Where.EndsWith("added", StringComparison.Ordinal) &&
                        d.Before == "" && d.After == "new"), "Added setting missing.");
                    Assert(diff.Any(d => d.Where.EndsWith("removed", StringComparison.Ordinal) &&
                        d.Before == "old" && d.After == ""), "Removed setting missing.");
                    Assert(PresetStore.Compare(a, a).Count == 0, "Identical presets differ.");
                    b.ModVersions["mod-a"] = "2";
                    b.Parts["rules"] = "{\"enabled\":false}";
                    Assert(PresetStore.Compare(a, b).Count == 5, "Version or part difference missing.");
                    a.ModSettings["mod-a"]["empty"] = "";
                    Assert(PresetStore.Compare(a, b).Any(d => d.Where.EndsWith("empty", StringComparison.Ordinal)), "Empty removal missing.");
                });

                RunCheck(failures, "Reject bad preset ids, mod ids and setting names", delegate
                {
                    var serializer = new JavaScriptSerializer();
                    SitePreset preset = Sample();
                    preset.Id = "..\\..\\x";
                    RejectPreset(serializer.Serialize(preset));
                    preset.Id = null;
                    preset.ModVersions["..\\..\\x"] = "1";
                    RejectPreset(serializer.Serialize(preset));
                    preset.ModVersions.Remove("..\\..\\x");
                    preset.ModSettings["..\\..\\x"] = new Dictionary<string, string>();
                    RejectPreset(serializer.Serialize(preset));
                    preset.ModSettings.Remove("..\\..\\x");
                    preset.ModSettings["mod-a"]["bad/name"] = "1";
                    RejectPreset(serializer.Serialize(preset));
                    preset.ModSettings["mod-a"].Remove("bad/name");
                    preset.ModSettings["mod-a"]["speed"] = "1\n2";
                    RejectPreset(serializer.Serialize(preset));
                    preset.ModSettings["mod-a"]["speed"] = new string('x', 501);
                    RejectPreset(serializer.Serialize(preset));
                    preset.ModSettings["mod-a"]["speed"] = new string('x', 500);
                    preset.Id = "old-id";
                    string problem;
                    var imported = PresetStore.Import(serializer.Serialize(preset), out problem);
                    Assert(imported != null && string.IsNullOrEmpty(problem) &&
                        imported.Id != preset.Id && imported.ModSettings["mod-a"]["speed"].Length == 500,
                        "Valid import did not get a fresh id.");
                    var importedAgain = PresetStore.Import(serializer.Serialize(preset), out problem);
                    Assert(importedAgain != null && importedAgain.Id != imported.Id, "Import reused an id.");
                });

                RunCheck(failures, "Reject malformed and oversized JSON", delegate
                {
                    RejectPreset("not JSON");
                    RejectPreset("{'ModSettings':{}}");
                    RejectPreset("{\"ModSettings\":{},}");
                    RejectPreset(new string(' ', 2 * 1024 * 1024 + 1));
                    RejectPreset("{\"ModSettings\":{},\"Notes\":\"" + new string('\u00e9', 1100000) + "\"}");
                    RejectPreset("{\"ModSettings\":{},\"Parts\":{\"rules\":\"not JSON\"}}");
                    string problem;
                    Assert(Handovers.Import(new string(' ', 2 * 1024 * 1024 + 1), out problem) == null &&
                        !string.IsNullOrEmpty(problem), "Oversized handover was accepted.");
                });

                RunCheck(failures, "Remove secret keys at every depth without changing original", delegate
                {
                    SitePreset preset = Sample();
                    AddSensitiveFields(preset);
                    string exported = PresetStore.Export(preset);
                    AssertClean(exported);
                    string problem;
                    SitePreset imported = PresetStore.Import(exported, out problem);
                    Assert(imported != null && imported.ModSettings["mod-a"]["speed"] == "1", "Safe setting was lost.");
                    Assert(imported.Parts["rules"].Contains("keep"), "Safe nested key was lost.");
                    Assert(preset.ModSettings["mod-a"].ContainsKey("ApiTOKEN") &&
                        preset.Parts["rules"].Contains("privateSecret"), "Export changed the original.");
                    var handover = new Handover { Settings = preset };
                    handover.Statistics["secret-count"] = 1;
                    handover.Statistics["loads"] = 2;
                    string handoverExport = Handovers.Export(handover);
                    AssertClean(handoverExport);
                    var importedHandover = Handovers.Import(handoverExport, out problem);
                    Assert(importedHandover != null && importedHandover.Statistics["loads"] == 2,
                        "Safe statistic was lost.");
                });

                RunCheck(failures, "Handover round trip and compatibility checks", delegate
                {
                    var preset = Sample();
                    preset.Id = "old-id";
                    preset.ModVersions["mod-b"] = "3";
                    preset.ModVersions["mod-c"] = "2";
                    var original = new Handover
                    {
                        SiteName = "Test site", AppVersion = "1", GameBuild = "build-a",
                        OperationalNotes = "Check the yard.", OutstandingIssues = "One repair.",
                        WorkAreas = "Yard", NextShift = "Continue work.",
                        StartedUtc = new DateTime(2020, 1, 1, 8, 0, 0, DateTimeKind.Utc),
                        MadeUtc = new DateTime(2020, 1, 1, 9, 0, 0, DateTimeKind.Utc),
                        Settings = preset
                    };
                    original.FleetLines.Add("Vehicle A");
                    original.ProtectedLines.Add("Vehicle B");
                    original.Statistics["loads"] = 12;
                    string problem;
                    Handover copy = Handovers.Import(Handovers.Export(original), out problem);
                    Assert(copy != null && string.IsNullOrEmpty(problem), "Round trip failed.");
                    Assert(copy.SiteName == original.SiteName && copy.GameBuild == original.GameBuild &&
                        copy.OperationalNotes == original.OperationalNotes && copy.OutstandingIssues == original.OutstandingIssues &&
                        copy.WorkAreas == original.WorkAreas && copy.NextShift == original.NextShift &&
                        copy.StartedUtc == original.StartedUtc && copy.MadeUtc == original.MadeUtc &&
                        copy.FleetLines.SequenceEqual(original.FleetLines) &&
                        copy.ProtectedLines.SequenceEqual(original.ProtectedLines) && copy.Statistics["loads"] == 12 &&
                        copy.Settings.Id != preset.Id && copy.Settings.ModSettings["mod-a"]["speed"] == "1", "Round trip lost data.");
                    var installed = new Dictionary<string, string> { { "mod-a", "1" }, { "mod-b", "2" } };
                    HandoverCheck check = Handovers.Check(copy, installed, "build-b");
                    Assert(check.MissingMods.SequenceEqual(new[] { "mod-c" }), "Missing mod was not found.");
                    Assert(check.DifferentVersions.SequenceEqual(new[] { "mod-b" }), "Different version was not found.");
                    Assert(!check.SameGameBuild && check.Warnings.Count > 0, "Different game build was not flagged.");
                    installed["mod-b"] = "3";
                    installed["mod-c"] = "2";
                    check = Handovers.Check(copy, installed, "build-a");
                    Assert(check.SameGameBuild && check.MissingMods.Count == 0 &&
                        check.DifferentVersions.Count == 0, "Matching setup was flagged.");
                    string summary = Handovers.Summary(copy);
                    Assert(summary.Contains("Test site") && summary.Contains("Continue work.") &&
                        summary.Contains("Vehicle B") && summary.EndsWith(
                        "This file passes on settings and notes. It does not contain the game save or the running world.",
                        StringComparison.Ordinal), "Summary is incomplete.");
                });
            }
            catch (Exception ex)
            {
                failures.Add("Test setup: " + ex.GetType().Name);
            }
            finally
            {
                if (folder != null && Directory.Exists(folder))
                {
                    try { Directory.Delete(folder, true); }
                    catch (Exception ex) { failures.Add("Test cleanup: " + ex.GetType().Name); }
                }
            }
            return failures;
        }

        private static SitePreset Sample()
        {
            var preset = new SitePreset { Name = "Test preset", Notes = "Test notes" };
            preset.ModVersions["mod-a"] = "1";
            preset.ModSettings["mod-a"] = new Dictionary<string, string> { { "speed", "1" } };
            preset.Parts["rules"] = "{\"enabled\":true}";
            return preset;
        }

        private static void AddSensitiveFields(SitePreset preset)
        {
            preset.ModVersions["SecretMod"] = "1";
            preset.ModSettings["mod-a"]["ApiTOKEN"] = "test-only";
            preset.ModSettings["PasswordMod"] = new Dictionary<string, string> { { "speed", "1" } };
            preset.Parts["webhookConfig"] = "{}";
            preset.Parts["rules"] = "{\"keep\":true,\"privateSecret\":\"test-only\",\"nested\":[{\"PASSWORD\":\"test-only\",\"more\":{\"webHookUrl\":\"test-only\",\"keep\":3}}]}";
        }

        private static void AssertClean(string text)
        {
            foreach (string word in new[] { "webhook", "token", "password", "secret", "test-only" })
                Assert(text.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0, "Sensitive test field was exported.");
        }

        private static void RejectPreset(string text)
        {
            string problem;
            Assert(PresetStore.Import(text, out problem) == null &&
                !string.IsNullOrWhiteSpace(problem), "Bad preset was accepted.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void RunCheck(List<string> failures, string name, Action check)
        {
            try { check(); }
            catch (Exception ex) { failures.Add(name + ": " + ex.Message); }
        }
    }
}
