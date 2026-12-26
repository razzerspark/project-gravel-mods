using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public class DiscordSettings
    {
        public bool Enabled;
        public string ProtectedWebhook;
        public Dictionary<string, bool> Categories;
        public int MinimumSecondsBetween;
    }

    public class DiscordField
    {
        public string Name, Value;
        public bool Inline;
    }

    public class DiscordMessage
    {
        public string Key, Category, Title, Body;
        public List<DiscordField> Fields;
        public DateTime Utc;
    }

    public class HttpAnswer
    {
        public int Status;
        public string Body;
        public double? RetryAfterSeconds;
    }

    public static class DiscordCategories
    {
        public static readonly string[] All = {
            "session_start", "session_end", "handover", "blocked_summary",
            "fleet_summary", "lockdown", "mod_update", "announcement"
        };
    }

    public static class DiscordSecrets
    {
        private static readonly Regex Valid = new Regex(
            @"\A(?i:https://(?:discord\.com|discordapp\.com))/api/webhooks/[0-9]+/[A-Za-z0-9_-]+\z",
            RegexOptions.CultureInvariant);

        private static readonly Regex Secret = new Regex(
            @"(?:https?://)?(?:discord\.com|discordapp\.com)(?::[0-9]+)?/api(?:/v[0-9]+)?/webhooks/[0-9]+/[A-Za-z0-9_-]+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool LooksRight(string webhook, out string whyNot)
        {
            whyNot = "Enter a valid Discord webhook address";
            if (String.IsNullOrEmpty(webhook) || !Valid.IsMatch(webhook))
                return false;

            Uri uri;
            if (!Uri.TryCreate(webhook, UriKind.Absolute, out uri) ||
                uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort ||
                !String.IsNullOrEmpty(uri.UserInfo))
                return false;

            whyNot = "";
            return true;
        }

        public static string Protect(string webhook)
        {
            string whyNot;
            if (!LooksRight(webhook, out whyNot))
                return "";
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(webhook);
                return Convert.ToBase64String(
                    ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser));
            }
            catch (Exception) { return ""; }
        }

        public static string Unprotect(string protectedText)
        {
            if (String.IsNullOrEmpty(protectedText))
                return "";
            try
            {
                byte[] bytes = ProtectedData.Unprotect(
                    Convert.FromBase64String(protectedText), null, DataProtectionScope.CurrentUser);
                string address = Encoding.UTF8.GetString(bytes);
                string whyNot;
                return LooksRight(address, out whyNot) ? address : "";
            }
            catch (Exception) { return ""; }
        }

        public static string Hide(string anyText)
        {
            return Secret.Replace(anyText ?? "", "[hidden]");
        }
    }

    public class DiscordSender : IDisposable
    {
        private const string Footer = "Project Gravel Mod Manager";
        private static readonly int[] RetryDelays = { 5, 15, 60, 300 };
        private readonly DiscordSettings settings;
        private readonly Func<string, string, HttpAnswer> post;
        private readonly Func<DateTime> utcNow;
        private readonly Queue<Pending> pending = new Queue<Pending>();
        private readonly Queue<string> keyOrder = new Queue<string>();
        private readonly HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);

        private bool disposed, halted, seenSettings, seenEnabled;
        private int seenMinimum;
        private string seenProtected;
        private bool[] seenCategories;
        private DateTime? lastAttempt;
        private DateTime rateLimitedUntil = DateTime.MinValue;
        private string lastProblem = "";

        private sealed class Pending
        {
            public string Category;
            public string Json;
            public int Failures;
            public DateTime Due;
        }

        public DiscordSender(DiscordSettings settings, Func<string, string, HttpAnswer> post,
            Func<DateTime> utcNow)
        {
            this.settings = settings ?? new DiscordSettings();
            this.post = post ?? new Func<string, string, HttpAnswer>(RealPost);
            this.utcNow = utcNow ?? new Func<DateTime>(() => DateTime.UtcNow);
        }

        public static DiscordSettings Defaults()
        {
            var result = new DiscordSettings {
                Enabled = false, ProtectedWebhook = "", MinimumSecondsBetween = 5,
                Categories = new Dictionary<string, bool>(StringComparer.Ordinal)
            };
            foreach (string category in DiscordCategories.All)
                result.Categories[category] = false;
            return result;
        }

        private static string SafeText(string text)
        {
            text = DiscordSecrets.Hide(text);
            var builder = new StringBuilder();
            foreach (char c in text)
            {
                if ("\\*_~`|>[]()".IndexOf(c) >= 0)      // brackets too, or a player's name could be a link
                    builder.Append('\\');
                builder.Append(c);
            }
            return builder.ToString().Replace("\\[hidden\\]", "[hidden]");
        }

        private static string Cut(string value, int limit)
        {
            if (limit <= 0) return "";
            if (value.Length <= limit) return value;
            if (limit < 3) return "";
            int end = limit - 3;
            // Do not split a surrogate pair or leave an unmatched Markdown escape.
            if (end > 0 && Char.IsHighSurrogate(value[end - 1])) end--;
            int slashes = 0;
            for (int i = end - 1; i >= 0 && value[i] == '\\'; i--) slashes++;
            if (slashes % 2 != 0) end--;
            return value.Substring(0, end) + "...";
        }

        private static string Take(string value, int limit, ref int remaining)
        {
            string result = Cut(value, Math.Min(limit, remaining));
            remaining -= result.Length;
            return result;
        }

        public static string BuildJson(DiscordMessage message)
        {
            if (message == null) message = new DiscordMessage();
            int remaining = 6000 - Footer.Length;
            var embed = new Dictionary<string, object>();
            string title = Take(SafeText(message.Title), 256, ref remaining);
            string body = Take(SafeText(message.Body), 4096, ref remaining);
            if (title.Length != 0) embed["title"] = title;
            if (body.Length != 0) embed["description"] = body;
            embed["color"] = 16759296;
            embed["footer"] = new Dictionary<string, object> { { "text", Footer } };
            if (message.Utc != default(DateTime))
            {
                DateTime stamp = message.Utc.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(message.Utc, DateTimeKind.Utc)
                    : message.Utc.ToUniversalTime();
                embed["timestamp"] = stamp.ToString("o", CultureInfo.InvariantCulture);
            }

            var fields = new List<object>();
            if (message.Fields != null)
            {
                foreach (DiscordField field in message.Fields)
                {
                    if (fields.Count == 25 || remaining < 2) break;
                    if (field == null) continue;
                    string name = SafeText(field.Name);
                    string value = SafeText(field.Value);
                    if (String.IsNullOrWhiteSpace(name)) name = "-";
                    if (String.IsNullOrWhiteSpace(value)) value = "-";
                    int budget = remaining;
                    name = Take(name, Math.Min(256, budget - Math.Min(value.Length, 3)), ref budget);
                    value = Take(value, 1024, ref budget);
                    if (name.Length == 0 || value.Length == 0) break;
                    remaining = budget;
                    fields.Add(new Dictionary<string, object> {
                        { "name", name }, { "value", value }, { "inline", field.Inline }
                    });
                }
            }
            if (fields.Count != 0) embed["fields"] = fields;
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object> {
                { "embeds", new object[] { embed } },
                { "allowed_mentions", new Dictionary<string, object> { { "parse", new string[0] } } }
            });
        }

        public static HttpAnswer RealPost(string webhook, string json)
        {
            string whyNot;
            if (!DiscordSecrets.LooksRight(webhook, out whyNot))
                return new HttpAnswer { Status = 0, Body = "" };

            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var request = (HttpWebRequest)WebRequest.Create(webhook);
                request.Method = "POST";
                request.ContentType = "application/json; charset=utf-8";
                request.AllowAutoRedirect = false;
                request.Timeout = 15000;
                request.ReadWriteTimeout = 15000;
                // A direct connection avoids sending the secret to a configured proxy.
                request.Proxy = null;
                byte[] data = Encoding.UTF8.GetBytes(json ?? "");
                request.ContentLength = data.Length;
                using (Stream stream = request.GetRequestStream())
                    stream.Write(data, 0, data.Length);
                using (var response = (HttpWebResponse)request.GetResponse())
                    return ReadAnswer(response);
            }
            catch (WebException ex)
            {
                try
                {
                    using (var response = ex.Response as HttpWebResponse)
                    {
                        if (response != null) return ReadAnswer(response);
                    }
                }
                catch (Exception) { }
                return new HttpAnswer { Status = 0, Body = "" };
            }
            catch (Exception)
            {
                return new HttpAnswer { Status = 0, Body = "" };
            }
        }

        private static HttpAnswer ReadAnswer(HttpWebResponse response)
        {
            var answer = new HttpAnswer { Status = (int)response.StatusCode, Body = "" };
            try
            {
                double seconds;
                if (Double.TryParse(response.Headers["Retry-After"], NumberStyles.Float,
                    CultureInfo.InvariantCulture, out seconds) && ValidDelay(seconds))
                    answer.RetryAfterSeconds = seconds;

                if (answer.Status != 429 || answer.RetryAfterSeconds.HasValue) return answer;
                string body = "";
                using (Stream stream = response.GetResponseStream())
                {
                    if (stream != null)
                    {
                        using (var reader = new StreamReader(stream, Encoding.UTF8))
                        {
                            char[] buffer = new char[4096];
                            int count;
                            var result = new StringBuilder();
                            while (result.Length < 65536 &&
                                   (count = reader.Read(buffer, 0, Math.Min(buffer.Length, 65536 - result.Length))) > 0)
                                result.Append(buffer, 0, count);
                            body = result.ToString();
                        }
                    }
                }
                if (answer.Status == 429 && !answer.RetryAfterSeconds.HasValue)
                {
                    var obj = new JavaScriptSerializer().DeserializeObject(body)
                        as Dictionary<string, object>;
                    object raw;
                    if (obj != null && obj.TryGetValue("retry_after", out raw) &&
                        raw != null && Double.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture),
                            NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) && ValidDelay(seconds))
                        answer.RetryAfterSeconds = seconds;
                }
                // Server-controlled response text may contain secrets, even in altered form.
                // Only status and retry delay are needed by the sender.
            }
            catch (Exception) { }
            return answer;
        }

        private static bool ValidDelay(double seconds)
        {
            return !Double.IsNaN(seconds) && !Double.IsInfinity(seconds) && seconds >= 0;
        }

        private static DateTime After(DateTime now, double seconds)
        {
            if (seconds >= (DateTime.MaxValue - now).TotalSeconds)
                return DateTime.MaxValue;
            return now.AddSeconds(seconds);
        }

        private bool CategoryEnabled(string category)
        {
            if (category == null || Array.IndexOf(DiscordCategories.All, category) < 0 ||
                settings.Categories == null) return false;
            bool enabled;
            return settings.Categories.TryGetValue(category, out enabled) && enabled;
        }

        private void CheckSettings()
        {
            bool changed = !seenSettings || seenEnabled != settings.Enabled ||
                seenMinimum != settings.MinimumSecondsBetween ||
                !String.Equals(seenProtected, settings.ProtectedWebhook, StringComparison.Ordinal);
            var categories = new bool[DiscordCategories.All.Length];
            for (int i = 0; i < categories.Length; i++)
            {
                categories[i] = CategoryEnabled(DiscordCategories.All[i]);
                if (seenCategories == null || seenCategories[i] != categories[i]) changed = true;
            }
            if (changed)
            {
                halted = false;
                lastProblem = "";
                seenSettings = true;
                seenEnabled = settings.Enabled;
                seenMinimum = settings.MinimumSecondsBetween;
                seenProtected = settings.ProtectedWebhook;
                seenCategories = categories;
            }
        }

        public bool Queue(DiscordMessage message, out string whyNot)
        {
            CheckSettings();
            whyNot = "";
            if (disposed) whyNot = "Discord sender is closed";
            else if (!settings.Enabled) whyNot = "Discord is off";
            else if (message == null || String.IsNullOrWhiteSpace(message.Key))
                whyNot = "Message needs a key";
            else if (!CategoryEnabled(message.Category)) whyNot = "Discord category is off";
            else if (keys.Contains(message.Key)) whyNot = "Message already queued";
            else if (pending.Count >= 100) whyNot = "Discord queue is full";
            if (whyNot.Length != 0) return false;

            string json;
            try { json = BuildJson(message); }
            catch (Exception) { whyNot = "Could not build Discord message"; return false; }

            pending.Enqueue(new Pending { Category = message.Category, Json = json,
                Due = DateTime.MinValue });
            keys.Add(message.Key);
            keyOrder.Enqueue(message.Key);
            if (keyOrder.Count > 500) keys.Remove(keyOrder.Dequeue());
            return true;
        }

        public int Work()
        {
            if (disposed) return 0;
            CheckSettings();
            if (!settings.Enabled)
            {
                pending.Clear();
                return 0;
            }
            if (halted) return 0;
            while (pending.Count != 0 && !CategoryEnabled(pending.Peek().Category))
                pending.Dequeue();
            if (pending.Count == 0) return 0;

            DateTime now;
            try { now = utcNow(); }
            catch (Exception) { lastProblem = "Could not read the clock"; return 0; }
            Pending item = pending.Peek();
            if (now < item.Due || now < rateLimitedUntil ||
                (lastAttempt.HasValue && now < After(lastAttempt.Value,
                    Math.Max(0, settings.MinimumSecondsBetween)))) return 0;

            string webhook = DiscordSecrets.Unprotect(settings.ProtectedWebhook);
            if (webhook.Length == 0)
            {
                lastProblem = "Discord webhook is missing or unreadable";
                return 0;
            }

            lastAttempt = now;
            HttpAnswer answer;
            try { answer = post(webhook, item.Json); }
            catch (Exception) { answer = null; }
            int status = answer == null ? 0 : answer.Status;
            DateTime completed;
            try { completed = utcNow(); }
            catch (Exception) { completed = now; }
            if (completed < now) completed = now;
            if (status >= 200 && status <= 299)
            {
                pending.Dequeue();
                lastProblem = "";
                return 1;
            }

            if (status == 429)
            {
                double delay = answer.RetryAfterSeconds.HasValue &&
                    ValidDelay(answer.RetryAfterSeconds.Value) ? answer.RetryAfterSeconds.Value : 5;
                rateLimitedUntil = After(completed, delay);
                item.Due = rateLimitedUntil;
                lastProblem = "Discord rate limit; waiting";
            }
            else if (status == 0 || (status >= 500 && status <= 599))
            {
                if (item.Failures < RetryDelays.Length)
                {
                    item.Due = After(completed, RetryDelays[item.Failures++]);
                    lastProblem = "Discord unavailable; retrying";
                }
                else
                {
                    pending.Dequeue();
                    lastProblem = "Discord message could not be sent";
                }
            }
            else if (status == 401 || status == 403 || status == 404)
            {
                halted = true;
                lastProblem = "Discord did not accept the webhook";
            }
            else
            {
                pending.Dequeue();
                lastProblem = "Discord rejected the message";
            }
            return 0;
        }

        public int Waiting { get { return pending.Count; } }
        public string LastProblem { get { return lastProblem; } }

        public void Dispose()
        {
            disposed = true;
            pending.Clear();
            keys.Clear();
            keyOrder.Clear();
        }
    }
}
