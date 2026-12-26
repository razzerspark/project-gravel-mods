using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public class BackupFile { public string Path, Sha256; public long Size; }
    public class BackupInfo { public string Id, Name, Reason; public DateTime Utc; public bool Manual; public long Size; public List<BackupFile> Files; }
    public class BackupCheck { public bool Good; public List<string> Missing, Changed; }
    public class BackupDifference { public string Path, What; }
    public class BackupResult { public bool Done; public string Problem; public BackupInfo Backup; }

    public class BackupStore
    {
        private static readonly object Gate = new object();
        private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
        private const string OwnerFile = ".projectgravel-backup";
        private const string OwnerTag = "ProjectGravel BackupStore v1 ";
        // Folders that the user or Windows chose. They, and what is above them, may be links: a Steam library, a moved Documents
        // folder or OneDrive often is. Links further down are still refused.
        private static readonly HashSet<string> Chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly string root;
        private readonly int keep;

        private sealed class UnstableFileException : IOException
        {
            public UnstableFileException() : base("A source file could not be read or changed while being copied.") { }
        }

        public BackupStore(string backupFolder, int keepAutomatic)
        {
            if (string.IsNullOrWhiteSpace(backupFolder))
                throw new ArgumentException("Choose a backup folder.");
            if (keepAutomatic < 0)
                throw new ArgumentOutOfRangeException("keepAutomatic");
            root = Full(backupFolder);
            lock (Gate) Chosen.Add(root);
            keep = keepAutomatic;
        }

        public BackupResult Create(string name, string reason, bool manual,
            IDictionary<string, string> sources, DateTime utcNow)
        {
            lock (Gate)
            {
                BackupResult result = CreateCore(name, reason, manual, sources, utcNow);
                if (result.Done) Prune();
                return result;
            }
        }

        public List<BackupInfo> All()
        {
            lock (Gate) { return ListCore(); }
        }

        public BackupCheck Verify(string id)
        {
            lock (Gate)
            {
                try { return Check(Read(id)); }
                catch (Exception) { return BadManifest(); }
            }
        }

        public List<BackupDifference> CompareWithNow(string id, IDictionary<string, string> sources)
        {
            lock (Gate)
            {
                BackupInfo info = Read(id);
                var current = Snapshot(ValidateSources(sources));
                var previous = info.Files.ToDictionary(f => f.Path, Paths);
                var result = new List<BackupDifference>();
                foreach (var pair in current)
                {
                    BackupFile old;
                    if (!previous.TryGetValue(pair.Key, out old))
                        result.Add(Difference(pair.Key, "added"));
                    else if (old.Size != pair.Value.Size ||
                        !SameHash(old.Sha256, pair.Value.Sha256))
                        result.Add(Difference(pair.Key, "changed"));
                }
                foreach (BackupFile old in info.Files)
                    if (!current.ContainsKey(old.Path))
                        result.Add(Difference(old.Path, "removed"));
                return result.OrderBy(d => d.Path, Paths).ToList();
            }
        }

        public BackupResult Restore(string id, IDictionary<string, string> sources,
            IList<string> onlyPaths, DateTime utcNow)
        {
            lock (Gate)
            {
                BackupInfo recovery = null;
                var staged = new List<KeyValuePair<string, string>>();
                try
                {
                    BackupInfo info = Read(id);
                    if (!Check(info).Good)
                        return Fail("The backup is damaged.");
                    var folders = ValidateSources(sources);
                    var selected = new HashSet<string>(Paths);
                    if (onlyPaths != null)
                    {
                        var known = new HashSet<string>(info.Files.Select(f => f.Path), Paths);
                        foreach (string path in onlyPaths)
                        {
                            ValidateRelative(path);
                            if (!known.Contains(path)) return Fail("A selected file is not in the backup.");
                            selected.Add(path);
                        }
                    }
                    var targets = new List<KeyValuePair<BackupFile, string>>();
                    foreach (BackupFile f in info.Files)
                    {
                        if (onlyPaths != null && !selected.Contains(f.Path)) continue;
                        int slash = f.Path.IndexOf('/');
                        string folder;
                        if (!folders.TryGetValue(f.Path.Substring(0, slash), out folder))
                            return Fail("A source folder is not available.");
                        string target = Under(folder, f.Path.Substring(slash + 1));
                        CheckChain(target, false);
                        targets.Add(new KeyValuePair<BackupFile, string>(f, target));
                    }
                    // Do not prune the restore source or recovery copy while restoring.
                    BackupResult before = CreateCore("Before restoring", "Before restoring", false,
                        folders, utcNow);
                    if (!before.Done) return Fail("Could not back up the current files. " + before.Problem);
                    recovery = before.Backup;
                    foreach (var pair in targets)
                    {
                        string target = pair.Value;
                        EnsureDirectory(System.IO.Path.GetDirectoryName(target));
                        CheckChain(target, false);
                        string temp = Temporary(target);
                        try
                        {
                            BackupFile copied = CopyStable(Payload(info.Id, pair.Key.Path), temp, pair.Key.Path);
                            if (copied.Size != pair.Key.Size || !SameHash(copied.Sha256, pair.Key.Sha256))
                                throw new IOException("The backup changed during restore.");
                            staged.Add(new KeyValuePair<string, string>(temp, target));
                        }
                        catch
                        {
                            RemoveTemp(temp);
                            throw;
                        }
                    }
                    foreach (var pair in staged)
                    {
                        CheckChain(pair.Key, false);
                        CheckChain(pair.Value, false);
                        Swap(pair.Key, pair.Value);
                    }
                    Prune();
                    return new BackupResult { Done = true, Backup = recovery };
                }
                catch (Exception)
                {
                    return new BackupResult
                    {
                        Done = false, Backup = recovery,
                        Problem = recovery == null ? "Could not prepare the restore."
                            : "Could not finish restoring. The backup made before restoring was kept."
                    };
                }
                finally
                {
                    foreach (var pair in staged) RemoveTemp(pair.Key);
                }
            }
        }

        public bool Delete(string id)
        {
            lock (Gate)
            {
                try
                {
                    if (!ValidId(id)) return false;
                    return DeleteOwned(Under(root, id), id);
                }
                catch (Exception) { return false; }
            }
        }

        private BackupResult CreateCore(string name, string reason, bool manual,
            IDictionary<string, string> sources, DateTime utcNow)
        {
            string part = null;
            string id = null;
            bool owned = false;
            try
            {
                var folders = ValidateSources(sources);
                EnsureDirectory(root);
                DateTime utc = utcNow.Kind == DateTimeKind.Local ? utcNow.ToUniversalTime()
                    : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
                string prefix = utc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                id = prefix;
                int suffix = 2;
                while (Exists(Under(root, id)) || Exists(Under(root, id + ".part")))
                    id = prefix + "-" + (suffix++).ToString(CultureInfo.InvariantCulture);
                part = Under(root, id + ".part");
                EnsureDirectory(part);
                WriteText(Under(part, OwnerFile), OwnerTag + id);
                owned = true;
                string files = Under(part, "files");
                EnsureDirectory(files);
                var info = new BackupInfo
                {
                    Id = id, Name = name ?? "", Reason = reason ?? "", Utc = utc,
                    Manual = manual, Files = new List<BackupFile>()
                };
                foreach (var source in folders.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    EnsureDirectory(Under(files, source.Key));
                    foreach (string sourceFile in Walk(source.Value))
                    {
                        string relative = source.Key + "/" + Relative(source.Value, sourceFile);
                        ValidateRelative(relative);
                        string destination = Under(files, relative);
                        EnsureDirectory(System.IO.Path.GetDirectoryName(destination));
                        BackupFile copied = CopyStable(sourceFile, destination, relative);
                        info.Files.Add(copied);
                        info.Size = checked(info.Size + copied.Size);
                    }
                }
                info.Files = info.Files.OrderBy(f => f.Path, Paths).ToList();
                ValidateInfo(info, id);
                WriteText(Under(part, "backup.json"), Serializer().Serialize(info));
                if (!CheckAt(info, files).Good)
                    throw new IOException("The copied files could not be checked.");
                CheckChain(part, true);
                Directory.Move(part, Under(root, id));
                owned = false;
                return new BackupResult { Done = true, Backup = info };
            }
            catch (Exception error)
            {
                if (owned)
                {
                    try { DeleteOwned(part, id); }
                    catch (Exception) { }
                }
                return Fail(error is UnstableFileException
                    ? error.Message
                    : "Could not make a complete backup. Check the source files and backup folder.");
            }
        }

        private List<BackupInfo> ListCore()
        {
            var result = new List<BackupInfo>();
            try
            {
                CheckChain(root, true);
                if (!Directory.Exists(root)) return result;
                foreach (string path in Directory.GetDirectories(root))
                {
                    try
                    {
                        string id = System.IO.Path.GetFileName(path);
                        if (ValidId(id)) result.Add(Read(id));
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            return result.OrderByDescending(b => b.Utc)
                .ThenByDescending(b => Sequence(b.Id)).ThenByDescending(b => b.Id, StringComparer.Ordinal)
                .ToList();
        }

        private void Prune()
        {
            try
            {
                foreach (BackupInfo info in ListCore().Where(b => !b.Manual).Skip(keep))
                    Delete(info.Id);
            }
            catch (Exception) { }
        }

        private BackupInfo Read(string id)
        {
            if (!ValidId(id)) throw new IOException("Invalid backup ID.");
            string folder = Under(root, id);
            CheckChain(folder, true);
            string manifest = Under(folder, "backup.json");
            CheckChain(manifest, false);
            BackupInfo info = Serializer().Deserialize<BackupInfo>(File.ReadAllText(manifest));
            ValidateInfo(info, id);
            return info;
        }

        private static void ValidateInfo(BackupInfo info, string id)
        {
            if (info == null || info.Id != id || info.Files == null ||
                info.Name == null || info.Reason == null || info.Size < 0)
                throw new IOException("Invalid backup information.");
            var seen = new HashSet<string>(Paths);
            long size = 0;
            foreach (BackupFile file in info.Files)
            {
                if (file == null || file.Size < 0 || file.Sha256 == null ||
                    !Regex.IsMatch(file.Sha256, @"\A[0-9a-fA-F]{64}\z"))
                    throw new IOException("Invalid backup file.");
                ValidateRelative(file.Path);
                if (!seen.Add(file.Path)) throw new IOException("Duplicate backup path.");
                size = checked(size + file.Size);
            }
            foreach (string path in seen)
            {
                int slash = path.LastIndexOf('/');
                while (slash >= 0)
                {
                    if (seen.Contains(path.Substring(0, slash)))
                        throw new IOException("Conflicting backup paths.");
                    slash = path.LastIndexOf('/', slash - 1);
                }
            }
            if (size != info.Size) throw new IOException("Invalid backup size.");
        }

        private BackupCheck Check(BackupInfo info)
        {
            return CheckAt(info, Under(Under(root, info.Id), "files"));
        }

        private static BackupCheck CheckAt(BackupInfo info, string files)
        {
            var result = new BackupCheck { Missing = new List<string>(), Changed = new List<string>() };
            try
            {
                CheckChain(files, true);
                if (!Directory.Exists(files))
                {
                    result.Missing.AddRange(info.Files.Select(f => f.Path));
                    if (info.Files.Count == 0) result.Missing.Add("files");
                    return result;
                }
            }
            catch (Exception) { result.Changed.Add("files"); return result; }
            foreach (BackupFile f in info.Files)
            {
                try
                {
                    string path = Under(files, f.Path);
                    CheckChain(path, false);
                    if (!Exists(path)) { result.Missing.Add(f.Path); continue; }
                    BackupFile actual = ReadStable(path, f.Path);
                    if (actual.Size != f.Size || !SameHash(actual.Sha256, f.Sha256))
                        result.Changed.Add(f.Path);
                }
                catch (Exception) { result.Changed.Add(f.Path); }
            }
            result.Good = result.Missing.Count == 0 && result.Changed.Count == 0;
            return result;
        }

        private static BackupCheck BadManifest()
        {
            return new BackupCheck
            {
                Good = false, Missing = new List<string>(), Changed = new List<string> { "backup.json" }
            };
        }

        private Dictionary<string, string> ValidateSources(IDictionary<string, string> sources)
        {
            if (sources == null) throw new IOException("No source folders were supplied.");
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var source in sources)
            {
                if (!Label(source.Key) || string.IsNullOrWhiteSpace(source.Value))
                    throw new IOException("Invalid source folder.");
                string folder = Full(source.Value);
                Chosen.Add(folder);
                CheckChain(folder, true);
                if (!Directory.Exists(folder)) throw new IOException("A source folder is missing.");
                if (Overlap(root, folder) || result.Values.Any(other => Overlap(other, folder)))
                    throw new IOException("Source and backup folders must be separate.");
                result.Add(source.Key, folder);
            }
            return result;
        }

        private static Dictionary<string, BackupFile> Snapshot(Dictionary<string, string> folders)
        {
            var result = new Dictionary<string, BackupFile>(Paths);
            foreach (var source in folders)
                foreach (string path in Walk(source.Value))
                {
                    string relative = source.Key + "/" + Relative(source.Value, path);
                    ValidateRelative(relative);
                    result.Add(relative, ReadStable(path, relative));
                }
            return result;
        }

        private static IEnumerable<string> Walk(string folder)
        {
            var pending = new Stack<string>();
            pending.Push(folder);
            while (pending.Count != 0)
            {
                string current = pending.Pop();
                CheckChain(current, true);
                foreach (string path in Directory.GetFileSystemEntries(current).OrderBy(p => p, Paths))
                {
                    FileAttributes attributes = File.GetAttributes(path);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("A linked file or folder cannot be backed up.");
                    if ((attributes & FileAttributes.Directory) != 0) pending.Push(path);
                    else yield return path;
                }
            }
        }

        private static BackupFile CopyStable(string source, string destination, string relative)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                string temp = Temporary(destination);
                try
                {
                    BackupFile file = Capture(source, temp, relative);
                    CheckChain(destination, false);
                    File.Move(temp, destination);
                    return file;
                }
                catch (Exception)
                {
                    RemoveTemp(temp);
                    if (attempt == 2) throw new UnstableFileException();
                }
            }
            throw new UnstableFileException();
        }

        private static BackupFile ReadStable(string path, string relative)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try { return Capture(path, null, relative); }
                catch (Exception)
                {
                    if (attempt == 2) throw new IOException("A file could not be read.");
                }
            }
            throw new IOException("A file could not be read.");
        }

        private static BackupFile Capture(string source, string temp, string relative)
        {
            CheckChain(source, false);
            var before = new FileInfo(source);
            long size = before.Length;
            DateTime modified = before.LastWriteTimeUtc;
            string hash;
            long count = 0;
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var sha = SHA256.Create())
            {
                if (temp == null)
                {
                    hash = Hex(sha.ComputeHash(input));
                    count = input.Position;
                }
                else
                {
                    CheckChain(temp, false);
                    using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        byte[] buffer = new byte[65536];
                        int n;
                        while ((n = input.Read(buffer, 0, buffer.Length)) != 0)
                        {
                            output.Write(buffer, 0, n);
                            sha.TransformBlock(buffer, 0, n, buffer, 0);
                            count += n;
                        }
                        sha.TransformFinalBlock(new byte[0], 0, 0);
                        hash = Hex(sha.Hash);
                        output.Flush(true);
                    }
                }
                before.Refresh();
                if (!before.Exists || before.Length != size ||
                    before.LastWriteTimeUtc != modified || count != size)
                    throw new IOException("A file changed while being read.");
            }
            CheckChain(source, false);
            before.Refresh();
            if (!before.Exists || before.Length != size || before.LastWriteTimeUtc != modified)
                throw new IOException("A file changed while being read.");
            return new BackupFile { Path = relative, Size = size, Sha256 = hash };
        }

        private static string Hex(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        private static bool SameHash(string left, string right)
        {
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }

        private string Payload(string id, string path)
        {
            ValidateRelative(path);
            return Under(Under(Under(root, id), "files"), path);
        }

        private static BackupDifference Difference(string path, string what)
        {
            return new BackupDifference { Path = path, What = what };
        }

        private static BackupResult Fail(string problem)
        {
            return new BackupResult { Done = false, Problem = problem };
        }

        private static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        }

        private static bool Label(string label)
        {
            return label != null && Regex.IsMatch(label, @"\A[a-z0-9_]+\z") && ValidSegment(label);
        }

        private static bool ValidId(string id)
        {
            return id != null && Regex.IsMatch(id, @"\A[0-9]{8}-[0-9]{6}(-([2-9]|[1-9][0-9]+))?\z");
        }

        private static int Sequence(string id)
        {
            int seq;
            return id.Length > 16 && int.TryParse(id.Substring(16), out seq) ? seq : 1;
        }

        private static bool ValidSegment(string segment)
        {
            if (string.IsNullOrEmpty(segment) || segment == "." || segment == ".." ||
                segment.EndsWith(".", StringComparison.Ordinal) || segment.EndsWith(" ", StringComparison.Ordinal))
                return false;
            foreach (char c in segment)
                if (c < 32 || "<>:\"/\\|?*".IndexOf(c) >= 0) return false;
            string stem = segment.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
            return !Regex.IsMatch(stem, @"\A(CON|PRN|AUX|NUL|CLOCK\$|CONIN\$|CONOUT\$|COM[1-9¹²³]|LPT[1-9¹²³])\z");
        }

        private static void ValidateRelative(string path)
        {
            if (string.IsNullOrEmpty(path) || System.IO.Path.IsPathRooted(path))
                throw new IOException("Invalid backup path.");
            string[] parts = path.Split('/');
            if (parts.Length < 2 || !Label(parts[0]) || parts.Any(p => !ValidSegment(p)))
                throw new IOException("Invalid backup path.");
        }

        private static string Full(string path)
        {
            string full = System.IO.Path.GetFullPath(path);
            string drive = System.IO.Path.GetPathRoot(full);
            return full.Length == drive.Length ? full : full.TrimEnd(System.IO.Path.DirectorySeparatorChar,
                System.IO.Path.AltDirectorySeparatorChar);
        }

        private static string Prefix(string path)
        {
            return path.EndsWith(System.IO.Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? path : path + System.IO.Path.DirectorySeparatorChar;
        }

        private static bool Overlap(string a, string b)
        {
            return Paths.Equals(a, b) || a.StartsWith(Prefix(b), StringComparison.OrdinalIgnoreCase)
                || b.StartsWith(Prefix(a), StringComparison.OrdinalIgnoreCase);
        }

        private static string Under(string folder, string relative)
        {
            if (string.IsNullOrEmpty(relative) || relative.Split('/').Any(p => !ValidSegment(p)))
                throw new IOException("Invalid file path.");
            string path = Full(System.IO.Path.Combine(folder, relative.Replace('/', System.IO.Path.DirectorySeparatorChar)));
            if (!path.StartsWith(Prefix(folder), StringComparison.OrdinalIgnoreCase))
                throw new IOException("Invalid file path.");
            return path;
        }

        private static string Relative(string folder, string path)
        {
            if (!path.StartsWith(Prefix(folder), StringComparison.OrdinalIgnoreCase))
                throw new IOException("Invalid source path.");
            return path.Substring(Prefix(folder).Length).Replace(System.IO.Path.DirectorySeparatorChar, '/');
        }

        private static bool TryAttributes(string path, out FileAttributes attributes)
        {
            try { attributes = File.GetAttributes(path); return true; }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            attributes = 0;
            return false;
        }

        private static bool Exists(string path)
        {
            FileAttributes attributes;
            return TryAttributes(path, out attributes);
        }

        // Check all ancestors, including those above a supplied source folder.
        private static void CheckChain(string path, bool directory)
        {
            var chain = new Stack<string>();
            string current = Full(path);
            while (current != null)
            {
                chain.Push(current);
                current = System.IO.Path.GetDirectoryName(current);
            }
            while (chain.Count != 0)
            {
                string piece = chain.Pop();
                FileAttributes attributes;
                if (!TryAttributes(piece, out attributes)) continue;
                bool isDirectory = (attributes & FileAttributes.Directory) != 0;
                bool above = Chosen.Any(c => Paths.Equals(c, piece) || c.StartsWith(Prefix(piece), StringComparison.OrdinalIgnoreCase));
                if (((attributes & FileAttributes.ReparsePoint) != 0 && !above) ||
                    isDirectory != (chain.Count != 0 || directory))
                    throw new IOException("A linked or conflicting path was found.");
            }
        }

        private static void EnsureDirectory(string path)
        {
            CheckChain(path, true);
            Directory.CreateDirectory(path);
            CheckChain(path, true);
        }

        private static string Temporary(string path)
        {
            return Under(System.IO.Path.GetDirectoryName(path), ".pg-" + Guid.NewGuid().ToString("N") + ".tmp");
        }

        private static void WriteText(string path, string value)
        {
            string temp = Temporary(path);
            try
            {
                CheckChain(temp, false);
                byte[] bytes = Encoding.UTF8.GetBytes(value);
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    output.Write(bytes, 0, bytes.Length);
                    output.Flush(true);
                }
                Swap(temp, path);
            }
            finally { RemoveTemp(temp); }
        }

        private static void Swap(string temp, string target)
        {
            CheckChain(temp, false);
            CheckChain(target, false);
            if (Exists(target)) File.Replace(temp, target, null);
            else File.Move(temp, target);
        }

        private static void RemoveTemp(string path)
        {
            try { CheckChain(path, false); if (Exists(path)) File.Delete(path); }
            catch (Exception) { }
        }

        private bool DeleteOwned(string folder, string id)
        {
            if (!Paths.Equals(System.IO.Path.GetDirectoryName(folder), root)) return false;
            string leaf = System.IO.Path.GetFileName(folder);
            if (leaf != id && leaf != id + ".part") return false;
            CheckChain(folder, true);
            if (!Directory.Exists(folder)) return false;
            string marker = Under(folder, OwnerFile);
            CheckChain(marker, false);
            if (!File.Exists(marker) || File.ReadAllText(marker) != OwnerTag + id) return false;
            // Refuse the entire deletion if any descendant is a reparse point.
            foreach (string ignored in Walk(folder)) { }
            Directory.Delete(folder, true);
            return true;
        }
    }
}
