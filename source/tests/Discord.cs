using System;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public static class DiscordTests
    {
        private const string Category = "session_start";

        // This shape is deliberately fictional; the fake post never uses the network.
        private static string FakeWebhook()
        {
            return "https://" + "discord.com" + "/api/webhooks/" + "1" + "/" + "NotARealToken";
        }

        private static void Check(List<string> failures, bool condition, string description)
        {
            if (!condition) failures.Add(description);
        }

        private static void Test(List<string> failures, string name, Action action)
        {
            try { action(); }
            catch (Exception) { failures.Add(name + ": unexpected error"); }
        }

        private sealed class Fixture : IDisposable
        {
            public DateTime Now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            public DiscordSettings Settings;
            public DiscordSender Sender;
            public int Calls;
            public string LastJson;
            public Queue<HttpAnswer> Answers = new Queue<HttpAnswer>();
            public bool Throw;
            public Fixture(string encrypted)
            {
                Settings = DiscordSender.Defaults();
                Settings.Enabled = true;
                Settings.Categories[Category] = true;
                Settings.ProtectedWebhook = encrypted;
                Settings.MinimumSecondsBetween = 0;
                Sender = new DiscordSender(Settings, Post, () => Now);
            }
            private HttpAnswer Post(string webhook, string json)
            {
                Calls++;
                LastJson = json;
                if (Throw) throw new InvalidOperationException(FakeWebhook());
                return Answers.Count == 0 ? new HttpAnswer { Status = 204 } : Answers.Dequeue();
            }
            public bool Queue(string key)
            {
                string why;
                return Sender.Queue(Message(key), out why);
            }
            public void Advance(double seconds) { Now = Now.AddSeconds(seconds); }
            public void Reply(int status, double? delay)
            {
                Answers.Enqueue(new HttpAnswer {
                    Status = status, RetryAfterSeconds = delay, Body = FakeWebhook()
                });
            }
            public void Dispose() { Sender.Dispose(); }
        }

        private static DiscordMessage Message(string key)
        {
            return new DiscordMessage {
                Key = key, Category = Category, Title = "Session started",
                Body = "A fictional player joined.",
                Utc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Fields = new List<DiscordField>()
            };
        }

        private static Dictionary<string, object> Map(object value)
        {
            return (Dictionary<string, object>)value;
        }

        private static IList ArrayOf(object value)
        {
            return (IList)value;
        }

        private static Dictionary<string, object> Decode(string json)
        {
            return Map(new JavaScriptSerializer().DeserializeObject(json));
        }

        private static Dictionary<string, object> Embed(string json)
        {
            return Map(ArrayOf(Decode(json)["embeds"])[0]);
        }

        public static List<string> Run(string tempFolder)
        {
            var failures = new List<string>();
            string address = FakeWebhook();
            string encrypted = "";
            Test(failures, "Default settings", () => {
                DiscordSettings settings = DiscordSender.Defaults();
                Check(failures, !settings.Enabled, "Enabled by default");
                Check(failures, settings.Categories.Count == DiscordCategories.All.Length,
                    "Default categories missing");
                foreach (string category in DiscordCategories.All)
                    Check(failures, settings.Categories.ContainsKey(category) &&
                        !settings.Categories[category], "A category is on by default");
            });

            Test(failures, "Webhook validation", () => {
                string why;
                Check(failures, DiscordSecrets.LooksRight(address, out why) && why == "",
                    "Valid webhook refused");
                Check(failures, DiscordSecrets.LooksRight(address.Replace("discord.com",
                    "discordapp.com"), out why), "Legacy Discord host refused");
                string[] wrong = { "", null, "plain text", address.Replace("https:", "http:"),
                    address.Replace("discord.com", "discord.com.invalid"),
                    address.Replace("discord.com", "discord.com@invalid"),
                    address.Replace("discord.com", "discord.com:444"),
                    address.Replace("/1/", "/x/"), address + "?extra=1", address + "/extra" };
                foreach (string bad in wrong)
                    Check(failures, !DiscordSecrets.LooksRight(bad, out why) &&
                        !String.IsNullOrEmpty(why) && !why.Contains(address), "Invalid webhook accepted");
                Check(failures, DiscordSecrets.Hide(address + " " + address) == "[hidden] [hidden]",
                    "Hide did not remove every webhook");
            });

            Test(failures, "Windows user protection", () => {
                encrypted = DiscordSecrets.Protect(address);
                Check(failures, encrypted.Length != 0 && !encrypted.Contains(address),
                    "Webhook was not protected");
                Check(failures, DiscordSecrets.Unprotect(encrypted) == address,
                    "Protected webhook did not round trip");
                Check(failures, DiscordSecrets.Unprotect("not base64") == "" &&
                    DiscordSecrets.Unprotect(null) == "", "Unreadable webhook was not rejected");
                Check(failures, DiscordSecrets.Protect("not a webhook") == "",
                    "Invalid webhook was protected");
            });

            Test(failures, "Off switches", () => {
                using (var f = new Fixture(encrypted))
                {
                    f.Settings.Enabled = false;
                    Check(failures, !f.Queue("off") && f.Sender.Work() == 0 && f.Calls == 0,
                        "Message sent or accepted while disabled");
                    f.Settings.Enabled = true;
                    f.Settings.Categories[Category] = false;
                    Check(failures, !f.Queue("category-off") && f.Sender.Work() == 0 && f.Calls == 0,
                        "Disabled category sent or queued");
                    f.Settings.Categories[Category] = true;
                    Check(failures, f.Queue("before-off"), "Enabled message refused");
                    f.Settings.Enabled = false;
                    Check(failures, f.Sender.Work() == 0 && f.Calls == 0,
                        "Queued message sent after switching off");
                    f.Settings.Enabled = true;
                    Check(failures, f.Queue("before-category-off"), "Enabled category refused");
                    f.Settings.Categories[Category] = false;
                    Check(failures, f.Sender.Work() == 0 && f.Calls == 0,
                        "Queued message sent after category disabled");
                }
            });

            Test(failures, "JSON limits and mentions", () => {
                DiscordMessage msg = Message("json");
                msg.Title = new string('a', 300);
                msg.Body = new string('b', 4500);
                for (int i = 0; i < 30; i++)
                    msg.Fields.Add(new DiscordField { Name = new string('n', 300),
                        Value = new string('v', 1300), Inline = true });
                string json = DiscordSender.BuildJson(msg);
                var root = Decode(json);
                var embeds = ArrayOf(root["embeds"]);
                Check(failures, embeds.Count == 1, "Expected exactly one embed");
                var embed = Map(embeds[0]);
                string title = (string)embed["title"], body = (string)embed["description"];
                string footer = (string)Map(embed["footer"])["text"];
                Check(failures, title.Length == 256 && title.EndsWith("..."), "Title limit failed");
                Check(failures, body.Length == 4096 && body.EndsWith("..."), "Body limit failed");
                Check(failures, Convert.ToInt32(embed["color"]) == 16759296 &&
                    footer == "Project Gravel Mod Manager", "Embed branding is wrong");
                int total = title.Length + body.Length + footer.Length;
                IList fields = ArrayOf(embed["fields"]);
                Check(failures, fields.Count > 0 && fields.Count <= 25, "Invalid field count");
                foreach (object item in fields)
                {
                    var field = Map(item);
                    string name = (string)field["name"], value = (string)field["value"];
                    total += name.Length + value.Length;
                    Check(failures, name.Length <= 256 && value.Length <= 1024 &&
                        name.Length > 0 && value.Length > 0 &&
                        name.EndsWith("...") && value.EndsWith("..."),
                        "Field length or truncation is wrong");
                }
                Check(failures, total <= 6000, "Embed exceeds total text limit");

                msg = Message("fields");
                for (int i = 0; i < 30; i++)
                    msg.Fields.Add(new DiscordField { Name = "Name", Value = "@everyone" });
                var many = Embed(DiscordSender.BuildJson(msg));
                Check(failures, ArrayOf(many["fields"]).Count == 25, "25-field limit failed");

                msg.Title = "@everyone *_~`|>";
                msg.Body = address + " " + address;
                msg.Fields.Clear();
                msg.Fields.Add(new DiscordField { Name = "@everyone", Value = "*name*" });
                root = Decode(DiscordSender.BuildJson(msg));
                embed = Map(ArrayOf(root["embeds"])[0]);
                Check(failures, ArrayOf(Map(root["allowed_mentions"])["parse"]).Count == 0,
                    "Allowed mentions are not empty");
                Check(failures, (string)embed["title"] == "@everyone \\*\\_\\~\\`\\|\\>",
                    "Title Markdown was not escaped");
                Check(failures, !DiscordSender.BuildJson(msg).Contains("NotARealToken"), "Webhook text is in the message");
                Check(failures, (string)embed["description"] == "[hidden] [hidden]",
                    "Webhook leaked in embed");
                var player = Map(ArrayOf(embed["fields"])[0]);
                Check(failures, (string)player["name"] == "@everyone" &&
                    (string)player["value"] == "\\*name\\*", "Player text handling failed");
            });

            Test(failures, "Success, deduplication and spacing", () => {
                using (var f = new Fixture(encrypted))
                {
                    f.Settings.MinimumSecondsBetween = 3;
                    Check(failures, f.Queue("one") && !f.Queue("one") && f.Queue("two"),
                        "Duplicate key not refused");
                    Check(failures, f.Sender.Work() == 1 && f.Calls == 1 &&
                        f.Sender.Waiting == 1, "First success did not send exactly one");
                    Check(failures, !f.Queue("one"), "Sent key accepted again");
                    Check(failures, f.Sender.Work() == 0 && f.Calls == 1, "Spacing not enforced");
                    f.Advance(2);
                    Check(failures, f.Sender.Work() == 0 && f.Calls == 1, "Spacing ended early");
                    f.Advance(1);
                    Check(failures, f.Sender.Work() == 1 && f.Calls == 2 &&
                        f.Sender.Waiting == 0, "Second send failed after spacing");
                }
            });

            Test(failures, "Rate limit with and without delay", () => {
                foreach (double? delay in new double?[] { 2.5, null })
                {
                    using (var f = new Fixture(encrypted))
                    {
                        f.Reply(429, delay);
                        Check(failures, f.Queue("rate") && f.Sender.Work() == 0 &&
                            f.Calls == 1 && f.Sender.Waiting == 1, "429 did not retain message");
                        double expected = delay ?? 5;
                        f.Advance(expected - 0.25);
                        Check(failures, f.Sender.Work() == 0 && f.Calls == 1, "429 retried too soon");
                        f.Advance(0.25);
                        Check(failures, f.Sender.Work() == 1 && f.Calls == 2,
                            "429 did not retry at requested time");
                    }
                }
            });

            Test(failures, "Server retry schedule and give-up", () => {
                using (var f = new Fixture(encrypted))
                {
                    for (int i = 0; i < 5; i++) f.Reply(500, null);
                    Check(failures, f.Queue("fail") && f.Queue("next"), "Retry setup failed");
                    Check(failures, f.Sender.Work() == 0 && f.Calls == 1, "Initial 500 handling failed");
                    int[] delays = { 5, 15, 60, 300 };
                    for (int i = 0; i < delays.Length; i++)
                    {
                        f.Advance(delays[i] - 1);
                        Check(failures, f.Sender.Work() == 0 && f.Calls == i + 1,
                            "500 retried too early at wait " + delays[i]);
                        f.Advance(1);
                        Check(failures, f.Sender.Work() == 0 && f.Calls == i + 2,
                            "500 retry missing at wait " + delays[i]);
                    }
                    Check(failures, f.Sender.Waiting == 1 && f.Calls == 5,
                        "Failed message not dropped after four retries");
                    Check(failures, !f.Sender.LastProblem.Contains(address), "Webhook leaked after 500");
                    Check(failures, f.Sender.Work() == 1 && f.Sender.Waiting == 0,
                        "Next message did not send after give-up");
                }
            });

            Test(failures, "Connection failures and exceptions", () => {
                using (var f = new Fixture(encrypted))
                {
                    f.Throw = true;
                    Check(failures, f.Queue("connection") && f.Sender.Work() == 0 &&
                        f.Calls == 1, "Post exception was not handled");
                    Check(failures, !f.Sender.LastProblem.Contains(address),
                        "Webhook leaked in exception problem");
                    f.Throw = false;
                    f.Advance(4);
                    Check(failures, f.Sender.Work() == 0 && f.Calls == 1,
                        "Connection retried too soon");
                    f.Advance(1);
                    Check(failures, f.Sender.Work() == 1 && f.Calls == 2, "Connection retry failed");
                }
            });

            Test(failures, "Rejected webhook and settings change", () => {
                foreach (int status in new int[] { 401, 403, 404 })
                {
                    using (var f = new Fixture(encrypted))
                    {
                        f.Reply(status, null);
                        Check(failures, f.Queue("blocked") && f.Queue("next") &&
                            f.Sender.Work() == 0 && f.Calls == 1, "Webhook rejection setup failed");
                        Check(failures, f.Sender.LastProblem == "Discord did not accept the webhook",
                            "Webhook rejection problem is wrong");
                        f.Advance(1000);
                        Check(failures, f.Sender.Work() == 0 && f.Calls == 1,
                            "Sender did not stop after webhook rejection");
                        f.Settings.MinimumSecondsBetween = 1;
                        Check(failures, f.Sender.Work() == 1 && f.Calls == 2,
                            "Sender did not resume after settings changed");
                    }
                }
            });

            Test(failures, "Other client error", () => {
                using (var f = new Fixture(encrypted))
                {
                    f.Reply(400, null);
                    Check(failures, f.Queue("bad") && f.Queue("good"), "Client error setup failed");
                    Check(failures, f.Sender.Work() == 0 && f.Sender.Waiting == 1 &&
                        f.Calls == 1, "400 did not drop message");
                    Check(failures, f.Sender.Work() == 1 && f.Calls == 2,
                        "400 stopped unrelated messages");
                }
            });

            Test(failures, "Queue capacity and key history", () => {
                using (var f = new Fixture(encrypted))
                {
                    for (int i = 0; i < 100; i++)
                        Check(failures, f.Queue("capacity" + i), "Queue rejected an allowed message");
                    Check(failures, f.Sender.Waiting == 100 && !f.Queue("capacity100"),
                        "Queue exceeded 100 messages");
                    for (int i = 0; i < 100; i++) f.Sender.Work();
                    for (int i = 100; i < 500; i++)
                    {
                        Check(failures, f.Queue("capacity" + i), "History setup queue failed");
                        f.Sender.Work();
                    }
                    Check(failures, !f.Queue("capacity0"), "Oldest of 500 keys forgotten too soon");
                    Check(failures, f.Queue("capacity500") && f.Sender.Work() == 1,
                        "501st unique key failed");
                    Check(failures, f.Queue("capacity0"), "Key older than 500 not forgotten");
                }
            });

            return failures;
        }
    }
}
