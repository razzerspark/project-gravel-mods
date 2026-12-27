using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public static class BackupsTests
    {
        public static List<string> Run(string tempFolder)
        {
            var failures = new List<string>();
            string work = null;
            try
            {
                Directory.CreateDirectory(tempFolder);
                work = Path.Combine(tempFolder, "backup-tests-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(work);
                RunCase(failures, "Backup, verification and comparison", delegate
                {
                    string folder = NewFolder(work, "verify");
                    var sources = MakeSources(folder);
                    string backupFolder = Path.Combine(folder, "backups");
                    var store = new BackupStore(backupFolder, 10);
                    BackupResult created = store.Create("Two sources", "Test", true, sources, Time(0));
                    Expect(failures, created.Done && created.Backup != null, "Creating a backup of two sources failed.");
                    if (!created.Done || created.Backup == null) return;
                    string id = created.Backup.Id;
                    Expect(failures, id == "20261226-212800", "Backup ID has the wrong format.");
                    Expect(failures, created.Backup.Files.Count == 3 && created.Backup.Size == 9,
                        "The backup manifest has the wrong file count or size.");
                    Expect(failures, store.All().Count == 1 &&
                        store.All()[0].Files.Any(f => f.Path == "settings/nested/config.txt") &&
                        store.All()[0].Files.Any(f => f.Path == "saves/save.dat"),
                        "Both source labels were not backed up.");
                    Expect(failures, store.Verify(id).Good, "A fresh backup did not verify.");

                    string payload = Path.Combine(backupFolder, id, "files");
                    string backedSave = Path.Combine(payload, "saves", "save.dat");
                    File.WriteAllText(backedSave, "xbc");
                    BackupCheck check = store.Verify(id);
                    Expect(failures, !check.Good && check.Changed.Contains("saves/save.dat"),
                        "Verification missed a changed byte.");
                    File.WriteAllText(backedSave, "abc");
                    string backedConfig = Path.Combine(payload, "settings", "nested", "config.txt");
                    File.Delete(backedConfig);
                    check = store.Verify(id);
                    Expect(failures, !check.Good && check.Missing.Contains("settings/nested/config.txt"),
                        "Verification missed a missing file.");
                    File.WriteAllText(backedConfig, "def");
                    Expect(failures, store.Verify(id).Good, "Repaired backup did not verify.");

                    File.WriteAllText(Path.Combine(sources["saves"], "save.dat"), "xyz");
                    File.Delete(Path.Combine(sources["saves"], "extra.dat"));
                    File.WriteAllText(Path.Combine(sources["settings"], "new.txt"), "new");
                    List<BackupDifference> diff = store.CompareWithNow(id, sources);
                    Expect(failures, diff.Count == 3 &&
                        Has(diff, "saves/save.dat", "changed") &&
                        Has(diff, "saves/extra.dat", "removed") &&
                        Has(diff, "settings/new.txt", "added"),
                        "Comparison did not report added, removed and changed files.");
                });

                RunCase(failures, "Full and selective restore", delegate
                {
                    string folder = NewFolder(work, "restore");
                    var sources = MakeSources(folder);
                    string backupFolder = Path.Combine(folder, "backups");
                    var store = new BackupStore(backupFolder, 10);
                    BackupResult original = store.Create("Original", "Test", true, sources, Time(0));
                    if (!original.Done || original.Backup == null)
                    {
                        failures.Add("Could not create the restore test backup.");
                        return;
                    }
                    string id = original.Backup.Id;
                    string save = Path.Combine(sources["saves"], "save.dat");
                    string extra = Path.Combine(sources["saves"], "extra.dat");
                    string config = Path.Combine(sources["settings"], "nested", "config.txt");
                    string newFile = Path.Combine(sources["saves"], "new.dat");
                    File.WriteAllText(save, "new");
                    File.Delete(extra);
                    File.WriteAllText(config, "123");
                    File.WriteAllText(newFile, "keep");
                    BackupResult restored = store.Restore(id, sources, null, Time(1));
                    Expect(failures, restored.Done && Contents(save, "abc") &&
                        Contents(extra, "ghi") && Contents(config, "def"),
                        "Full restore did not restore every original file.");
                    Expect(failures, Contents(newFile, "keep"), "Restore removed a newer file.");
                    BackupInfo before = store.All().FirstOrDefault(b => b.Reason == "Before restoring");
                    Expect(failures, before != null && !before.Manual && store.Verify(before.Id).Good,
                        "Restore did not create a valid automatic recovery backup.");
                    if (before != null)
                    {
                        string payload = Path.Combine(backupFolder, before.Id, "files");
                        Expect(failures, Contents(Path.Combine(payload, "saves", "save.dat"), "new") &&
                            Contents(Path.Combine(payload, "settings", "nested", "config.txt"), "123") &&
                            Contents(Path.Combine(payload, "saves", "new.dat"), "keep") &&
                            !File.Exists(Path.Combine(payload, "saves", "extra.dat")),
                            "The recovery backup did not capture the pre-restore files.");
                    }

                    File.WriteAllText(save, "one");
                    File.WriteAllText(config, "two");
                    BackupResult selective = store.Restore(id, sources,
                        new List<string> { "saves/save.dat" }, Time(2));
                    Expect(failures, selective.Done && Contents(save, "abc") &&
                        Contents(config, "two") && Contents(newFile, "keep"),
                        "Selective restore changed an unselected file or missed the selected file.");
                    int count = store.All().Count;
                    BackupResult unknown = store.Restore(id, sources,
                        new List<string> { "saves/unknown.dat" }, Time(3));
                    Expect(failures, !unknown.Done && store.All().Count == count &&
                        Contents(config, "two"), "An unknown selected file was not refused.");
                });

                RunCase(failures, "Damaged and unsafe backups", delegate
                {
                    string folder = NewFolder(work, "damage");
                    var sources = MakeSources(folder);
                    string backupFolder = Path.Combine(folder, "backups");
                    var store = new BackupStore(backupFolder, 10);
                    BackupResult good = store.Create("Good", "Test", true, sources, Time(0));
                    BackupResult broken = store.Create("Broken", "Test", true, sources, Time(1));
                    BackupResult unsafeBackup = store.Create("Unsafe", "Test", true, sources, Time(2));
                    if (!good.Done || !broken.Done || !unsafeBackup.Done)
                    {
                        failures.Add("Could not prepare damaged backup tests.");
                        return;
                    }
                    string brokenPath = Path.Combine(backupFolder, broken.Backup.Id, "backup.json");
                    File.WriteAllText(brokenPath, "{not valid JSON");
                    string unsafePath = Path.Combine(backupFolder, unsafeBackup.Backup.Id, "backup.json");
                    var serializer = new JavaScriptSerializer();
                    BackupInfo forged = serializer.Deserialize<BackupInfo>(File.ReadAllText(unsafePath));
                    forged.Files[0].Path = "saves/../outside.txt";
                    File.WriteAllText(unsafePath, serializer.Serialize(forged));
                    string outside = Path.Combine(folder, "outside.txt");
                    File.WriteAllText(outside, "unchanged");
                    string part = Path.Combine(backupFolder, "20261226-212899.part");
                    Directory.CreateDirectory(part);
                    File.WriteAllText(Path.Combine(part, "backup.json"), serializer.Serialize(good.Backup));
                    Expect(failures, store.All().Count == 1 && store.All()[0].Id == good.Backup.Id,
                        "A damaged, unsafe or unfinished backup affected the backup list.");
                    Expect(failures, !store.Verify(broken.Backup.Id).Good, "Invalid JSON was not refused.");
                    Expect(failures, !store.Verify(unsafeBackup.Backup.Id).Good, "A parent traversal path was not refused.");
                    BackupResult restore = store.Restore(unsafeBackup.Backup.Id, sources, null, Time(3));
                    Expect(failures, !restore.Done && Contents(outside, "unchanged") &&
                        store.All().Count == 1, "An unsafe restore changed files or created a recovery backup.");
                    Expect(failures, !store.Delete("../saves") && Directory.Exists(sources["saves"]),
                        "Delete accepted an unsafe backup ID.");

                    string foreign = Path.Combine(backupFolder, "20261226-212810");
                    Directory.CreateDirectory(foreign);
                    File.WriteAllText(Path.Combine(foreign, "foreign.txt"), "keep");
                    Expect(failures, !store.Delete("20261226-212810") &&
                        Contents(Path.Combine(foreign, "foreign.txt"), "keep"),
                        "Delete removed a folder not made by the backup store.");
                    Expect(failures, store.Delete(broken.Backup.Id) && !Directory.Exists(
                        Path.Combine(backupFolder, broken.Backup.Id)),
                        "Explicit deletion of an owned damaged backup failed.");
                });

                RunCase(failures, "Automatic retention and ID collisions", delegate
                {
                    string folder = NewFolder(work, "retention");
                    var sources = MakeSources(folder);
                    var store = new BackupStore(Path.Combine(folder, "backups"), 2);
                    BackupResult manual = store.Create("Manual", "Test", true, sources, Time(0));
                    BackupResult oldest = store.Create("Automatic 1", "Test", false, sources, Time(0));
                    BackupResult middle = store.Create("Automatic 2", "Test", false, sources, Time(0));
                    BackupResult newest = store.Create("Automatic 3", "Test", false, sources, Time(0));
                    if (!manual.Done || !oldest.Done || !middle.Done || !newest.Done)
                    {
                        failures.Add("Could not prepare retention tests.");
                        return;
                    }
                    Expect(failures, oldest.Backup.Id == manual.Backup.Id + "-2" &&
                        middle.Backup.Id == manual.Backup.Id + "-3" &&
                        newest.Backup.Id == manual.Backup.Id + "-4", "IDs collided within the same second.");
                    var all = store.All();
                    Expect(failures, all.Count == 3 && all.Any(b => b.Id == manual.Backup.Id) &&
                        !all.Any(b => b.Id == oldest.Backup.Id) &&
                        all.Any(b => b.Id == middle.Backup.Id) &&
                        all.Any(b => b.Id == newest.Backup.Id),
                        "Automatic retention removed the wrong backup.");
                    Expect(failures, store.Verify(manual.Backup.Id).Good, "Retention damaged a manual backup.");
                });

                RunCase(failures, "Failed recovery stops restore", delegate
                {
                    string folder = NewFolder(work, "recovery");
                    var sources = MakeSources(folder);
                    var store = new BackupStore(Path.Combine(folder, "backups"), 1);
                    BackupResult original = store.Create("Original", "Test", true, sources, Time(0));
                    if (!original.Done)
                    {
                        failures.Add("Could not prepare the failed recovery test.");
                        return;
                    }
                    string save = Path.Combine(sources["saves"], "save.dat");
                    File.WriteAllText(save, "new");
                    string locked = Path.Combine(sources["settings"], "locked.dat");
                    using (var handle = new FileStream(locked, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                    {
                        handle.WriteByte(1);
                        handle.Flush();
                        BackupResult restored = store.Restore(original.Backup.Id, sources, null, Time(1));
                        Expect(failures, !restored.Done && Contents(save, "new") &&
                            store.All().Count == 1, "Restore changed files after the recovery backup failed.");
                    }
                });

                RunCase(failures, "Restore of an automatic backup during retention", delegate
                {
                    string folder = NewFolder(work, "prune-restore");
                    var sources = MakeSources(folder);
                    var store = new BackupStore(Path.Combine(folder, "backups"), 1);
                    BackupResult original = store.Create("Original", "Test", false, sources, Time(0));
                    if (!original.Done)
                    {
                        failures.Add("Could not prepare automatic restore test.");
                        return;
                    }
                    string save = Path.Combine(sources["saves"], "save.dat");
                    File.WriteAllText(save, "new");
                    BackupResult restored = store.Restore(original.Backup.Id, sources, null, Time(1));
                    Expect(failures, restored.Done && Contents(save, "abc") &&
                        store.All().Count == 1 && store.All()[0].Reason == "Before restoring",
                        "Retention removed the restore source before restoring finished.");
                });
            }
            catch (Exception)
            {
                failures.Add("Could not prepare the backup tests.");
            }
            finally
            {
                try
                {
                    if (work != null && Directory.Exists(work)) Directory.Delete(work, true);
                }
                catch (Exception) { failures.Add("Could not clean up the backup test folder."); }
            }
            return failures;
        }

        private static void RunCase(List<string> failures, string name, Action test)
        {
            try { test(); }
            catch (Exception) { failures.Add(name + " could not finish."); }
        }

        private static void Expect(List<string> failures, bool condition, string message)
        {
            if (!condition) failures.Add(message);
        }

        private static bool Has(List<BackupDifference> list, string path, string what)
        {
            return list.Any(d => d.Path == path && d.What == what);
        }

        private static bool Contents(string file, string expected)
        {
            return File.Exists(file) && File.ReadAllText(file) == expected;
        }

        private static DateTime Time(int seconds)
        {
            return new DateTime(2026, 12, 26, 21, 28, 0, DateTimeKind.Utc).AddSeconds(seconds);
        }

        private static string NewFolder(string parent, string name)
        {
            string path = Path.Combine(parent, name);
            Directory.CreateDirectory(path);
            return path;
        }

        private static Dictionary<string, string> MakeSources(string folder)
        {
            string saves = NewFolder(folder, "saves");
            string settings = NewFolder(folder, "settings");
            string nested = NewFolder(settings, "nested");
            File.WriteAllText(Path.Combine(saves, "save.dat"), "abc");
            File.WriteAllText(Path.Combine(saves, "extra.dat"), "ghi");
            File.WriteAllText(Path.Combine(nested, "config.txt"), "def");
            return new Dictionary<string, string> { { "saves", saves }, { "settings", settings } };
        }
    }
}
