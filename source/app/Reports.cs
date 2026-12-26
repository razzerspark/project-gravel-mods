using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public class PlayerCount { public DateTime Utc; public int Players; }
    public class SessionInfo
    {
        public string Id, HostName, SiteName, Notes, AppVersion, GameBuild;
        public DateTime StartUtc, EndUtc;
        public List<PlayerCount> Counts;
    }
    public class NameCount { public string Name; public int Count; }
    public class SessionReport
    {
        public SessionInfo Info;
        public TimeSpan Length;
        public int UniquePlayers;
        public int? PeakPlayers;
        public int Spawned, QRequests, QFailed, Blocked, Returned, Recovered,
            CleanedUp, Restrictions, ModErrors;
        public List<NameCount> TopVehicles, TopBlocked;
    }
    public class ReportChange { public string What; public double Before, After; }

    public static class SessionReports
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static SessionReport Build(SessionInfo info, IEnumerable<ActivityEvent> events)
        {
            if (info == null) throw new ArgumentNullException("info");

            var report = new SessionReport
            {
                Info = info,
                Length = info.EndUtc - info.StartUtc,
                TopVehicles = new List<NameCount>(),
                TopBlocked = new List<NameCount>()
            };

            if (info.Counts != null)
            {
                foreach (PlayerCount count in info.Counts)
                {
                    if (count != null && (!report.PeakPlayers.HasValue ||
                        count.Players > report.PeakPlayers.Value))
                        report.PeakPlayers = count.Players;
                }
            }

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var vehicles = new Dictionary<string, int>(StringComparer.Ordinal);
            var blocked = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (ActivityEvent item in events ?? Enumerable.Empty<ActivityEvent>())
            {
                if (item == null || !String.Equals(item.Session, info.Id, StringComparison.Ordinal))
                    continue;

                if (!String.IsNullOrWhiteSpace(item.Player))
                    names.Add(item.Player);

                switch (item.Type)
                {
                    case "spawn": report.Spawned++; AddName(vehicles, item.Vehicle); break;
                    case "q_request": report.QRequests++; break;
                    case "q_failed": report.QFailed++; break;
                    case "blocked": report.Blocked++; AddName(blocked, item.Vehicle); break;
                    case "return": report.Returned++; break;
                    case "recovery": report.Recovered++; break;
                    case "cleanup": report.CleanedUp++; break;
                    case "restriction": report.Restrictions++; break;
                    case "mod_error": report.ModErrors++; break;
                }
            }

            report.UniquePlayers = names.Count;
            report.TopVehicles = TopFive(vehicles);
            report.TopBlocked = TopFive(blocked);
            return report;
        }

        public static List<ReportChange> Compare(SessionReport before, SessionReport after)
        {
            Check(before, "before");
            Check(after, "after");

            var changes = new List<ReportChange>();
            Change(changes, "Length (minutes)", before.Length.TotalMinutes, after.Length.TotalMinutes);
            Change(changes, "UniquePlayers", before.UniquePlayers, after.UniquePlayers);
            if (before.PeakPlayers.HasValue && after.PeakPlayers.HasValue)
                Change(changes, "PeakPlayers", before.PeakPlayers.Value, after.PeakPlayers.Value);
            Change(changes, "Spawned", before.Spawned, after.Spawned);
            Change(changes, "QRequests", before.QRequests, after.QRequests);
            Change(changes, "QFailed", before.QFailed, after.QFailed);
            Change(changes, "Blocked", before.Blocked, after.Blocked);
            Change(changes, "Returned", before.Returned, after.Returned);
            Change(changes, "Recovered", before.Recovered, after.Recovered);
            Change(changes, "CleanedUp", before.CleanedUp, after.CleanedUp);
            Change(changes, "Restrictions", before.Restrictions, after.Restrictions);
            Change(changes, "ModErrors", before.ModErrors, after.ModErrors);
            return changes;
        }

        public static string ToText(SessionReport report)
        {
            Check(report, "report");
            var output = new StringBuilder();
            output.AppendLine("PROJECT GRAVEL SESSION REPORT");
            output.AppendLine();
            foreach (var row in Details(report))
                output.AppendLine(row.Key + ": " + row.Value);
            output.AppendLine();
            foreach (var row in Metrics(report))
                output.AppendLine(row.Key + ": " + row.Value);
            TextTop(output, "Top vehicles", report.TopVehicles);
            TextTop(output, "Top blocked vehicles", report.TopBlocked);
            return output.ToString();
        }

        public static string ToCsv(SessionReport report)
        {
            Check(report, "report");
            var output = new StringBuilder();
            CsvRow(output, "Section", "Name", "Value");
            foreach (var row in Details(report))
                CsvRow(output, "Session", row.Key, row.Value);
            foreach (var row in Metrics(report))
                CsvRow(output, "Summary", row.Key, row.Value);
            CsvTop(output, "Top vehicles", report.TopVehicles);
            CsvTop(output, "Top blocked vehicles", report.TopBlocked);
            return output.ToString();
        }

        public static string ToJson(SessionReport report)
        {
            Check(report, "report");
            SessionInfo info = report.Info;
            // ISO 8601 UTC strings avoid locale-dependent JSON dates.
            var data = new
            {
                Info = new
                {
                    info.Id, info.HostName, info.SiteName, info.Notes,
                    info.AppVersion, info.GameBuild,
                    StartUtc = UtcText(info.StartUtc),
                    EndUtc = UtcText(info.EndUtc),
                    Counts = info.Counts == null ? null : info.Counts
                        .Where(c => c != null)
                        .Select(c => new { Utc = UtcText(c.Utc), c.Players }).ToArray()
                },
                Length = report.Length.ToString("c", Invariant),
                report.UniquePlayers,
                report.PeakPlayers,
                PeakPlayersStatus = report.PeakPlayers.HasValue ? "recorded" : "not recorded",
                report.Spawned, report.QRequests, report.QFailed, report.Blocked,
                report.Returned, report.Recovered, report.CleanedUp,
                report.Restrictions, report.ModErrors,
                TopVehicles = (report.TopVehicles ?? new List<NameCount>())
                    .Select(n => new { n.Name, n.Count }).ToArray(),
                TopBlocked = (report.TopBlocked ?? new List<NameCount>())
                    .Select(n => new { n.Name, n.Count }).ToArray()
            };
            return new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue }.Serialize(data);
        }

        public static string ToHtml(SessionReport report)
        {
            Check(report, "report");
            var output = new StringBuilder();
            output.AppendLine("<!DOCTYPE html>");
            output.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\">");
            output.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
            output.AppendLine("<title>PROJECT GRAVEL SESSION REPORT</title>");
            output.AppendLine("<style>");
            output.AppendLine("body{background:#0B0C0F;color:#FFF8E6;font:16px/1.5 Arial,sans-serif;margin:0;padding:24px}");
            output.AppendLine("main{max-width:960px;margin:auto}h1{font-size:28px;color:#FFBA00;border-bottom:3px solid #FFBA00;padding-bottom:12px}");
            output.AppendLine("section{background:#26282D;border:1px solid #43464D;padding:20px;margin:16px 0}h2{font-size:19px;margin:0 0 12px;color:#FFBA00}");
            output.AppendLine("table{border-collapse:collapse;width:100%;table-layout:fixed}th,td{text-align:left;vertical-align:top;padding:9px 6px;border-bottom:1px solid #43464D;overflow-wrap:break-word;word-wrap:break-word}");
            output.AppendLine("th{color:#A0A4AB;font-weight:normal;width:42%}td{white-space:pre-wrap}p{color:#A0A4AB;margin:0}");
            output.AppendLine("@media(max-width:520px){body{padding:12px}section{padding:12px}h1{font-size:23px}}");
            output.AppendLine("@media print{body,section{background:white;color:#111;margin:0;padding:10px}h1,h2,th,p{color:#111}h1,section,th,td{border-color:#aaa}section{margin:10px 0}tr{break-inside:avoid;page-break-inside:avoid}h2{break-after:avoid;page-break-after:avoid}}");
            output.AppendLine("</style></head><body><main>");
            output.AppendLine("<h1>PROJECT GRAVEL SESSION REPORT</h1>");
            HtmlTable(output, "Session details", Details(report));
            HtmlTable(output, "Session summary", Metrics(report));
            HtmlTop(output, "Top vehicles", report.TopVehicles);
            HtmlTop(output, "Top blocked vehicles", report.TopBlocked);
            output.AppendLine("</main></body></html>");
            return output.ToString();
        }

        private static void Check(SessionReport report, string parameter)
        {
            if (report == null) throw new ArgumentNullException(parameter);
            if (report.Info == null) throw new ArgumentException("Session info is missing.", parameter);
        }

        private static void AddName(Dictionary<string, int> counts, string name)
        {
            if (String.IsNullOrWhiteSpace(name)) return;
            int count;
            counts.TryGetValue(name, out count);
            counts[name] = count + 1;
        }

        private static List<NameCount> TopFive(Dictionary<string, int> counts)
        {
            return counts.OrderByDescending(p => p.Value)
                .ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => p.Key, StringComparer.Ordinal)
                .Take(5)
                .Select(p => new NameCount { Name = p.Key, Count = p.Value })
                .ToList();
        }

        private static void Change(List<ReportChange> items, string what, double before, double after)
        {
            if (before != after)
                items.Add(new ReportChange { What = what, Before = before, After = after });
        }

        private static DateTime AsUtc(DateTime value)
        {
            return value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();
        }

        private static string UtcText(DateTime value)
        {
            return AsUtc(value).ToString("o", Invariant);
        }

        private static string LocalText(DateTime value)
        {
            return AsUtc(value).ToLocalTime().ToString("dd MMM yyyy, HH:mm", Invariant);
        }

        private static string Number(int value)
        {
            return value.ToString(Invariant);
        }

        private static KeyValuePair<string, string> Row(string name, string value)
        {
            return new KeyValuePair<string, string>(name, value ?? "");
        }

        private static IEnumerable<KeyValuePair<string, string>> Details(SessionReport report)
        {
            SessionInfo info = report.Info;
            yield return Row("Session ID", info.Id);
            yield return Row("Host", info.HostName);
            yield return Row("Site", info.SiteName);
            yield return Row("Start (local time)", LocalText(info.StartUtc));
            yield return Row("End (local time)", LocalText(info.EndUtc));
            yield return Row("Length", report.Length.ToString("c", Invariant));
            yield return Row("App version", info.AppVersion);
            yield return Row("Game build", info.GameBuild);
            yield return Row("Notes", info.Notes);
        }

        private static IEnumerable<KeyValuePair<string, string>> Metrics(SessionReport report)
        {
            yield return Row("Players (different names)", Number(report.UniquePlayers));
            yield return Row("Peak players", report.PeakPlayers.HasValue
                ? Number(report.PeakPlayers.Value) : "not recorded");
            yield return Row("Spawned", Number(report.Spawned));
            yield return Row("Q requests", Number(report.QRequests));
            yield return Row("Q failed", Number(report.QFailed));
            yield return Row("Blocked", Number(report.Blocked));
            yield return Row("Returned", Number(report.Returned));
            yield return Row("Recovered", Number(report.Recovered));
            yield return Row("Cleaned up", Number(report.CleanedUp));
            yield return Row("Restrictions", Number(report.Restrictions));
            yield return Row("Mod errors", Number(report.ModErrors));
        }

        private static void TextTop(StringBuilder output, string title, List<NameCount> items)
        {
            output.AppendLine().AppendLine(title + ":");
            if (items == null || items.Count == 0)
            {
                output.AppendLine("None");
                return;
            }
            foreach (NameCount item in items)
                output.AppendLine(item.Name + ": " + Number(item.Count));
        }

        private static string CsvValue(string value)
        {
            value = value ?? "";
            string trimmed = value.TrimStart();
            if (trimmed.Length > 0 && "=+-@".IndexOf(trimmed[0]) >= 0)
                value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static void CsvRow(StringBuilder output, params string[] values)
        {
            output.Append(String.Join(",", values.Select(CsvValue))).Append("\r\n");
        }

        private static void CsvTop(StringBuilder output, string title, List<NameCount> items)
        {
            if (items == null || items.Count == 0)
            {
                CsvRow(output, title, "None", "");
                return;
            }
            foreach (NameCount item in items)
                CsvRow(output, title, item.Name, Number(item.Count));
        }

        private static string Html(string value)
        {
            return (value ?? "").Replace("&", "&amp;").Replace("<", "&lt;")
                .Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");
        }

        private static void HtmlTable(StringBuilder output, string title,
            IEnumerable<KeyValuePair<string, string>> rows)
        {
            output.Append("<section><h2>").Append(Html(title)).AppendLine("</h2><table>");
            foreach (var row in rows)
            {
                output.Append("<tr><th scope=\"row\">").Append(Html(row.Key))
                    .Append("</th><td>").Append(Html(row.Value)).AppendLine("</td></tr>");
            }
            output.AppendLine("</table></section>");
        }

        private static void HtmlTop(StringBuilder output, string title, List<NameCount> items)
        {
            if (items == null || items.Count == 0)
            {
                output.Append("<section><h2>").Append(Html(title))
                    .AppendLine("</h2><p>None</p></section>");
                return;
            }
            HtmlTable(output, title, items.Select(item => Row(item.Name, Number(item.Count))));
        }
    }
}
