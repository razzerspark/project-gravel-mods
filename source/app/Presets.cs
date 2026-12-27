using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public class SitePreset
    {
        public string Id, Name, Notes;
        public DateTime ChangedUtc;
        public Dictionary<string, string> ModVersions = new Dictionary<string, string>();
        public Dictionary<string, Dictionary<string, string>> ModSettings =
            new Dictionary<string, Dictionary<string, string>>();
        public Dictionary<string, string> Parts = new Dictionary<string, string>();
    }

    public class Difference { public string Where, Before, After; }

    public class PresetStore
    {
        private readonly string folder;
        private readonly object gate = new object();

        public PresetStore(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentException("Choose a preset folder.");
            this.folder = Path.GetFullPath(folder);
            Directory.CreateDirectory(this.folder);
        }

        public List<SitePreset> All()
        {
            lock (gate)
            {
                var result = new List<SitePreset>();
                foreach (string path in Directory.GetFiles(folder, "*.json"))
                {
                    string id = Path.GetFileNameWithoutExtension(path);
                    SitePreset preset = Get(id);
                    if (preset != null) result.Add(preset);
                }
                return result.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(p => p.Id, StringComparer.Ordinal).ToList();
            }
        }

        public SitePreset Get(string id)
        {
            if (!PresetJson.ValidId(id)) return null;
            lock (gate)
            {
                try
                {
                    string path = Path.Combine(folder, id + ".json");
                    if (!File.Exists(path)) return null;
                    SitePreset preset = PresetJson.ReadPreset(PresetJson.Parse(PresetJson.ReadFile(path)));
                    return string.Equals(preset.Id, id, StringComparison.Ordinal) ? preset : null;
                }
                catch (IOException) { return null; }
                catch (UnauthorizedAccessException) { return null; }
                catch (ArgumentException) { return null; }
                catch (InvalidOperationException) { return null; }
                catch (FormatException) { return null; }
                catch (OverflowException) { return null; }
            }
        }

        public void Save(SitePreset preset)
        {
            if (preset == null) throw new ArgumentNullException("preset");
            lock (gate)
            {
                string id = string.IsNullOrEmpty(preset.Id) ? PresetJson.NewId() : preset.Id;
                if (!PresetJson.ValidId(id)) throw new ArgumentException("Invalid preset id.");
                Guid parsed;
                if (!File.Exists(Path.Combine(folder, id + ".json")) &&
                    !Guid.TryParseExact(id, "D", out parsed))
                    id = PresetJson.NewId();
                // Validate a copy before changing the caller or the file.
                var copy = PresetJson.ReadPreset(PresetJson.Parse(PresetJson.Serialize(preset)));
                copy.Id = id;
                copy.ChangedUtc = DateTime.UtcNow;
                string json = PresetJson.Serialize(copy);
                PresetJson.EnforceSize(json);
                PresetJson.WriteFile(Path.Combine(folder, id + ".json"), json);
                preset.Id = id;
                preset.ChangedUtc = copy.ChangedUtc;
            }
        }

        public SitePreset Duplicate(string id, string newName)
        {
            lock (gate)
            {
                SitePreset preset = Get(id);
                if (preset == null) return null;
                preset.Id = PresetJson.NewId();
                preset.Name = newName;
                Save(preset);
                return preset;
            }
        }

        public bool Delete(string id)
        {
            if (!PresetJson.ValidId(id)) return false;
            lock (gate)
            {
                string path = Path.Combine(folder, id + ".json");
                if (!File.Exists(path)) return false;
                File.Delete(path);
                return true;
            }
        }

        public static List<Difference> Compare(SitePreset before, SitePreset after)
        {
            var result = new List<Difference>();
            CompareMap(result, "Mod version: ", before == null ? null : before.ModVersions,
                after == null ? null : after.ModVersions);
            var a = before == null ? null : before.ModSettings;
            var b = after == null ? null : after.ModSettings;
            foreach (string mod in Keys(a, b))
            {
                Dictionary<string, string> oldSettings = null, newSettings = null;
                if (a != null) a.TryGetValue(mod, out oldSettings);
                if (b != null) b.TryGetValue(mod, out newSettings);
                CompareMap(result, "Setting: " + mod + " / ", oldSettings, newSettings);
            }
            CompareMap(result, "Part: ", before == null ? null : before.Parts,
                after == null ? null : after.Parts);
            return result;
        }

        private static IEnumerable<string> Keys<T>(Dictionary<string, T> a, Dictionary<string, T> b)
        {
            var keys = new SortedSet<string>(StringComparer.Ordinal);
            if (a != null) keys.UnionWith(a.Keys);
            if (b != null) keys.UnionWith(b.Keys);
            return keys;
        }

        private static void CompareMap(List<Difference> result, string prefix,
            Dictionary<string, string> a, Dictionary<string, string> b)
        {
            foreach (string key in Keys(a, b))
            {
                string oldValue = null, newValue = null;
                bool had = a != null && a.TryGetValue(key, out oldValue);
                bool has = b != null && b.TryGetValue(key, out newValue);
                if (had != has || !string.Equals(oldValue, newValue, StringComparison.Ordinal))
                    result.Add(new Difference { Where = prefix + key,
                        Before = oldValue ?? "", After = newValue ?? "" });
            }
        }

        public static string Export(SitePreset preset)
        {
            if (preset == null) throw new ArgumentNullException("preset");
            var copy = PresetJson.ReadPreset(PresetJson.Parse(PresetJson.Serialize(preset)));
            PresetJson.CleanParts(copy);
            return PresetJson.ExportClean(copy);
        }

        public static SitePreset Import(string text, out string problem)
        {
            try
            {
                SitePreset preset = PresetJson.ReadPreset(PresetJson.Parse(text));
                preset.Id = PresetJson.NewId();
                problem = "";
                return preset;
            }
            catch (Exception ex)
            {
                if (!PresetJson.IsInputError(ex)) throw;
                problem = PresetJson.Problem(ex);
                return null;
            }
        }
    }

    public class Handover
    {
        public string SiteName, HostName, AppVersion, GameBuild, OperationalNotes, OutstandingIssues, WorkAreas, NextShift;
        public DateTime StartedUtc, MadeUtc;
        public List<string> FleetLines = new List<string>();
        public List<string> ProtectedLines = new List<string>();
        public Dictionary<string, int> Statistics = new Dictionary<string, int>();
        public SitePreset Settings;
    }

    public class HandoverCheck
    {
        public List<string> MissingMods = new List<string>();
        public List<string> DifferentVersions = new List<string>();
        public List<string> Warnings = new List<string>();
        public bool SameGameBuild;
    }

    public static class Handovers
    {
        public static string Export(Handover handover)
        {
            if (handover == null) throw new ArgumentNullException("handover");
            Handover copy = PresetJson.ReadHandover(PresetJson.Parse(PresetJson.Serialize(handover)));
            if (copy.Settings != null) PresetJson.CleanParts(copy.Settings);
            return PresetJson.ExportClean(copy);
        }

        public static Handover Import(string text, out string problem)
        {
            try
            {
                Handover handover = PresetJson.ReadHandover(PresetJson.Parse(text));
                if (handover.Settings != null) handover.Settings.Id = PresetJson.NewId();
                problem = "";
                return handover;
            }
            catch (Exception ex)
            {
                if (!PresetJson.IsInputError(ex)) throw;
                problem = PresetJson.Problem(ex);
                return null;
            }
        }

        public static HandoverCheck Check(Handover handover, IDictionary<string, string> installedMods, string gameBuild)
        {
            var result = new HandoverCheck();
            if (handover == null)
            {
                result.Warnings.Add("No handover was supplied.");
                return result;
            }
            result.SameGameBuild = !string.IsNullOrWhiteSpace(handover.GameBuild) &&
                !string.IsNullOrWhiteSpace(gameBuild) &&
                string.Equals(handover.GameBuild, gameBuild, StringComparison.Ordinal);
            if (!result.SameGameBuild)
                result.Warnings.Add("The game build is different or unknown.");

            if (handover.Settings == null)
            {
                result.Warnings.Add("No preset was supplied.");
                return result;
            }

            var expected = handover.Settings.ModVersions;
            var mods = new SortedSet<string>(StringComparer.Ordinal);
            if (expected != null) mods.UnionWith(expected.Keys);
            if (handover.Settings.ModSettings != null) mods.UnionWith(handover.Settings.ModSettings.Keys);
            if (installedMods == null) result.Warnings.Add("Installed mods are unknown.");
            foreach (string mod in mods)
            {
                string installed, version;
                if (installedMods == null || !installedMods.TryGetValue(mod, out installed))
                    result.MissingMods.Add(mod);
                else if (expected != null && expected.TryGetValue(mod, out version) &&
                    !string.Equals(version, installed, StringComparison.Ordinal))
                    result.DifferentVersions.Add(mod);
            }
            return result;
        }

        public static string Summary(Handover handover)
        {
            var text = new StringBuilder();
            text.AppendLine("Shift handover");
            if (handover != null)
            {
                Line(text, "Site", handover.SiteName);
                Line(text, "Host", handover.HostName);
                Line(text, "App version", handover.AppVersion);
                Line(text, "Game build", handover.GameBuild);
                Line(text, "Started (UTC)", ShowDate(handover.StartedUtc));
                Line(text, "Made (UTC)", ShowDate(handover.MadeUtc));
                Section(text, "Operational notes", handover.OperationalNotes);
                Section(text, "Outstanding issues", handover.OutstandingIssues);
                Section(text, "Work areas", handover.WorkAreas);
                Section(text, "Next shift", handover.NextShift);
                Section(text, "Fleet", JoinLines(handover.FleetLines));
                Section(text, "Protected vehicles", JoinLines(handover.ProtectedLines));
                if (handover.Statistics != null && handover.Statistics.Count > 0)
                    Section(text, "Statistics", string.Join(Environment.NewLine,
                        handover.Statistics.OrderBy(p => p.Key, StringComparer.Ordinal)
                        .Where(p => !PresetJson.SecretKey(p.Key))
                        .Select(p => p.Key + ": " + p.Value.ToString(CultureInfo.InvariantCulture))));
                if (handover.Settings != null) Section(text, "Preset", handover.Settings.Name);
            }
            text.AppendLine();
            text.Append("This file passes on settings and notes. It does not contain the game save or the running world.");
            return text.ToString();
        }

        private static string ShowDate(DateTime date)
        {
            return date == default(DateTime) ? "" :
                PresetJson.Utc(date).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static string JoinLines(List<string> lines)
        {
            return lines == null ? "" : string.Join(Environment.NewLine, lines);
        }

        private static void Line(StringBuilder text, string label, string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) text.AppendLine(label + ": " + value);
        }

        private static void Section(StringBuilder text, string label, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            text.AppendLine().AppendLine(label).AppendLine(value);
        }
    }

    internal static class PresetJson
    {
        private const int Limit = 2 * 1024 * 1024;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly Regex IdPattern = new Regex(@"\A[a-z0-9-]{1,100}\z", RegexOptions.CultureInvariant);
        private static readonly Regex KeyPattern = new Regex(@"\A[A-Za-z0-9_ .-]{1,60}\z", RegexOptions.CultureInvariant);

        internal static bool ValidId(string id)
        {
            // Windows reserves these base names even with a .json extension.
            return id != null && IdPattern.IsMatch(id) &&
                !Regex.IsMatch(id, @"\A(?:con|prn|aux|nul|com[1-9]|lpt[1-9])\z", RegexOptions.CultureInvariant);
        }

        internal static string NewId() { return Guid.NewGuid().ToString("D"); }

        internal static void EnforceSize(string text)
        {
            if (text == null) throw new FormatException("No JSON text was supplied.");
            if (text.Length > Limit || Utf8.GetByteCount(text) > Limit)
                throw new FormatException("The JSON is larger than 2 MB.");
        }

        private static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = Limit, RecursionLimit = 100 };
        }

        internal static string Serialize(object value)
        {
            return Serializer().Serialize(value);
        }

        internal static object Parse(string text)
        {
            EnforceSize(text);
            return new JsonSyntax(text).Read();
        }

        internal static bool IsInputError(Exception ex)
        {
            return ex is FormatException || ex is ArgumentException ||
                ex is InvalidOperationException || ex is OverflowException;
        }

        internal static string Problem(Exception ex)
        {
            // Only our own validation messages are displayed, not raw input.
            return ex is FormatException ? ex.Message : "The JSON is invalid or has unsupported values.";
        }

        private static IDictionary<string, object> ObjectMap(object value, string description)
        {
            var map = value as IDictionary<string, object>;
            if (map == null) throw new FormatException(description + " must be a JSON object.");
            return map;
        }

        private static object Field(IDictionary<string, object> map, string name)
        {
            object value;
            return map.TryGetValue(name, out value) ? value : null;
        }

        private static string StringField(IDictionary<string, object> map, string name)
        {
            object value = Field(map, name);
            if (value == null) return null;
            var text = value as string;
            if (text == null) throw new FormatException(name + " must be text.");
            return text;
        }

        internal static DateTime Utc(DateTime value)
        {
            if (value.Kind == DateTimeKind.Unspecified) return DateTime.SpecifyKind(value, DateTimeKind.Utc);
            return value.ToUniversalTime();
        }

        private static DateTime DateField(IDictionary<string, object> map, string name)
        {
            object value = Field(map, name);
            if (value == null) return default(DateTime);
            if (value is DateTime) return Utc((DateTime)value);
            string dateText = value as string;
            if (dateText != null)
            {
                Match match = Regex.Match(dateText, @"\A/Date\((-?[0-9]+)\)/\z", RegexOptions.CultureInvariant);
                long milliseconds;
                if (match.Success && long.TryParse(match.Groups[1].Value, NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out milliseconds))
                {
                    try { return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(milliseconds); }
                    catch (ArgumentOutOfRangeException) { throw new FormatException(name + " must be a valid date."); }
                }
            }
            DateTime date;
            if (value is string && DateTime.TryParse((string)value, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out date))
                return date;
            throw new FormatException(name + " must be a valid date.");
        }

        private static void CheckKey(string key)
        {
            if (key == null || !KeyPattern.IsMatch(key))
                throw new FormatException("Invalid mod id or setting name.");
        }

        private static void CheckValue(string value)
        {
            if (value == null || value.Length > 500 || value.IndexOfAny(
                new[] { '\r', '\n', '\u0085', '\u2028', '\u2029' }) >= 0)
                throw new FormatException("Setting values must be text of up to 500 characters with no line breaks.");
        }

        private static Dictionary<string, string> TextMap(object value, bool validateKeys, bool settings, bool parts)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            if (value == null) return result;
            foreach (var pair in ObjectMap(value, "Settings"))
            {
                if (validateKeys) CheckKey(pair.Key);
                var text = pair.Value as string;
                if (text == null) throw new FormatException("Dictionary values must be text.");
                if (settings) CheckValue(text);
                if (parts) Parse(text);
                result.Add(pair.Key, text);
            }
            return result;
        }

        internal static SitePreset ReadPreset(object value)
        {
            var map = ObjectMap(value, "Preset");
            if (!map.ContainsKey("ModSettings") && !map.ContainsKey("ModVersions") && !map.ContainsKey("Parts"))
                throw new FormatException("This is not a preset.");
            var result = new SitePreset
            {
                Id = StringField(map, "Id"), Name = StringField(map, "Name"),
                Notes = StringField(map, "Notes"), ChangedUtc = DateField(map, "ChangedUtc"),
                ModVersions = TextMap(Field(map, "ModVersions"), true, false, false),
                Parts = TextMap(Field(map, "Parts"), false, false, true)
            };
            if (!string.IsNullOrEmpty(result.Id) && !ValidId(result.Id))
                throw new FormatException("Invalid preset id.");
            object raw = Field(map, "ModSettings");
            if (raw != null)
            {
                foreach (var mod in ObjectMap(raw, "Mod settings"))
                {
                    CheckKey(mod.Key);
                    result.ModSettings.Add(mod.Key, TextMap(mod.Value, true, true, false));
                }
            }
            return result;
        }

        private static List<string> Lines(object value)
        {
            var result = new List<string>();
            if (value == null) return result;
            var array = value as IList;
            if (array == null) throw new FormatException("Lines must be a list of text.");
            foreach (object item in array)
            {
                var line = item as string;
                if (line == null) throw new FormatException("Lines must be a list of text.");
                result.Add(line);
            }
            return result;
        }

        internal static Handover ReadHandover(object value)
        {
            var map = ObjectMap(value, "Handover");
            if (!map.ContainsKey("Settings") && !map.ContainsKey("GameBuild") && !map.ContainsKey("SiteName"))
                throw new FormatException("This is not a handover.");
            var result = new Handover
            {
                SiteName = StringField(map, "SiteName"), HostName = StringField(map, "HostName"),
                AppVersion = StringField(map, "AppVersion"), GameBuild = StringField(map, "GameBuild"),
                OperationalNotes = StringField(map, "OperationalNotes"),
                OutstandingIssues = StringField(map, "OutstandingIssues"),
                WorkAreas = StringField(map, "WorkAreas"), NextShift = StringField(map, "NextShift"),
                StartedUtc = DateField(map, "StartedUtc"), MadeUtc = DateField(map, "MadeUtc"),
                FleetLines = Lines(Field(map, "FleetLines")), ProtectedLines = Lines(Field(map, "ProtectedLines"))
            };
            object stats = Field(map, "Statistics");
            if (stats != null)
                foreach (var pair in ObjectMap(stats, "Statistics"))
                {
                    var number = pair.Value as JsonNumber;
                    int count;
                    if (number == null || !int.TryParse(number.Text, NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture, out count))
                        throw new FormatException("Statistics must be whole numbers.");
                    result.Statistics.Add(pair.Key, count);
                }
            object preset = Field(map, "Settings");
            if (preset != null) result.Settings = ReadPreset(preset);
            return result;
        }

        internal static bool SecretKey(string key)
        {
            return new[] { "webhook", "token", "password", "secret" }.Any(
                word => key.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static object Clean(object value)
        {
            var map = value as IDictionary<string, object>;
            if (map != null)
            {
                var cleaned = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var pair in map)
                    if (!SecretKey(pair.Key)) cleaned.Add(pair.Key, Clean(pair.Value));
                return cleaned;
            }
            var list = value as IList;
            if (list != null)
            {
                var cleaned = new List<object>();
                foreach (object item in list) cleaned.Add(Clean(item));
                return cleaned;
            }
            return value;
        }

        internal static void CleanParts(SitePreset preset)
        {
            foreach (string key in preset.Parts.Keys.ToList())
            {
                if (SecretKey(key)) preset.Parts.Remove(key);
                else preset.Parts[key] = WriteTree(Clean(Parse(preset.Parts[key])));
            }
        }

        internal static string ExportClean(object value)
        {
            string json = WriteTree(Clean(Parse(Serialize(value))));
            EnforceSize(json);
            return json;
        }

        private sealed class JsonNumber
        {
            internal readonly string Text;
            internal JsonNumber(string text) { Text = text; }
        }

        private static string WriteTree(object value)
        {
            var text = new StringBuilder();
            WriteTree(text, value, Serializer());
            return text.ToString();
        }

        private static void WriteTree(StringBuilder text, object value, JavaScriptSerializer serializer)
        {
            var number = value as JsonNumber;
            var map = value as IDictionary<string, object>;
            var list = value as IList;
            if (number != null) text.Append(number.Text);
            else if (map != null)
            {
                text.Append('{');
                bool first = true;
                foreach (var pair in map)
                {
                    if (!first) text.Append(',');
                    first = false;
                    text.Append(serializer.Serialize(pair.Key)).Append(':');
                    WriteTree(text, pair.Value, serializer);
                }
                text.Append('}');
            }
            else if (list != null)
            {
                text.Append('[');
                bool first = true;
                foreach (object item in list)
                {
                    if (!first) text.Append(',');
                    first = false;
                    WriteTree(text, item, serializer);
                }
                text.Append(']');
            }
            else text.Append(serializer.Serialize(value));
        }

        internal static string ReadFile(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (file.Length > Limit) throw new FormatException("The JSON is larger than 2 MB.");
                byte[] bytes = new byte[(int)file.Length];
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int n = file.Read(bytes, offset, bytes.Length - offset);
                    if (n == 0) throw new IOException("The file ended early.");
                    offset += n;
                }
                return Utf8.GetString(bytes);
            }
        }

        internal static void WriteFile(string path, string text)
        {
            string temp = path + "." + NewId() + ".tmp";
            try
            {
                byte[] bytes = Utf8.GetBytes(text);
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp))
                {
                    try { File.Delete(temp); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        // Parse strictly so date-like strings and arbitrary part keys stay intact.
        private sealed class JsonSyntax
        {
            private readonly string text;
            private int pos;
            internal JsonSyntax(string text) { this.text = text; }
            private void Fail() { throw new FormatException("The text is not valid JSON."); }
            private char Peek() { return pos < text.Length ? text[pos] : '\0'; }
            private void Space()
            {
                while (pos < text.Length && (Peek() == ' ' || Peek() == '\t' ||
                    Peek() == '\n' || Peek() == '\r')) pos++;
            }
            private bool Take(char c)
            {
                if (pos >= text.Length || Peek() != c) return false;
                pos++;
                return true;
            }
            private void Need(char c) { if (!Take(c)) Fail(); }

            internal object Read()
            {
                object result = Value(0);
                Space();
                if (pos != text.Length) Fail();
                return result;
            }

            private object Value(int depth)
            {
                if (depth > 64) throw new FormatException("The JSON is nested too deeply.");
                Space();
                switch (Peek())
                {
                    case '{':
                        pos++; Space();
                        var map = new Dictionary<string, object>(StringComparer.Ordinal);
                        if (Take('}')) return map;
                        while (true)
                        {
                            Space();
                            string key = Quoted();
                            if (map.ContainsKey(key)) throw new FormatException("The JSON contains a duplicate key.");
                            Space(); Need(':');
                            map.Add(key, Value(depth + 1));
                            Space();
                            if (Take('}')) return map;
                            Need(',');
                        }
                    case '[':
                        pos++; Space();
                        var list = new List<object>();
                        if (Take(']')) return list;
                        while (true)
                        {
                            list.Add(Value(depth + 1));
                            Space();
                            if (Take(']')) return list;
                            Need(',');
                        }
                    case '"': return Quoted();
                    case 't': Word("true"); return true;
                    case 'f': Word("false"); return false;
                    case 'n': Word("null"); return null;
                    default: return Number();
                }
            }

            private void Word(string word)
            {
                foreach (char c in word) Need(c);
            }

            private string Quoted()
            {
                Need('"');
                var result = new StringBuilder();
                while (pos < text.Length)
                {
                    char c = text[pos++];
                    if (c == '"')
                    {
                        string value = result.ToString();
                        Utf8.GetByteCount(value);
                        return value;
                    }
                    if (c < 32) Fail();
                    if (c != '\\') { result.Append(c); continue; }
                    if (pos >= text.Length) Fail();
                    switch (text[pos++])
                    {
                        case '"': result.Append('"'); break;
                        case '\\': result.Append('\\'); break;
                        case '/': result.Append('/'); break;
                        case 'b': result.Append('\b'); break;
                        case 'f': result.Append('\f'); break;
                        case 'n': result.Append('\n'); break;
                        case 'r': result.Append('\r'); break;
                        case 't': result.Append('\t'); break;
                        case 'u':
                            int code = 0;
                            for (int i = 0; i < 4; i++)
                            {
                                char digit = Peek();
                                if (!Uri.IsHexDigit(digit)) Fail();
                                code = code * 16 + Uri.FromHex(digit);
                                pos++;
                            }
                            result.Append((char)code);
                            break;
                        default: Fail(); break;
                    }
                }
                Fail();
                return null;
            }

            private bool Digit() { return Peek() >= '0' && Peek() <= '9'; }
            private void Digits()
            {
                if (!Digit()) Fail();
                while (Digit()) pos++;
            }

            private object Number()
            {
                int start = pos;
                Take('-');
                if (!Take('0')) Digits();
                if (Take('.')) Digits();
                if (Take('e') || Take('E'))
                {
                    if (!Take('+')) Take('-');
                    Digits();
                }
                return new JsonNumber(text.Substring(start, pos - start));
            }
        }
    }
}
