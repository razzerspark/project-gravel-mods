using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public enum Effect { NotSet, Allow, Deny }

    public class RuleSet
    {
        public Dictionary<string, Effect> Actions = new Dictionary<string, Effect>(StringComparer.Ordinal);
        public List<string> AllowVehicles = new List<string>();
        public List<string> DenyVehicles = new List<string>();
        public List<string> AllowCategories = new List<string>();
        public List<string> DenyCategories = new List<string>();
        public int? MaxVehicles, CooldownSeconds;
        public string QVehicle = "";
        public bool? InZones;                             // zones do not count for them. Not an action: an older app would take the whole list for damaged
    }

    public class PermissionGroup { public string Id, Name, Colour; public int Priority; public bool BuiltIn; public RuleSet Rules = new RuleSet(); }
    public class PlayerRecord { public string Key, Name, GroupId, Note; public DateTime? Seen; public bool OwnList; public RuleSet Rules = new RuleSet(); }
    public class Restriction { public string Id, PlayerKey, Action, Reason, Run; public DateTime FromUtc; public DateTime? UntilUtc; public bool UntilDisconnect, UntilSessionEnds; }
    public class Decision { public bool Allowed; public string Reason, Source; }
    public class EffectiveRules { public int? MaxVehicles, CooldownSeconds; public string QVehicle, GroupId; }

    public static class PermissionActions
    {
        public static readonly string[] All = { "spawn", "spawn_modded", "use_q", "recover", "return_own", "return_others", "in_lockdown", "no_limits" };
    }

    public class PermissionBook
    {
        public List<PermissionGroup> Groups = new List<PermissionGroup>();
        public List<PlayerRecord> Players = new List<PlayerRecord>();
        public List<Restriction> Restrictions = new List<Restriction>();
        public string DefaultGroupId = "guest";

        private static readonly string[] BuiltInIds = { "host", "administrator", "moderator", "legendary_operator", "trusted_operator", "operator", "guest", "restricted" };

        public static PermissionBook CreateDefault()
        {
            string[] names = { "Host", "Administrator", "Moderator", "Legendary Operator", "Trusted Operator", "Operator", "Guest", "Restricted" };
            string[] colours = { "#FFCB02", "#EF4444", "#F97316", "#A855F7", "#3B82F6", "#22C55E", "#9CA3AF", "#6B7280" };
            PermissionBook book = new PermissionBook();
            for (int i = 0; i < BuiltInIds.Length; i++)
            {
                PermissionGroup group = new PermissionGroup { Id = BuiltInIds[i], Name = names[i], Colour = colours[i], Priority = (8 - i) * 10, BuiltIn = true };
                foreach (string action in PermissionActions.All)
                {
                    bool guestAllows = action == "spawn" || action == "spawn_modded" || action == "use_q" || action == "return_own";
                    group.Rules.Actions[action] = i == 0 || (i < 7 && guestAllows) ? Effect.Allow : Effect.Deny;
                }
                book.Groups.Add(group);
            }
            return book;
        }

        public static PermissionBook FromJson(string json) { return Read(json) ?? CreateDefault(); }

        public static PermissionBook Read(string json)      // null: damaged or not ours
        {
            try
            {
                if (String.IsNullOrWhiteSpace(json)) return null;
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = Int32.MaxValue;
                Dictionary<string, object> root = serializer.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null || !root.ContainsKey("Groups") || !root.ContainsKey("Players") || !root.ContainsKey("Restrictions") || !root.ContainsKey("DefaultGroupId")) return null;
                PermissionBook book = serializer.Deserialize<PermissionBook>(json);
                if (book == null || !book.IsValid()) return null;
                return book;
            }
            catch (Exception) { return null; }
        }

        public string ToJson()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = Int32.MaxValue;
            return serializer.Serialize(this);
        }

        private bool IsValid()
        {
            if (Groups == null || Players == null || Restrictions == null || String.IsNullOrEmpty(DefaultGroupId)) return false;
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (PermissionGroup group in Groups)
            {
                if (group == null || String.IsNullOrEmpty(group.Id) || !ids.Add(group.Id) || !ValidRules(group.Rules)) return false;
                if (Array.IndexOf(BuiltInIds, group.Id) >= 0 && !group.BuiltIn) return false;
            }
            foreach (string id in BuiltInIds) if (!ids.Contains(id)) return false;
            if (!ids.Contains(DefaultGroupId)) return false;
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (PlayerRecord player in Players)
            {
                if (player == null || String.IsNullOrEmpty(player.Key) || !keys.Add(player.Key) || !ids.Contains(player.GroupId) || !ValidRules(player.Rules)) return false;
            }
            ids.Clear();
            foreach (Restriction restriction in Restrictions)
            {
                if (restriction == null || String.IsNullOrEmpty(restriction.Id) || !ids.Add(restriction.Id) || String.IsNullOrEmpty(restriction.PlayerKey) || restriction.Action == null || (restriction.Action != "" && !KnownAction(restriction.Action))) return false;
                if (restriction.UntilUtc.HasValue && restriction.UntilUtc.Value < restriction.FromUtc) return false;
            }
            return true;
        }

        private static bool ValidRules(RuleSet rules)
        {
            if (rules == null || rules.Actions == null || rules.AllowVehicles == null || rules.DenyVehicles == null || rules.AllowCategories == null || rules.DenyCategories == null) return false;
            foreach (KeyValuePair<string, Effect> pair in rules.Actions)
                if (!KnownAction(pair.Key) || !Enum.IsDefined(typeof(Effect), pair.Value)) return false;
            if (rules.MaxVehicles < 0 || rules.CooldownSeconds < 0) return false;
            if (rules.QVehicle == null) rules.QVehicle = "";
            return true;
        }

        private static bool KnownAction(string action)
        {
            return Array.IndexOf(PermissionActions.All, action) >= 0;
        }

        private PermissionGroup FindGroup(string id)
        {
            return Groups.Find(g => g.Id == id);
        }

        private PlayerRecord FindPlayer(string key)
        {
            return Players.Find(p => p.Key == key);
        }

        public PermissionGroup AddGroup(string name, string colour, int priority)
        {
            PermissionGroup group = new PermissionGroup { Id = Guid.NewGuid().ToString("N"), Name = name ?? "", Colour = colour ?? "", Priority = priority, BuiltIn = false };
            Groups.Add(group);
            return group;
        }

        public PermissionGroup DuplicateGroup(string groupId, string newName)
        {
            PermissionGroup original = FindGroup(groupId);
            if (original == null) return null;
            PermissionGroup copy = AddGroup(newName, original.Colour, original.Priority);
            RuleSet rules = original.Rules;
            copy.Rules = new RuleSet
            {
                Actions = new Dictionary<string, Effect>(rules.Actions, StringComparer.Ordinal),
                AllowVehicles = new List<string>(rules.AllowVehicles), DenyVehicles = new List<string>(rules.DenyVehicles),
                AllowCategories = new List<string>(rules.AllowCategories), DenyCategories = new List<string>(rules.DenyCategories),
                MaxVehicles = rules.MaxVehicles, CooldownSeconds = rules.CooldownSeconds, QVehicle = rules.QVehicle, InZones = rules.InZones ?? groupId == "trusted_operator"
            };
            return copy;
        }

        public bool DeleteGroup(string groupId)
        {
            PermissionGroup group = FindGroup(groupId);
            if (group == null || group.BuiltIn || groupId == DefaultGroupId || Array.IndexOf(BuiltInIds, groupId) >= 0) return false;
            foreach (PlayerRecord player in Players)
                if (player.GroupId == groupId) player.GroupId = DefaultGroupId;
            return Groups.Remove(group);
        }

        public PlayerRecord GetOrAddPlayer(string playerKey, string displayName)
        {
            if (String.IsNullOrEmpty(playerKey)) throw new ArgumentException("Player key is required.", "playerKey");
            PlayerRecord player = FindPlayer(playerKey);
            if (player == null)
            {
                player = new PlayerRecord { Key = playerKey, Name = displayName ?? "", GroupId = DefaultGroupId, Note = "" };
                Players.Add(player);
            }
            else if (displayName != null) player.Name = displayName;
            return player;
        }

        public Restriction Restrict(string playerKey, string action, string reason, DateTime nowUtc, TimeSpan? length, bool untilDisconnect, bool untilSessionEnds)
        {
            if (String.IsNullOrEmpty(playerKey)) throw new ArgumentException("Player key is required.", "playerKey");
            action = action ?? "";
            if (action != "" && !KnownAction(action)) throw new ArgumentException("Unknown action.", "action");
            if (length.HasValue && length.Value < TimeSpan.Zero) throw new ArgumentOutOfRangeException("length");
            Restriction restriction = new Restriction { Id = Guid.NewGuid().ToString("N"), PlayerKey = playerKey, Action = action, Reason = reason ?? "", FromUtc = nowUtc, UntilUtc = length.HasValue ? (DateTime?)nowUtc.Add(length.Value) : null, UntilDisconnect = untilDisconnect, UntilSessionEnds = untilSessionEnds };
            Restrictions.Add(restriction);
            return restriction;
        }

        public bool LiftRestriction(string restrictionId)
        {
            return Restrictions.RemoveAll(r => r.Id == restrictionId) > 0;
        }

        public void PlayerDisconnected(string playerKey)
        {
            Restrictions.RemoveAll(r => r.PlayerKey == playerKey && r.UntilDisconnect);
        }

        public void SessionEnded()
        {
            Restrictions.RemoveAll(r => r.UntilSessionEnds || r.UntilDisconnect);
        }

        public int RemoveExpired(DateTime nowUtc)
        {
            return Restrictions.RemoveAll(r => r.UntilUtc.HasValue && r.UntilUtc.Value <= nowUtc);
        }

        private static bool ContainsIgnoreCase(List<string> list, string value)
        {
            return !String.IsNullOrEmpty(value) && list.Exists(item => String.Equals(item, value, StringComparison.OrdinalIgnoreCase));
        }

        private static Decision Result(bool allowed, string reason, string source)
        {
            return new Decision { Allowed = allowed, Reason = reason, Source = source };
        }

        private static Decision Evaluate(RuleSet rules, string action, string vehicleId, string category, string source)
        {
            if (rules == null) return null;
            string who = source == "player" ? "Player rules" : "Group rules";
            Effect effect;
            rules.Actions.TryGetValue(action, out effect);
            if (effect == Effect.Deny) return Result(false, who + " block this action", source);
            if (action == "spawn" || action == "spawn_modded" || action == "use_q")
            {
                if (ContainsIgnoreCase(rules.DenyVehicles, vehicleId)) return Result(false, who + " block this vehicle", source);
                if (ContainsIgnoreCase(rules.DenyCategories, category)) return Result(false, who + " block this category", source);
                bool listed = ContainsIgnoreCase(rules.AllowVehicles, vehicleId) || ContainsIgnoreCase(rules.AllowCategories, category);
                if ((rules.AllowVehicles.Count > 0 || rules.AllowCategories.Count > 0) && !listed) return Result(false, who + " do not list this vehicle", source);
                if (listed) return Result(true, who + " allow this vehicle", source);
            }
            return effect == Effect.Allow ? Result(true, who + " allow this action", source) : null;
        }

        private PermissionGroup AssignedGroup(PlayerRecord player)
        {
            return (player == null ? null : FindGroup(player.GroupId)) ?? FindGroup(DefaultGroupId);
        }

        private bool IsDowngraded(PermissionGroup assigned, bool confirmed)
        {
            PermissionGroup fallback = FindGroup(DefaultGroupId);
            return !confirmed && assigned != null && fallback != null && assigned.Priority > fallback.Priority;
        }

        private static string RestrictionReason(Restriction restriction, DateTime nowUtc)
        {
            string reason = "Blocked by the host";
            if (restriction.UntilUtc.HasValue)
            {
                double seconds = (restriction.UntilUtc.Value - nowUtc).TotalSeconds;
                if (seconds <= 60) reason += " for " + Math.Ceiling(seconds).ToString(CultureInfo.InvariantCulture) + (seconds <= 1 ? " more second" : " more seconds");
                else reason += " for " + Math.Ceiling(seconds / 60).ToString(CultureInfo.InvariantCulture) + " more minutes";
            }
            else if (restriction.UntilDisconnect) reason += " until you disconnect";
            else if (restriction.UntilSessionEnds) reason += " until the session ends";
            if (!String.IsNullOrWhiteSpace(restriction.Reason)) reason += ": " + restriction.Reason;
            return reason;
        }

        private Decision DecideOne(string key, bool confirmed, string action, string vehicleId, string category, DateTime nowUtc)
        {
            foreach (Restriction restriction in Restrictions)
                if (restriction.PlayerKey == key && (restriction.Action == "" || restriction.Action == action) && restriction.FromUtc <= nowUtc && (!restriction.UntilUtc.HasValue || nowUtc < restriction.UntilUtc.Value))
                    return Result(false, RestrictionReason(restriction, nowUtc), "restriction");
            if (!KnownAction(action)) return Result(false, "Nothing allows this", "default");
            PlayerRecord player = FindPlayer(key);
            PermissionGroup assigned = AssignedGroup(player);
            bool downgraded = IsDowngraded(assigned, confirmed);
            Decision own = Evaluate(player == null ? null : player.Rules, action, vehicleId, category, "player");
            if (own != null && (!own.Allowed || confirmed)) return own;
            if (downgraded)
            {
                Decision original = Evaluate(assigned.Rules, action, vehicleId, category, "group");
                if (original != null && !original.Allowed) return original;
            }
            PermissionGroup group = downgraded ? FindGroup(DefaultGroupId) : assigned;
            Decision result = Evaluate(group == null ? null : group.Rules, action, vehicleId, category, "group");
            return result ?? Result(false, "Nothing allows this", "default");
        }

        public Decision Decide(string playerKey, bool isHost, bool confirmedThisSession, string action, string vehicleId, string category, bool isModded, DateTime nowUtc)
        {
            if (isHost) return Result(true, "Host is always allowed", "host");
            Decision result = DecideOne(playerKey, confirmedThisSession, action, vehicleId, category, nowUtc);
            if (result.Allowed && isModded && (action == "spawn" || action == "use_q"))
            {
                Decision modded = DecideOne(playerKey, confirmedThisSession, "spawn_modded", vehicleId, category, nowUtc);
                if (!modded.Allowed) { modded.Reason = "Modded vehicles: " + modded.Reason; result = modded; }
            }
            if (IsDowngraded(AssignedGroup(FindPlayer(playerKey)), confirmedThisSession))
                result.Reason += "; the host has not confirmed you yet";
            else if (!confirmedThisSession && result.Source != "restriction")
            {
                PlayerRecord player = FindPlayer(playerKey);
                Decision own = Evaluate(player == null || !KnownAction(action) ? null : player.Rules, action, vehicleId, category, "player");
                if (own != null && own.Allowed) result.Reason += "; the host has not confirmed you yet";
            }
            return result;
        }

        private static int? Stricter(int? first, int? second, bool lower)
        {
            if (!first.HasValue) return second;
            if (!second.HasValue) return first;
            return lower ? Math.Min(first.Value, second.Value) : Math.Max(first.Value, second.Value);
        }

        public EffectiveRules GetEffective(string playerKey, bool isHost, bool confirmedThisSession)
        {
            if (isHost) return new EffectiveRules { GroupId = "host", QVehicle = "" };
            PlayerRecord player = FindPlayer(playerKey);
            PermissionGroup assigned = AssignedGroup(player);
            bool downgraded = IsDowngraded(assigned, confirmedThisSession);
            PermissionGroup group = downgraded ? FindGroup(DefaultGroupId) : assigned;
            RuleSet basis = group == null ? new RuleSet() : group.Rules;
            RuleSet own = player == null ? new RuleSet() : player.Rules;
            EffectiveRules effective = new EffectiveRules { GroupId = group == null ? DefaultGroupId : group.Id, MaxVehicles = basis.MaxVehicles, CooldownSeconds = basis.CooldownSeconds, QVehicle = basis.QVehicle ?? "" };
            if (confirmedThisSession)
            {
                effective.MaxVehicles = own.MaxVehicles ?? effective.MaxVehicles;
                effective.CooldownSeconds = own.CooldownSeconds ?? effective.CooldownSeconds;
                if (!String.IsNullOrEmpty(own.QVehicle)) effective.QVehicle = own.QVehicle;
            }
            else
            {
                effective.MaxVehicles = Stricter(effective.MaxVehicles, own.MaxVehicles, true);
                effective.CooldownSeconds = Stricter(effective.CooldownSeconds, own.CooldownSeconds, false);
                if (downgraded)
                {
                    effective.MaxVehicles = Stricter(effective.MaxVehicles, assigned.Rules.MaxVehicles, true);
                    effective.CooldownSeconds = Stricter(effective.CooldownSeconds, assigned.Rules.CooldownSeconds, false);
                }
            }
            return effective;
        }
    }
}
