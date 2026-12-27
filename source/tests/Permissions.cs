using System;
using System.Collections.Generic;

namespace ProjectGravel
{
    public static class PermissionsTests
    {
        public static List<string> Run(string tempFolder)
        {
            List<string> failures = new List<string>();
            DateTime now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

            Check(failures, "Default groups and permissions", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                string[] ids = { "host", "administrator", "moderator", "legendary_operator", "trusted_operator", "operator", "guest", "restricted" };
                if (book.Groups.Count != ids.Length || book.DefaultGroupId != "guest") return false;
                for (int i = 0; i < ids.Length; i++)
                    if (book.Groups[i].Id != ids[i] || !book.Groups[i].BuiltIn || (i > 0 && book.Groups[i - 1].Priority <= book.Groups[i].Priority)) return false;
                PlayerRecord player = book.GetOrAddPlayer("p", "Player");
                foreach (string action in PermissionActions.All)
                {
                    bool allowed = action == "spawn" || action == "spawn_modded" || action == "use_q" || action == "return_own";
                    if (Decide(book, action, now).Allowed != allowed) return false;
                }
                player.GroupId = "restricted";
                foreach (string action in PermissionActions.All) if (Decide(book, action, now).Allowed) return false;
                player.GroupId = "host";
                foreach (string action in PermissionActions.All) if (!Decide(book, action, now).Allowed) return false;
                return true;
            });

            Check(failures, "Host bypasses all restrictions and rules", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                PlayerRecord player = book.GetOrAddPlayer("p", "Player");
                player.GroupId = "restricted";
                player.Rules.Actions["spawn"] = Effect.Deny;
                book.Restrict("p", "", "Test", now, null, false, false);
                return Matches(book.Decide("p", true, false, "spawn", "v", "c", true, now), true, "host");
            });

            Check(failures, "Restriction overrides player and group allow", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                book.GetOrAddPlayer("p", "Player").Rules.Actions["spawn"] = Effect.Allow;
                book.Restrict("p", "spawn", "Test", now, null, false, false);
                return Matches(Decide(book, "spawn", now), false, "restriction") && Matches(Decide(book, "return_own", now), true, "group");
            });

            Check(failures, "Player allow overrides group deny", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                book.GetOrAddPlayer("p", "Player").Rules.Actions["recover"] = Effect.Allow;
                return Matches(Decide(book, "recover", now), true, "player");
            });

            Check(failures, "Player deny overrides group allow", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                book.GetOrAddPlayer("p", "Player").Rules.Actions["spawn"] = Effect.Deny;
                return Matches(Decide(book, "spawn", now), false, "player");
            });

            Check(failures, "Group allows or denies without personal rules", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                return Matches(Decide(book, "spawn", now), true, "group") && Matches(Decide(book, "recover", now), false, "group");
            });

            Check(failures, "Nothing allows this fallback", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                book.GetOrAddPlayer("p", "Player").GroupId = book.AddGroup("Blank", "", 1).Id;
                Decision result = Decide(book, "spawn", now);
                return Matches(result, false, "default") && result.Reason == "Nothing allows this";
            });

            Check(failures, "NotSet falls through to the group", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                book.GetOrAddPlayer("p", "Player").Rules.Actions["spawn"] = Effect.NotSet;
                return Matches(Decide(book, "spawn", now), true, "group");
            });

            Check(failures, "Action deny beats matching vehicle and category allows", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                RuleSet rules = book.GetOrAddPlayer("p", "Player").Rules;
                rules.AllowVehicles.Add("v"); rules.AllowCategories.Add("c"); rules.Actions["spawn"] = Effect.Deny;
                return Matches(Decide(book, "spawn", now), false, "player");
            });

            Check(failures, "Vehicle and category denies beat allow; case is ignored", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                RuleSet rules = book.GetOrAddPlayer("p", "Player").Rules;
                rules.Actions["spawn"] = Effect.Allow;
                rules.AllowVehicles.Add("V"); rules.AllowCategories.Add("C");
                if (!Matches(Decide(book, "spawn", now), true, "player")) return false;
                rules.DenyVehicles.Add("V");
                if (!Matches(Decide(book, "spawn", now), false, "player")) return false;
                rules.DenyVehicles.Clear(); rules.DenyCategories.Add("C");
                return Matches(Decide(book, "spawn", now), false, "player");
            });

            Check(failures, "Either allow list can match; unmatched vehicles are denied", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                RuleSet rules = book.GetOrAddPlayer("p", "Player").Rules;
                rules.AllowVehicles.Add("other"); rules.AllowCategories.Add("C");
                if (!Matches(Decide(book, "spawn", now), true, "player")) return false;
                rules.AllowCategories.Clear(); rules.Actions["spawn"] = Effect.Allow;
                return Matches(Decide(book, "spawn", now), false, "player") && Matches(Decide(book, "return_own", now), true, "group");
            });

            Check(failures, "Modded spawn and Q require spawn_modded too", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                RuleSet rules = book.GetOrAddPlayer("p", "Player").Rules;
                rules.Actions["spawn_modded"] = Effect.Deny;
                foreach (string action in new[] { "spawn", "use_q" })
                {
                    if (!Matches(book.Decide("p", false, true, action, "v", "c", true, now), false, "player")) return false;
                    if (!Decide(book, action, now).Allowed) return false;
                }
                rules.Actions["spawn_modded"] = Effect.Allow;
                if (!book.Decide("p", false, true, "spawn", "v", "c", true, now).Allowed) return false;
                book.Restrict("p", "spawn_modded", "Test", now, null, false, false);
                return Matches(book.Decide("p", false, true, "use_q", "v", "c", true, now), false, "restriction");
            });

            Check(failures, "Unconfirmed Administrator uses Guest and cannot gain personal permissions", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                PlayerRecord player = book.GetOrAddPlayer("p", "Player");
                player.GroupId = "administrator";
                PermissionGroup group = book.Groups.Find(g => g.Id == "administrator");
                group.Rules.Actions["recover"] = Effect.Allow;
                player.Rules.Actions["recover"] = Effect.Allow;
                Decision result = book.Decide("p", false, false, "recover", "v", "c", false, now);
                if (result.Allowed || result.Reason.IndexOf("not confirmed", StringComparison.OrdinalIgnoreCase) < 0 || book.GetEffective("p", false, false).GroupId != "guest") return false;
                if (!Decide(book, "recover", now).Allowed) return false;
                group.Rules.Actions["spawn"] = Effect.Deny;
                if (!Matches(book.Decide("p", false, false, "spawn", "v", "c", false, now), false, "group")) return false;
                player.Rules.Actions["use_q"] = Effect.Deny;
                if (!Matches(book.Decide("p", false, false, "use_q", "v", "c", false, now), false, "player")) return false;
                book.Restrict("p", "return_own", "Test", now, null, false, false);
                return Matches(book.Decide("p", false, false, "return_own", "v", "c", false, now), false, "restriction");
            });

            Check(failures, "Timed restriction before, at and after expiry", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                book.Restrict("p", "", "Test", now, TimeSpan.FromSeconds(10), false, false);
                if (!Decide(book, "spawn", now.AddSeconds(-1)).Allowed) return false;
                if (!Matches(Decide(book, "spawn", now.AddSeconds(9)), false, "restriction")) return false;
                if (!Decide(book, "spawn", now.AddSeconds(10)).Allowed || !Decide(book, "spawn", now.AddSeconds(11)).Allowed) return false;
                return book.RemoveExpired(now.AddSeconds(11)) == 1 && book.Restrictions.Count == 0;
            });

            Check(failures, "Disconnect lifts only matching disconnect restrictions", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                book.Restrict("p", "spawn", "Test", now, null, true, false);
                book.Restrict("p", "use_q", "Test", now, null, false, false);
                book.Restrict("other", "spawn", "Test", now, null, true, false);
                if (Decide(book, "spawn", now).Allowed) return false;
                book.PlayerDisconnected("p");
                return Decide(book, "spawn", now).Allowed && !Decide(book, "use_q", now).Allowed && book.Restrictions.Count == 2;
            });

            Check(failures, "Session ends lift session restrictions", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                book.Restrict("p", "spawn", "Test", now, null, false, true);
                book.Restrict("p", "use_q", "Test", now, null, false, false);
                if (Decide(book, "spawn", now).Allowed) return false;
                book.SessionEnded();
                return Decide(book, "spawn", now).Allowed && !Decide(book, "use_q", now).Allowed;
            });

            Check(failures, "Lift restriction by id", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                Restriction restriction = book.Restrict("p", "spawn", "Test", now, null, false, false);
                return book.LiftRestriction(restriction.Id) && !book.LiftRestriction(restriction.Id) && Decide(book, "spawn", now).Allowed;
            });

            Check(failures, "Deleting a group moves players and protects built-ins and default", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                PermissionGroup group = book.AddGroup("Custom", "", 1);
                PlayerRecord player = book.GetOrAddPlayer("p", "Player");
                player.GroupId = group.Id;
                PermissionGroup fallback = book.AddGroup("Fallback", "", 2);
                book.DefaultGroupId = fallback.Id;
                return !book.DeleteGroup("guest") && !book.DeleteGroup(fallback.Id) && book.DeleteGroup(group.Id) && player.GroupId == fallback.Id && !book.DeleteGroup(group.Id);
            });

            Check(failures, "Duplicate group has independent rules and a new id", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                PermissionGroup original = book.Groups.Find(g => g.Id == "guest");
                original.Rules.AllowVehicles.Add("v");
                PermissionGroup copy = book.DuplicateGroup("guest", "Copy");
                if (copy == null || copy.Id == original.Id || copy.BuiltIn || copy.Name != "Copy" || copy.Rules.AllowVehicles.Count != 1) return false;
                copy.Rules.AllowVehicles.Clear(); copy.Rules.Actions["spawn"] = Effect.Deny;
                return original.Rules.AllowVehicles.Count == 1 && original.Rules.Actions["spawn"] == Effect.Allow && book.DuplicateGroup("missing", "Copy") == null;
            });

            Check(failures, "Effective settings merge and constrain unconfirmed players", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                PermissionGroup group = book.Groups.Find(g => g.Id == "guest");
                group.Rules.MaxVehicles = 3; group.Rules.CooldownSeconds = 5; group.Rules.QVehicle = "v";
                PlayerRecord player = book.GetOrAddPlayer("p", "Player");
                player.Rules.MaxVehicles = 10; player.Rules.CooldownSeconds = 1; player.Rules.QVehicle = "other";
                EffectiveRules confirmed = book.GetEffective("p", false, true);
                EffectiveRules unconfirmed = book.GetEffective("p", false, false);
                EffectiveRules host = book.GetEffective("p", true, false);
                return confirmed.MaxVehicles == 10 && confirmed.CooldownSeconds == 1 && confirmed.QVehicle == "other" && unconfirmed.MaxVehicles == 3 && unconfirmed.CooldownSeconds == 5 && unconfirmed.QVehicle == "v" && host.GroupId == "host" && !host.MaxVehicles.HasValue;
            });

            Check(failures, "JSON round trip preserves groups, players, rules and restrictions", delegate
            {
                PermissionBook book = PermissionBook.CreateDefault();
                PermissionGroup group = book.AddGroup("Custom", "#123456", 12);
                group.Rules.Actions["spawn"] = Effect.Allow;
                group.Rules.AllowVehicles.Add("V"); group.Rules.MaxVehicles = 3;
                PlayerRecord player = book.GetOrAddPlayer("p", "Player"); player.GroupId = group.Id; player.Note = "Note";
                player.Rules.QVehicle = "V";
                Restriction restriction = book.Restrict("p", "use_q", "Test", now, TimeSpan.FromMinutes(2), true, false);
                PermissionBook restored = PermissionBook.FromJson(book.ToJson());
                PermissionGroup restoredGroup = restored.Groups.Find(g => g.Id == group.Id);
                if (restoredGroup == null || restoredGroup.Colour != group.Colour || restoredGroup.Rules.MaxVehicles != 3 || restored.Players.Count != 1 || restored.Players[0].Note != "Note" || restored.Restrictions.Count != 1) return false;
                Restriction restoredRestriction = restored.Restrictions[0];
                return restoredRestriction.Id == restriction.Id && restoredRestriction.FromUtc == now && restoredRestriction.UntilUtc == restriction.UntilUtc && restoredRestriction.UntilDisconnect && restored.GetEffective("p", false, true).QVehicle == "V" && Decide(restored, "spawn", now).Allowed && !Decide(restored, "use_q", now).Allowed;
            });

            Check(failures, "Damaged JSON returns fresh defaults", delegate
            {
                foreach (string json in new[] { null, "", "{broken", "null", "{}", "[]", "{\"Groups\":null,\"Players\":[],\"Restrictions\":[],\"DefaultGroupId\":\"guest\"}" })
                {
                    PermissionBook book = PermissionBook.FromJson(json);
                    if (book.Groups.Count != 8 || book.Players.Count != 0 || book.Restrictions.Count != 0 || book.DefaultGroupId != "guest") return false;
                }
                return true;
            });

            return failures;
        }

        private static Decision Decide(PermissionBook book, string action, DateTime now)
        {
            return book.Decide("p", false, true, action, "v", "c", false, now);
        }

        private static bool Matches(Decision result, bool allowed, string source)
        {
            return result != null && result.Allowed == allowed && result.Source == source && !String.IsNullOrWhiteSpace(result.Reason);
        }

        private static void Check(List<string> failures, string name, Func<bool> check)
        {
            try { if (!check()) failures.Add(name + " failed"); }
            catch (Exception exception) { failures.Add(name + " failed: " + exception.GetType().Name); }
        }
    }
}
