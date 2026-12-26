using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public class ActivityQuery
    {
        public string Text, Player, Vehicle, Session, Type;
        public DateTime? FromUtc, ToUtc;
        public int Skip, Take;
    }

    public class ActivityPage
    {
        public List<ActivityEvent> Events;
        public int TotalMatches;
    }

    public class ActivityStore : IDisposable
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;
        private readonly string folder, current;
        private readonly long maxFileBytes;
        private readonly int keepDays;
        private readonly object queueGate = new object();
        private readonly object ioGate = new object();
        private readonly object disposeGate = new object();
        private readonly Queue<ActivityEvent> pending = new Queue<ActivityEvent>();
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly Thread writer;
        private bool closing, disposed;
        private readonly JavaScriptSerializer serializer = NewSerializer();
        private readonly Dictionary<string, Bounds> bounds =
            new Dictionary<string, Bounds>(StringComparer.OrdinalIgnoreCase);

        private sealed class Bounds
        {
            public long Length;
            public DateTime Modified, Min, Max;
            public bool HasEvents;

            public void Include(DateTime utc)
            {
                if (!HasEvents || utc < Min) Min = utc;
                if (!HasEvents || utc > Max) Max = utc;
                HasEvents = true;
            }
        }

        private sealed class Ranked
        {
            public ActivityEvent Event;
            public long Order;
        }

        private sealed class RankComparer : IComparer<Ranked>
        {
            public int Compare(Ranked a, Ranked b)
            {
                int c = a.Event.Utc.CompareTo(b.Event.Utc);
                return c != 0 ? c : a.Order.CompareTo(b.Order);
            }
        }

        public ActivityStore(string folder, long maxFileBytes, int keepDays)
        {
            if (string.IsNullOrWhiteSpace(folder))
                throw new ArgumentException("Choose a folder.", "folder");
            if (maxFileBytes <= 0) throw new ArgumentOutOfRangeException("maxFileBytes");
            if (keepDays < 0) throw new ArgumentOutOfRangeException("keepDays");
            this.folder = Path.GetFullPath(folder);
            this.maxFileBytes = maxFileBytes;
            this.keepDays = keepDays;
            current = Path.Combine(this.folder, "activity.jsonl");
            Directory.CreateDirectory(this.folder);
            writer = new Thread(WriteLoop);
            writer.IsBackground = true;
            writer.Name = "Activity writer";
            writer.Start();
        }

        private static JavaScriptSerializer NewSerializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        }

        private static DateTime UtcDate(DateTime date)
        {
            if (date.Kind == DateTimeKind.Unspecified)
                return DateTime.SpecifyKind(date, DateTimeKind.Utc);
            return date.ToUniversalTime();
        }

        private static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            value = value.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            // Do not split a UTF-16 surrogate pair at the length limit.
            if (value.Length > 300)
                value = value.Substring(0, char.IsHighSurrogate(value[299]) ? 299 : 300);
            return value;
        }

        private static ActivityEvent Copy(ActivityEvent e)
        {
            return new ActivityEvent
            {
                Id = Clean(e.Id), Utc = UtcDate(e.Utc), Session = Clean(e.Session),
                Type = Clean(e.Type), Player = Clean(e.Player), Vehicle = Clean(e.Vehicle),
                FleetNumber = Clean(e.FleetNumber), Result = Clean(e.Result),
                Reason = Clean(e.Reason), Admin = Clean(e.Admin)
            };
        }

        private void CheckOpen()
        {
            if (closing) throw new ObjectDisposedException("ActivityStore");
        }

        public void Add(ActivityEvent e)
        {
            if (e == null) throw new ArgumentNullException("e");
            lock (queueGate)
            {
                CheckOpen();
                ActivityEvent item = Copy(e);
                if (string.IsNullOrWhiteSpace(item.Id))
                {
                    item.Id = Guid.NewGuid().ToString("N");
                    e.Id = item.Id;
                }
                pending.Enqueue(item);
            }
        }

        private void WriteLoop()
        {
            while (!stop.WaitOne(1000))
            {
                lock (ioGate)
                {
                    lock (queueGate) { if (closing) return; }
                    try { WritePending(); }
                    catch (IOException) { /* Retry; explicit Flush reports errors. */ }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        public void Flush()
        {
            lock (ioGate)
            {
                lock (queueGate) { CheckOpen(); }
                WritePending();
            }
        }

        private void WritePending()
        {
            ActivityEvent[] batch;
            lock (queueGate) { batch = pending.ToArray(); }
            int index = 0;
            while (index < batch.Length)
            {
                RotateIfNeeded();
                var info = new FileInfo(current);
                long size = info.Exists ? info.Length : 0;
                Bounds known;
                if (size == 0) known = new Bounds();
                else if (!bounds.TryGetValue(current, out known) ||
                    known.Length != size || known.Modified != info.LastWriteTimeUtc)
                    known = null;
                bool needsNewline = NeedsNewline(current);
                if (needsNewline) size++;
                int start = index;
                var lines = new List<byte[]>();
                do
                {
                    byte[] line = Utf8.GetBytes(serializer.Serialize(batch[index]) + "\n");
                    lines.Add(line);
                    size += line.Length;
                    index++;
                }
                while (index < batch.Length && size <= maxFileBytes);

                Commit(lines, needsNewline);
                // Remove committed items before attempting a rotation that might fail.
                lock (queueGate)
                {
                    for (int i = start; i < index; i++) pending.Dequeue();
                }
                bounds.Remove(current);
                if (known != null)
                {
                    for (int i = start; i < index; i++)
                    {
                        // JavaScriptSerializer stores dates at millisecond precision.
                        // Widen bounds slightly so a rounded date is never skipped.
                        DateTime utc = batch[i].Utc;
                        known.Include(utc.Ticks >= TimeSpan.TicksPerMillisecond
                            ? utc.AddMilliseconds(-1) : DateTime.MinValue);
                        known.Include(utc.Ticks <= DateTime.MaxValue.Ticks - TimeSpan.TicksPerMillisecond
                            ? utc.AddMilliseconds(1) : DateTime.MaxValue);
                    }
                    var updated = new FileInfo(current);
                    known.Length = updated.Length;
                    known.Modified = updated.LastWriteTimeUtc;
                    bounds[current] = known;
                }
                RotateIfNeeded();
            }
        }

        private static bool NeedsNewline(string path)
        {
            if (!File.Exists(path)) return false;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length == 0) return false;
                stream.Seek(-1, SeekOrigin.End);
                return stream.ReadByte() != 10;
            }
        }

        private void Commit(List<byte[]> lines, bool needsNewline)
        {
            // Added to the end: a crash can cut the last line short, and that line is then skipped when it is read.
            using (var target = new FileStream(current, FileMode.Append, FileAccess.Write, FileShare.Read))
            {
                if (needsNewline) target.WriteByte(10);
                foreach (byte[] line in lines) target.Write(line, 0, line.Length);
                target.Flush(true);
            }
        }

        private void RotateIfNeeded()
        {
            if (!File.Exists(current) || new FileInfo(current).Length <= maxFileBytes) return;
            string stem = Path.Combine(folder, "activity-" +
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            string archive = stem + ".jsonl";
            int suffix = 2;
            while (File.Exists(archive))
                archive = stem + "-" + (suffix++).ToString(CultureInfo.InvariantCulture) + ".jsonl";
            Bounds known;
            var info = new FileInfo(current);
            if (!bounds.TryGetValue(current, out known) || known.Length != info.Length ||
                known.Modified != info.LastWriteTimeUtc) known = null;
            File.Move(current, archive);
            bounds.Remove(current);
            if (known != null)
            {
                var moved = new FileInfo(archive);
                known.Length = moved.Length;
                known.Modified = moved.LastWriteTimeUtc;
                bounds[archive] = known;
            }
            Commit(new List<byte[]>(), false);
        }

        private IEnumerable<string> Archives()
        {
            return Directory.EnumerateFiles(folder, "activity-*.jsonl", SearchOption.TopDirectoryOnly)
                .Where(p => Path.GetFileName(p).StartsWith("activity-", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(Path.GetExtension(p), ".jsonl", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
        }

        private IEnumerable<string> Files()
        {
            foreach (string path in Archives()) yield return path;
            if (File.Exists(current)) yield return current;
        }

        private static bool EqualOrAny(string value, string filter)
        {
            return string.IsNullOrEmpty(filter) || IgnoreCase.Equals(value, filter);
        }

        private static bool Contains(string value, string filter)
        {
            return !string.IsNullOrEmpty(value) &&
                value.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool Matches(ActivityEvent e, ActivityQuery q, DateTime? from, DateTime? to)
        {
            if (from.HasValue && e.Utc < from.Value || to.HasValue && e.Utc > to.Value)
                return false;
            if (!EqualOrAny(e.Player, q.Player) || !EqualOrAny(e.Vehicle, q.Vehicle) ||
                !EqualOrAny(e.Session, q.Session) || !EqualOrAny(e.Type, q.Type)) return false;
            return string.IsNullOrEmpty(q.Text) || Contains(e.Player, q.Text) ||
                Contains(e.Vehicle, q.Text) || Contains(e.Reason, q.Text) ||
                Contains(e.FleetNumber, q.Text) || Contains(e.Admin, q.Text);
        }

        private ActivityEvent Parse(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return null;
            try
            {
                ActivityEvent e = serializer.Deserialize<ActivityEvent>(line);
                if (e == null || string.IsNullOrEmpty(e.Id) || e.Utc.Kind == DateTimeKind.Unspecified &&
                    e.Utc == default(DateTime)) return null;
                return Copy(e);
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
            catch (InvalidCastException) { return null; }
            catch (NotSupportedException) { return null; }
        }

        private void Visit(DateTime? from, DateTime? to, Action<ActivityEvent> visitor)
        {
            foreach (string path in Files())
            {
                var info = new FileInfo(path);
                Bounds known;
                if ((from.HasValue || to.HasValue) &&
                    bounds.TryGetValue(path, out known) && known.Length == info.Length &&
                    known.Modified == info.LastWriteTimeUtc &&
                    (!known.HasEvents || from.HasValue && known.Max < from.Value ||
                     to.HasValue && known.Min > to.Value))
                    continue;

                var scanned = new Bounds { Length = info.Length, Modified = info.LastWriteTimeUtc };
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var reader = new StreamReader(stream, Utf8, false))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        ActivityEvent e = Parse(line);
                        if (e == null) continue;
                        scanned.Include(e.Utc);
                        visitor(e);
                    }
                }
                bounds[path] = scanned;
            }

            // The writer cannot commit while this scan holds ioGate.
            ActivityEvent[] snapshot;
            lock (queueGate) { snapshot = pending.ToArray(); }
            foreach (ActivityEvent item in snapshot) visitor(Copy(item));
        }

        public ActivityPage Find(ActivityQuery query)
        {
            if (query == null) query = new ActivityQuery();
            int skip = Math.Max(0, query.Skip);
            int take = query.Take > 0 ? query.Take : 100;
            long limit = (long)skip + take;
            DateTime? from = query.FromUtc.HasValue ? (DateTime?)UtcDate(query.FromUtc.Value) : null;
            DateTime? to = query.ToUtc.HasValue ? (DateTime?)UtcDate(query.ToUtc.Value) : null;
            lock (ioGate)
            {
                lock (queueGate) { CheckOpen(); }
                var page = new ActivityPage { Events = new List<ActivityEvent>() };
                if (from.HasValue && to.HasValue && from.Value > to.Value) return page;
                var best = new SortedSet<Ranked>(new RankComparer());
                long order = 0;
                Visit(from, to, e =>
                {
                    if (!Matches(e, query, from, to)) return;
                    page.TotalMatches++;
                    var candidate = new Ranked { Event = e, Order = order++ };
                    if (best.Count < limit) best.Add(candidate);
                    else if (best.Comparer.Compare(candidate, best.Min) > 0)
                    {
                        best.Remove(best.Min);
                        best.Add(candidate);
                    }
                });
                foreach (Ranked item in best.Reverse().Skip(skip).Take(take))
                    page.Events.Add(item.Event);
                return page;
            }
        }

        public List<string> Sessions()
        {
            lock (ioGate)
            {
                lock (queueGate) { CheckOpen(); }
                var sessions = new SortedSet<string>(IgnoreCase);
                Visit(null, null, e => { if (!string.IsNullOrEmpty(e.Session)) sessions.Add(e.Session); });
                return sessions.ToList();
            }
        }

        private static DateTime ArchiveDate(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            DateTime utc;
            if (name.Length >= 24 && DateTime.TryParseExact(name.Substring(9, 15),
                "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out utc))
                return utc;
            return File.GetLastWriteTimeUtc(path);
        }

        public int RemoveOld(DateTime nowUtc)
        {
            lock (ioGate)
            {
                lock (queueGate) { CheckOpen(); }
                if (keepDays == 0) return 0;
                DateTime now = UtcDate(nowUtc);
                DateTime cutoff = keepDays >= (now - DateTime.MinValue).TotalDays
                    ? DateTime.MinValue : now.AddDays(-keepDays);
                int removed = 0;
                foreach (string path in Archives().ToList())
                {
                    if (ArchiveDate(path) >= cutoff) continue;
                    File.Delete(path);
                    bounds.Remove(path);
                    removed++;
                }
                return removed;
            }
        }

        public void Clear()
        {
            lock (ioGate)
            {
                lock (queueGate) { CheckOpen(); }
                foreach (string path in Files().ToList()) File.Delete(path);
                lock (queueGate) { pending.Clear(); }
                bounds.Clear();
            }
        }

        public void Dispose()
        {
            lock (disposeGate)
            {
                if (disposed) return;
                lock (queueGate) { closing = true; }
                stop.Set();
                writer.Join();
                lock (ioGate) { WritePending(); }
                stop.Dispose();
                disposed = true;
            }
        }

        private static readonly string[] Headers =
        {
            "Id", "Utc", "Session", "Type", "Player", "Vehicle", "FleetNumber", "Result", "Reason", "Admin"
        };

        private static string[] Values(ActivityEvent e)
        {
            return new[] { e.Id, UtcDate(e.Utc).ToString("o", CultureInfo.InvariantCulture),
                e.Session, e.Type, e.Player, e.Vehicle, e.FleetNumber, e.Result, e.Reason, e.Admin };
        }

        private static string CsvCell(string value)
        {
            value = value ?? "";
            if (value.Length > 0 && "=+-@".IndexOf(value[0]) >= 0) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        public static string ToCsv(IEnumerable<ActivityEvent> events)
        {
            var result = new StringBuilder();
            result.Append(string.Join(",", Headers.Select(CsvCell))).Append("\r\n");
            foreach (ActivityEvent e in events)
                result.Append(string.Join(",", Values(e).Select(CsvCell))).Append("\r\n");
            return result.ToString();
        }

        public static string ToJson(IEnumerable<ActivityEvent> events)
        {
            var json = NewSerializer();
            var result = new StringBuilder("[");
            bool first = true;
            foreach (ActivityEvent e in events)
            {
                if (!first) result.Append(',');
                result.Append(json.Serialize(e));
                first = false;
            }
            return result.Append(']').ToString();
        }

        public static string ToText(IEnumerable<ActivityEvent> events)
        {
            var result = new StringBuilder();
            foreach (ActivityEvent e in events)
            {
                string[] values = Values(e);
                for (int i = 0; i < values.Length; i++)
                {
                    if (i > 0) result.Append(" | ");
                    result.Append(Headers[i]).Append(": ").Append(Clean(values[i]));
                }
                result.Append("\r\n");
            }
            return result.ToString();
        }
    }
}
