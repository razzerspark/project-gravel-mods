using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ProjectGravel
{
    public static class VehicleCategories
    {
        public static readonly string[] All = { "Light vehicles", "Excavators", "Wheel loaders", "Bulldozers", "Haul trucks", "Rollers and compactors", "Trailers", "Crushers", "Screeners", "Feeders", "Specialised equipment", "Custom vehicles", "Uncategorised" };

        private static readonly Dictionary<string, string> Known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "truck", "Light vehicles" }, { "excavator", "Excavators" },
            { "large_loader", "Wheel loaders" }, { "dozer", "Bulldozers" },
            { "compactor", "Rollers and compactors" }, { "hauler", "Haul trucks" },
            { "hooklift", "Haul trucks" }, { "bandvagn", "Specialised equipment" },
            { "dirtbike", "Light vehicles" }, { "snowmobile", "Light vehicles" },
            { "feeder", "Feeders" }, { "trailer", "Trailers" },
            { "bale_trailer", "Trailers" }, { "wheeled_crusher", "Crushers" },
            { "screener", "Screeners" }
        };

        private static bool Matches(string name, string pattern)
        {
            return Regex.IsMatch(name, @"\b(?:" + pattern + @")\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        public static string Guess(string vehicleId, string name, bool fromMod, bool hasTowEye)
        {
            string category;
            if (!fromMod && Known.TryGetValue(vehicleId ?? "", out category))
                return category;
            if (hasTowEye) return "Trailers";

            string words = Regex.Replace(name ?? "", @"[^\p{L}\p{Nd}]+", " ");
            if (Matches(words, @"trailers?|semi trailers?")) return "Trailers";
            if (Matches(words, @"crushers?")) return "Crushers";
            if (Matches(words, @"screeners?|screening plants?")) return "Screeners";
            if (Matches(words, @"feeders?")) return "Feeders";
            if (Matches(words, @"dump trucks?|haul trucks?|tipper trucks?|articulated haulers?|haulers?|hooklift trucks?|hooklifts?|dumpers?")) return "Haul trucks";
            if (Matches(words, @"excavators?|diggers?|backhoes?")) return "Excavators";
            if (Matches(words, @"wheel loaders?|front loaders?|front end loaders?|loaders?")) return "Wheel loaders";
            if (Matches(words, @"bulldozers?|dozers?")) return "Bulldozers";
            if (Matches(words, @"rollers?|compactors?")) return "Rollers and compactors";
            if (Matches(words, @"graders?|pavers?|cranes?|forklifts?|tracked carriers?|telehandlers?|drills?")) return "Specialised equipment";
            if (Matches(words, @"pickups?|pick up trucks?|utes?|land ?cruisers?|lc ?7[0-9]|hilux|tacoma|tundra|silverado|jeeps?|wranglers?|defenders?|broncos?|rangers?|raptors?|f ?[123]50|ram ?[123]500|4x4|utvs?|side by sides?|sedans?|buggy|buggies|dirt bikes?|dirtbikes?|motorcycles?|snowmobiles?|cars?|vans?|atvs?|quads?|suvs?")) return "Light vehicles";
            return fromMod ? "Custom vehicles" : "Uncategorised";
        }
    }

    public class LimitSettings
    {
        public int? MaxTotal, MaxPerPlayer, MaxModdedTotal;
        public Dictionary<string, int> MaxPerVehicle = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> MaxPerCategory = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public bool HostExempt;
    }

    public class LimitAnswer
    {
        public bool Allowed;
        public string Reason;
        public int Current, Maximum;
    }

    public static class VehicleLimits
    {
        public static LimitAnswer Check(LimitSettings settings, IList<VehicleInfo> onSite,
            Func<string, string> categoryOf, string vehicleId, bool fromMod, string playerKey, bool isHost)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            if (onSite == null) throw new ArgumentNullException("onSite");
            if (categoryOf == null) throw new ArgumentNullException("categoryOf");
            if (isHost && settings.HostExempt)
                return Allowed("Host is exempt.");

            var vehicles = onSite.Where(v => v != null).ToList();
            string id = vehicleId ?? "";
            LimitAnswer answer;

            int? maximum = FindLimit(settings.MaxPerVehicle, id);
            int current = vehicles.Count(v => Same(v.VehicleId, id));
            answer = Full(current, maximum, "vehicles of type " + id + " are already out");
            if (answer != null) return answer;

            if (settings.MaxPerCategory != null && settings.MaxPerCategory.Count > 0)
            {
                string category = Category(categoryOf, id);
                maximum = FindLimit(settings.MaxPerCategory, category);
                if (maximum.HasValue)
                {
                    current = vehicles.Count(v => Same(Category(categoryOf, v.VehicleId), category));
                    answer = Full(current, maximum, "vehicles in " + category + " are already out");
                    if (answer != null) return answer;
                }
            }

            current = vehicles.Count(v => !string.IsNullOrEmpty(playerKey) &&
                string.Equals(v.OwnerKey, playerKey, StringComparison.Ordinal));
            answer = Full(current, settings.MaxPerPlayer, "vehicles for this player are already out");
            if (answer != null) return answer;

            if (fromMod)
            {
                current = vehicles.Count(v => v.FromMod);
                answer = Full(current, settings.MaxModdedTotal, "modded vehicles are already out");
                if (answer != null) return answer;
            }

            answer = Full(vehicles.Count, settings.MaxTotal, "vehicles are already out");
            return answer ?? Allowed("Vehicle allowed.");
        }

        private static string Category(Func<string, string> categoryOf, string id)
        {
            string category = categoryOf(id ?? "");
            return string.IsNullOrWhiteSpace(category) ? "Uncategorised" : category;
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a ?? "", b ?? "", StringComparison.OrdinalIgnoreCase);
        }

        private static int? FindLimit(Dictionary<string, int> limits, string key)
        {
            int? result = null;
            if (limits == null) return result;
            foreach (var pair in limits)
                if (Same(pair.Key, key) && (!result.HasValue || pair.Value < result.Value))
                    result = pair.Value;
            return result;
        }

        private static LimitAnswer Full(int current, int? maximum, string description)
        {
            if (!maximum.HasValue) return null;
            int max = Math.Max(0, maximum.Value);
            if (current < max) return null;
            return new LimitAnswer
            {
                Allowed = false, Current = current, Maximum = max,
                Reason = current.ToString(CultureInfo.InvariantCulture) + " of " +
                    max.ToString(CultureInfo.InvariantCulture) + " " + description + "."
            };
        }

        private static LimitAnswer Allowed(string reason)
        {
            return new LimitAnswer { Allowed = true, Reason = reason, Current = 0, Maximum = 0 };
        }
    }

    public class CleanupSettings
    {
        public bool Enabled, OnlyOffline, OnlyQVehicles;
        public int MinimumIdleMinutes, KeepAtLeast;
        public List<string> OnlyCategories = new List<string>();
    }

    public class CleanupChoice
    {
        public VehicleInfo Vehicle;
        public bool Remove;
        public string Reason;
    }

    public static class Cleanup
    {
        public static CleanupSettings Defaults()
        {
            return new CleanupSettings
            {
                Enabled = false, OnlyOffline = true, OnlyQVehicles = true,
                MinimumIdleMinutes = 60, KeepAtLeast = 1
            };
        }

        public static List<CleanupChoice> Choose(CleanupSettings settings, IList<VehicleInfo> onSite,
            Func<string, string> categoryOf, DateTime nowUtc)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            if (onSite == null) throw new ArgumentNullException("onSite");
            if (categoryOf == null) throw new ArgumentNullException("categoryOf");

            var choices = new List<CleanupChoice>();
            var eligible = new List<CleanupChoice>();
            foreach (VehicleInfo vehicle in onSite)
            {
                string reason = KeepReason(settings, vehicle, categoryOf, nowUtc);
                var choice = new CleanupChoice { Vehicle = vehicle, Remove = false, Reason = reason };
                choices.Add(choice);
                if (reason == null) eligible.Add(choice);
            }

            int remaining = onSite.Count(v => v != null);
            int minimum = Math.Max(0, settings.KeepAtLeast);
            // OrderBy is stable, so equal idle times retain input order.
            foreach (CleanupChoice choice in eligible.OrderBy(c => c.Vehicle.LastUsedUtc.Value))
            {
                if (remaining <= minimum)
                    choice.Reason = "Kept: minimum vehicles must remain.";
                else
                {
                    choice.Remove = true;
                    choice.Reason = "Remove: safe and unused long enough.";
                    remaining--;
                }
            }
            return choices;
        }

        private static string KeepReason(CleanupSettings settings, VehicleInfo vehicle,
            Func<string, string> categoryOf, DateTime nowUtc)
        {
            if (!settings.Enabled) return "Kept: cleanup is disabled.";
            if (vehicle == null) return "Kept: vehicle information is missing.";
            if (vehicle.Protected) return "Kept: vehicle is protected.";
            if (!vehicle.Occupied.HasValue) return "Kept: the game did not say if it is occupied.";
            if (vehicle.Occupied.Value) return "Kept: somebody is in it.";
            if (!vehicle.Moving.HasValue) return "Kept: the game did not say if it is moving.";
            if (vehicle.Moving.Value) return "Kept: vehicle is moving.";
            if (!vehicle.Attached.HasValue) return "Kept: the game did not say if it is attached.";
            if (vehicle.Attached.Value) return "Kept: vehicle is attached.";
            if (!vehicle.Loaded.HasValue) return "Kept: the game did not say if it is loaded.";
            if (vehicle.Loaded.Value) return "Kept: vehicle is loaded.";
            if (!vehicle.LastUsedUtc.HasValue) return "Kept: last use is unknown.";
            if (settings.OnlyOffline && vehicle.OwnerOnline) return "Kept: owner is online.";
            if (settings.OnlyQVehicles && !vehicle.IsQVehicle) return "Kept: not a Q vehicle.";
            if (settings.OnlyCategories != null && settings.OnlyCategories.Count > 0)
            {
                string category = categoryOf(vehicle.VehicleId ?? "");
                if (string.IsNullOrWhiteSpace(category)) category = "Uncategorised";
                if (!settings.OnlyCategories.Any(c => string.Equals(c, category, StringComparison.OrdinalIgnoreCase)))
                    return "Kept: category is not selected.";
            }

            if (vehicle.LastUsedUtc.Value > nowUtc ||
                (nowUtc - vehicle.LastUsedUtc.Value).TotalMinutes < Math.Max(0, settings.MinimumIdleMinutes))
                return "Kept: vehicle has not been idle long enough.";
            return null;
        }
    }

    public class FleetNumbers
    {
        public Dictionary<string, string> Prefixes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> numbers = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly object sync = new object();

        public static FleetNumbers CreateDefault()
        {
            var fleet = new FleetNumbers();
            string[] prefixes = { "LV", "EX", "WL", "DZ", "DT", "RC", "TR", "CR", "SC", "FD", "SP", "CV", "UN" };
            for (int i = 0; i < prefixes.Length; i++)
                fleet.Prefixes.Add(VehicleCategories.All[i], prefixes[i]);
            return fleet;
        }

        // The first letter of each word of the name: "Crawler dozer" is CD, "Large wheel loader" LWL. One word gives its first two
        // letters, a word that begins with a figure is left out, and so is the maker's name "Project Gravel". At most four letters.
        public static string CodeOf(string name)
        {
            string plain = System.Text.RegularExpressions.Regex.Replace(name ?? "", "project gravel", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var words = System.Text.RegularExpressions.Regex.Matches(plain, @"[\p{L}\p{N}']+").Cast<System.Text.RegularExpressions.Match>()
                .Select(m => m.Value).Where(w => char.IsLetter(w[0])).ToList();
            if (words.Count == 0) return "UN";
            string code = words.Count == 1 ? words[0].Substring(0, Math.Min(2, words[0].Length)) : string.Concat(words.Take(4).Select(w => w.Substring(0, 1)).ToArray());
            code = code.ToUpperInvariant();
            return code.All(char.IsLetter) ? code : "UN";
        }

        public string Assign(string vehicleKey, string category)
        {
            return AssignWith(vehicleKey, PrefixFor(category));
        }

        public string AssignWith(string vehicleKey, string prefix)
        {
            if (string.IsNullOrWhiteSpace(vehicleKey)) throw new ArgumentException("Vehicle key is required.", "vehicleKey");
            lock (sync)
            {
                string existing;
                if (numbers.TryGetValue(vehicleKey, out existing)) return existing;
                var used = new HashSet<string>(numbers.Values, StringComparer.OrdinalIgnoreCase);
                for (long i = 1; i <= int.MaxValue; i++)
                {
                    string candidate = prefix + i.ToString("D2", CultureInfo.InvariantCulture);
                    if (used.Add(candidate))
                    {
                        numbers.Add(vehicleKey, candidate);
                        return candidate;
                    }
                }
                throw new InvalidOperationException("No fleet numbers are available.");
            }
        }

        private string PrefixFor(string category)
        {
            if (Prefixes != null)
            {
                foreach (var pair in Prefixes)
                    if (string.Equals(pair.Key, category, StringComparison.OrdinalIgnoreCase) &&
                        !string.IsNullOrWhiteSpace(pair.Value))
                        return pair.Value.Trim();
                foreach (var pair in Prefixes)
                    if (string.Equals(pair.Key, "Uncategorised", StringComparison.OrdinalIgnoreCase) &&
                        !string.IsNullOrWhiteSpace(pair.Value))
                        return pair.Value.Trim();
            }
            return "UN";
        }

        public bool Rename(string vehicleKey, string newNumber, out string whyNot)
        {
            lock (sync)
            {
                if (string.IsNullOrWhiteSpace(vehicleKey) || !numbers.ContainsKey(vehicleKey))
                {
                    whyNot = "Vehicle has no fleet number.";
                    return false;
                }
                if (string.IsNullOrWhiteSpace(newNumber))
                {
                    whyNot = "Enter a fleet number.";
                    return false;
                }
                newNumber = newNumber.Trim();
                if (numbers.Any(pair => pair.Key != vehicleKey &&
                    string.Equals(pair.Value, newNumber, StringComparison.OrdinalIgnoreCase)))
                {
                    whyNot = "Fleet number is already in use.";
                    return false;
                }
                numbers[vehicleKey] = newNumber;
                whyNot = "";
                return true;
            }
        }

        public string Get(string vehicleKey)
        {
            lock (sync)
            {
                string number;
                return vehicleKey != null && numbers.TryGetValue(vehicleKey, out number) ? number : null;
            }
        }

        public void Release(string vehicleKey)
        {
            lock (sync)
            {
                if (vehicleKey != null) numbers.Remove(vehicleKey);
            }
        }

        public string ToJson()
        {
            lock (sync)
            {
                var data = new Dictionary<string, object>
                {
                    { "Prefixes", Prefixes ?? new Dictionary<string, string>() },
                    { "Numbers", numbers }
                };
                return new JavaScriptSerializer().Serialize(data);
            }
        }

        public static FleetNumbers FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return CreateDefault();
            var data = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            if (data == null) throw new FormatException("Invalid fleet data.");
            object prefixData, numberData;
            if (!data.TryGetValue("Prefixes", out prefixData) || !data.TryGetValue("Numbers", out numberData))
                throw new FormatException("Incomplete fleet data.");
            var prefixes = prefixData as Dictionary<string, object>;
            var saved = numberData as Dictionary<string, object>;
            if (prefixes == null || saved == null) throw new FormatException("Invalid fleet data.");

            var fleet = new FleetNumbers();
            foreach (var pair in prefixes)
            {
                string prefix = pair.Value as string;
                if (string.IsNullOrWhiteSpace(pair.Key) || prefix == null || fleet.Prefixes.ContainsKey(pair.Key))
                    throw new FormatException("Invalid fleet prefix.");
                fleet.Prefixes.Add(pair.Key, prefix);
            }

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in saved)
            {
                string number = pair.Value as string;
                if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(number) ||
                    !used.Add(number.Trim()))
                    throw new FormatException("Invalid or duplicate fleet number.");
                fleet.numbers.Add(pair.Key, number.Trim());
            }
            return fleet;
        }
    }
}
