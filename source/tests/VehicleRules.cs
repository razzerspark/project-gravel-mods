using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectGravel
{
    public static class VehicleRulesTests
    {
        public static List<string> Run(string tempFolder)
        {
            var failures = new List<string>();
            Test(failures, "Categories", delegate { CheckCategories(failures); });
            Test(failures, "Limits", delegate { CheckLimits(failures); });
            Test(failures, "Cleanup", delegate { CheckCleanup(failures); });
            Test(failures, "Fleet numbers", delegate { CheckFleet(failures); });
            return failures;
        }

        private static void Test(List<string> failures, string name, Action run)
        {
            try { run(); }
            catch (Exception ex) { failures.Add(name + ": " + ex.GetType().Name + ": " + ex.Message); }
        }

        private static void Expect(List<string> failures, bool passed, string check)
        {
            if (!passed) failures.Add(check);
        }

        private static void CheckCategories(List<string> failures)
        {
            string[,] builtIn =
            {
                { "truck", "Pickup truck", "Light vehicles" },
                { "excavator", "Excavator", "Excavators" },
                { "large_loader", "Large wheel loader", "Wheel loaders" },
                { "dozer", "Crawler dozer", "Bulldozers" },
                { "compactor", "Single drum roller", "Rollers and compactors" },
                { "hauler", "Articulated hauler", "Haul trucks" },
                { "hooklift", "Hooklift truck", "Haul trucks" },
                { "bandvagn", "Tracked carrier", "Specialised equipment" },
                { "dirtbike", "Dirt bike", "Light vehicles" },
                { "snowmobile", "Snowmobile", "Light vehicles" },
                { "feeder", "Track feeder", "Feeders" },
                { "trailer", "Tipping trailer", "Trailers" },
                { "bale_trailer", "Bale trailer", "Trailers" },
                { "wheeled_crusher", "Wheeled crusher", "Crushers" },
                { "screener", "Screener", "Screeners" }
            };
            for (int i = 0; i < builtIn.GetLength(0); i++)
                Expect(failures, VehicleCategories.Guess(builtIn[i, 0], builtIn[i, 1], false, false)
                    == builtIn[i, 2], "Built-in category: " + builtIn[i, 0]);

            string[,] modded =
            {
                { "Mini DIGGER", "Excavators" },
                { "Heavy Dump Truck", "Haul trucks" },
                { "Motor Grader", "Specialised equipment" },
                { "Asphalt Paver", "Specialised equipment" },
                { "Mobile Crane", "Specialised equipment" },
                { "Wheel-loader", "Wheel loaders" },
                { "Crawler Dozer", "Bulldozers" },
                { "Road Roller", "Rollers and compactors" },
                { "Small Trailer", "Trailers" },
                { "Rock Crusher", "Crushers" },
                { "Mobile Screener", "Screeners" },
                { "Track Feeder", "Feeders" },
                { "Pickup", "Light vehicles" },
                { "Craneberry", "Custom vehicles" },
                { "Diggerish", "Custom vehicles" },
                { "Unknown Machine", "Custom vehicles" }
            };
            for (int i = 0; i < modded.GetLength(0); i++)
                Expect(failures, VehicleCategories.Guess("mod_test", modded[i, 0], true, false)
                    == modded[i, 1], "Modded category: " + modded[i, 0]);

            Expect(failures, VehicleCategories.Guess("mod_test", "Crane", true, true) == "Trailers", "Tow eye overrides modded name");
            Expect(failures, VehicleCategories.Guess("unknown", "Unknown Machine", false, false) == "Uncategorised", "Unknown built-in category");
            Expect(failures, VehicleCategories.Guess("EXCAVATOR", null, false, false) == "Excavators", "Known ID ignores case");
            Expect(failures, VehicleCategories.Guess(null, null, true, false) == "Custom vehicles", "Missing modded name");
        }

        private static string Category(string id)
        {
            if (id == "mod_digger") return "Excavators";
            return VehicleCategories.Guess(id, "", false, false);
        }

        private static VehicleInfo Vehicle(int number, string id, string owner, bool modded)
        {
            return new VehicleInfo
            {
                Number = number, VehicleId = id, OwnerKey = owner, FromMod = modded,
                Occupied = false, Moving = false, Attached = false, Loaded = false,
                Protected = false, OwnerOnline = false, IsQVehicle = true
            };
        }

        private static void Denied(List<string> failures, LimitAnswer answer, int current, int max, string reason, string check)
        {
            Expect(failures, !answer.Allowed && answer.Current == current && answer.Maximum == max &&
                !string.IsNullOrWhiteSpace(answer.Reason) &&
                answer.Reason.IndexOf(reason, StringComparison.OrdinalIgnoreCase) >= 0, check);
        }

        private static LimitAnswer Check(LimitSettings settings, IList<VehicleInfo> vehicles)
        {
            return VehicleLimits.Check(settings, vehicles, Category, "mod_digger", true, "player_a", false);
        }

        private static void CheckLimits(List<string> failures)
        {
            var site = new List<VehicleInfo>
            {
                Vehicle(1, "mod_digger", "player_a", true),
                Vehicle(2, "excavator", "player_b", false),
                Vehicle(3, "truck", "player_a", false),
                Vehicle(4, "mod_other", "player_b", true),
                Vehicle(5, "dozer", "", false)
            };

            Expect(failures, Check(new LimitSettings(), site).Allowed, "No limits allows spawn");

            var settings = new LimitSettings();
            settings.MaxPerVehicle["mod_digger"] = 1;
            Denied(failures, Check(settings, site), 1, 1, "type mod_digger", "Vehicle limit");
            settings = new LimitSettings();
            settings.MaxPerCategory["Excavators"] = 2;
            Denied(failures, Check(settings, site), 2, 2, "Excavators", "Category limit");
            settings = new LimitSettings { MaxPerPlayer = 2 };
            Denied(failures, Check(settings, site), 2, 2, "player", "Player limit");
            settings = new LimitSettings { MaxModdedTotal = 2 };
            Denied(failures, Check(settings, site), 2, 2, "modded", "Modded limit");
            Expect(failures, VehicleLimits.Check(settings, site, Category, "truck", false, "player_a", false).Allowed,
                "Modded limit does not block built-in vehicle");
            settings = new LimitSettings { MaxTotal = 5 };
            Denied(failures, Check(settings, site), 5, 5, "vehicles are already out", "Total limit");

            settings = new LimitSettings { MaxTotal = 5, MaxPerPlayer = 2, MaxModdedTotal = 2 };
            settings.MaxPerVehicle["MOD_DIGGER"] = 1;
            settings.MaxPerCategory["excavators"] = 2;
            Denied(failures, Check(settings, site), 1, 1, "type mod_digger", "Order: vehicle first");
            settings.MaxPerVehicle.Clear();
            Denied(failures, Check(settings, site), 2, 2, "Excavators", "Order: category second");
            settings.MaxPerCategory.Clear();
            Denied(failures, Check(settings, site), 2, 2, "player", "Order: player third");
            settings.MaxPerPlayer = null;
            Denied(failures, Check(settings, site), 2, 2, "modded", "Order: modded fourth");
            settings.MaxModdedTotal = null;
            Denied(failures, Check(settings, site), 5, 5, "vehicles are already out", "Order: total last");

            settings.HostExempt = true;
            Expect(failures, VehicleLimits.Check(settings, site, Category, "mod_digger", true, "player_a", true).Allowed, "Host exemption");
            Expect(failures, !Check(settings, site).Allowed, "Host exemption does not apply to other players");
            settings.HostExempt = false;
            Expect(failures, !VehicleLimits.Check(settings, site, Category, "mod_digger", true, "player_a", true).Allowed, "Host not exempt when disabled");
            Expect(failures, Check(new LimitSettings { MaxTotal = 6 }, site).Allowed, "Below total limit");
            Denied(failures, Check(new LimitSettings { MaxTotal = 0 }, new List<VehicleInfo>()), 0, 0, "vehicles", "Zero total limit");
            Expect(failures, VehicleLimits.Check(new LimitSettings { MaxPerPlayer = 1 }, site, Category, "truck", false, "player_new", false).Allowed, "Other players do not count towards player limit");
        }

        private static VehicleInfo Idle(int number, DateTime now, int minutes)
        {
            VehicleInfo vehicle = Vehicle(number, "excavator", "player_a", false);
            vehicle.LastUsedUtc = now.AddMinutes(-minutes);
            return vehicle;
        }

        private static void Kept(List<string> failures, CleanupSettings settings, VehicleInfo vehicle,
            DateTime now, string reason, string check)
        {
            var choices = Cleanup.Choose(settings, new List<VehicleInfo> { vehicle }, Category, now);
            Expect(failures, choices.Count == 1 && choices[0].Vehicle == vehicle && !choices[0].Remove &&
                !string.IsNullOrWhiteSpace(choices[0].Reason) &&
                choices[0].Reason.IndexOf(reason, StringComparison.OrdinalIgnoreCase) >= 0, check);
        }

        private static void CheckCleanup(List<string> failures)
        {
            DateTime now = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            CleanupSettings defaults = Cleanup.Defaults();
            Expect(failures, !defaults.Enabled, "Cleanup disabled by default");
            Kept(failures, defaults, Idle(1, now, 120), now, "disabled", "Disabled cleanup removes nothing");

            var settings = new CleanupSettings { Enabled = true, MinimumIdleMinutes = 30, KeepAtLeast = 0 };
            VehicleInfo v = Idle(1, now, 60);
            var choices = Cleanup.Choose(settings, new List<VehicleInfo> { v }, Category, now);
            Expect(failures, choices.Count == 1 && choices[0].Remove && !string.IsNullOrWhiteSpace(choices[0].Reason), "Known safe vehicle can be removed");

            v = Idle(1, now, 60); v.Occupied = null;
            Kept(failures, settings, v, now, "occupied", "Unknown occupied flag");
            v = Idle(1, now, 60); v.Moving = null;
            Kept(failures, settings, v, now, "moving", "Unknown moving flag");
            v = Idle(1, now, 60); v.Attached = null;
            Kept(failures, settings, v, now, "attached", "Unknown attached flag");
            v = Idle(1, now, 60); v.Loaded = null;
            Kept(failures, settings, v, now, "loaded", "Unknown loaded flag");
            v = Idle(1, now, 60); v.LastUsedUtc = null;
            Kept(failures, settings, v, now, "unknown", "Unknown last-used date");

            v = Idle(1, now, 60); v.Protected = true;
            Kept(failures, settings, v, now, "protected", "Protected vehicle");
            v = Idle(1, now, 60); v.Occupied = true;
            Kept(failures, settings, v, now, "somebody", "Occupied vehicle");
            v = Idle(1, now, 60); v.Moving = true;
            Kept(failures, settings, v, now, "moving", "Moving vehicle");
            v = Idle(1, now, 60); v.Attached = true;
            Kept(failures, settings, v, now, "attached", "Attached vehicle");
            v = Idle(1, now, 60); v.Loaded = true;
            Kept(failures, settings, v, now, "loaded", "Loaded vehicle");
            Kept(failures, settings, Idle(1, now, 29), now, "idle", "Too recently used");
            Kept(failures, settings, Idle(1, now, -1), now, "idle", "Future last-used date");
            Expect(failures, Cleanup.Choose(settings, new List<VehicleInfo> { Idle(1, now, 30) },
                Category, now)[0].Remove, "Exactly minimum idle time");

            settings.OnlyOffline = true;
            v = Idle(1, now, 60); v.OwnerOnline = true;
            Kept(failures, settings, v, now, "online", "Only offline owners");
            settings.OnlyOffline = false;
            settings.OnlyQVehicles = true;
            v = Idle(1, now, 60); v.IsQVehicle = false;
            Kept(failures, settings, v, now, "Q vehicle", "Only Q vehicles");
            settings.OnlyQVehicles = false;
            settings.OnlyCategories.Add("Trailers");
            Kept(failures, settings, Idle(1, now, 60), now, "category", "Only selected categories");
            settings.OnlyCategories.Clear();

            var newest = Idle(1, now, 40);
            var oldest = Idle(2, now, 100);
            var middle = Idle(3, now, 70);
            var protectedVehicle = Idle(4, now, 200);
            protectedVehicle.Protected = true;
            var site = new List<VehicleInfo> { newest, oldest, middle, protectedVehicle };
            settings.KeepAtLeast = 2;
            choices = Cleanup.Choose(settings, site, Category, now);
            Expect(failures, choices.Count == site.Count &&
                choices.Select(c => c.Vehicle).SequenceEqual(site), "One choice per vehicle in input order");
            Expect(failures, choices.Count(c => c.Remove) == 2 &&
                choices.Any(c => c.Vehicle == oldest && c.Remove) &&
                choices.Any(c => c.Vehicle == middle && c.Remove) &&
                choices.Any(c => c.Vehicle == newest && !c.Remove) &&
                choices.Any(c => c.Vehicle == protectedVehicle && !c.Remove), "KeepAtLeast removes oldest safe vehicles first");
            Expect(failures, choices.All(c => !string.IsNullOrWhiteSpace(c.Reason)), "All cleanup choices have reasons");
            settings.KeepAtLeast = 10;
            Expect(failures, Cleanup.Choose(settings, site, Category, now).All(c => !c.Remove), "KeepAtLeast above site count");
        }

        private static void CheckFleet(List<string> failures)
        {
            FleetNumbers fleet = FleetNumbers.CreateDefault();
            string[] expected = { "LV", "EX", "WL", "DZ", "DT", "RC", "TR", "CR", "SC", "FD", "SP", "CV", "UN" };
            for (int i = 0; i < expected.Length; i++)
            {
                string prefix;
                Expect(failures, fleet.Prefixes.TryGetValue(VehicleCategories.All[i], out prefix) &&
                    prefix == expected[i], "Default fleet prefix: " + VehicleCategories.All[i]);
            }

            Expect(failures, fleet.Assign("vehicle_a", "Excavators") == "EX01", "First fleet number");
            Expect(failures, fleet.Assign("vehicle_b", "Excavators") == "EX02", "Second fleet number");
            Expect(failures, fleet.Assign("vehicle_a", "Trailers") == "EX01", "Repeated assignment retains number");
            string whyNot;
            Expect(failures, !fleet.Rename("vehicle_b", "ex01", out whyNot) &&
                !string.IsNullOrWhiteSpace(whyNot) && fleet.Get("vehicle_b") == "EX02", "Duplicate rename rejected regardless of case");
            Expect(failures, !fleet.Rename("vehicle_b", " ", out whyNot), "Blank fleet number rejected");
            Expect(failures, fleet.Rename("vehicle_b", "EX09", out whyNot) && fleet.Get("vehicle_b") == "EX09", "Unique rename");
            fleet.Release("vehicle_a");
            Expect(failures, fleet.Get("vehicle_a") == null, "Released number is absent");
            Expect(failures, fleet.Assign("vehicle_c", "Excavators") == "EX01", "Freed number is reused");
            Expect(failures, fleet.Assign("vehicle_d", "Excavators") == "EX02", "Lowest free number after rename");
            fleet.Prefixes["Trailers"] = "ex";
            Expect(failures, fleet.Assign("vehicle_e", "Trailers") == "ex03", "Shared prefix avoids collisions across categories");
            Expect(failures, fleet.Rename("vehicle_e", "EX03", out whyNot), "Case-only rename of own number");

            FleetNumbers restored = FleetNumbers.FromJson(fleet.ToJson());
            Expect(failures, restored.Prefixes["Trailers"] == "ex" &&
                restored.Get("vehicle_b") == "EX09" &&
                restored.Get("vehicle_c") == "EX01" &&
                restored.Get("vehicle_d") == "EX02" &&
                restored.Get("vehicle_e") == "EX03" &&
                restored.Get("vehicle_a") == null, "JSON round trip preserves prefixes and assignments");
            Expect(failures, restored.Assign("vehicle_f", "Excavators") == "EX04", "Restored fleet avoids existing numbers");
            bool rejected = false;
            try
            {
                FleetNumbers.FromJson("{\"Prefixes\":{},\"Numbers\":{\"vehicle_a\":\"EX01\",\"vehicle_b\":\"ex01\"}}");
            }
            catch (FormatException) { rejected = true; }
            Expect(failures, rejected, "Duplicate fleet numbers in JSON rejected");
        }
    }
}
