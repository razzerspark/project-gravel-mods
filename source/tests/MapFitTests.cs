// The map: pictures turned, stretched, moved and mirrored in every way, and spots that cannot work.
using System;
using System.Collections.Generic;
using System.Linq;

static class MapFitTests {
    static void At(double sx, double sz, double scale, double turn, bool mirror, double px, double py, out double x, out double z) { double v = mirror ? -py : py; x = scale * (Math.Cos(turn) * px - Math.Sin(turn) * v) + sx; z = scale * (Math.Sin(turn) * px + Math.Cos(turn) * v) + sz; }
    public static void Run() {
        var r = new Random(7); int done = 0; double far = 0, back = 0; bool mirrors = true, sizes = true;
        for (int i = 0; i < 2000; i++) {
            double sx = r.Next(-2000, 2000), sz = r.Next(-2000, 2000), scale = .05 + r.NextDouble() * 3, turn = r.NextDouble() * 2 * Math.PI; bool mirror = i % 2 == 0; var pins = new List<MapPin>(); int n = 3 + i % 4;
            for (int k = 0; k < n; k++) { var p = new MapPin { PX = r.Next(0, 1600), PY = r.Next(0, 1000) }; At(sx, sz, scale, turn, mirror, p.PX, p.PY, out p.X, out p.Z); pins.Add(p); }
            string why; var f = MapFit.From(pins, out why); if (f == null) continue; done++; mirrors &= f.Mirrored == mirror; sizes &= Math.Abs(f.Scale - scale) < 1e-6;
            double x, z, tx, tz, a, b; At(sx, sz, scale, turn, mirror, 777, 333, out tx, out tz); f.ToGame(777, 333, out x, out z); far = Math.Max(far, Math.Abs(x - tx) + Math.Abs(z - tz)); f.ToPicture(x, z, out a, out b); back = Math.Max(back, Math.Abs(a - 777) + Math.Abs(b - 333));
        }
        RunTests.Ok("map: most random spots work, only " + done + " of 2000 did", done > 1500); RunTests.Ok("map: a place is off by " + far + " m", far < 1e-4); RunTests.Ok("map: there and back again is off by " + back, back < 1e-4); RunTests.Ok("map: mirrored or not is mixed up", mirrors); RunTests.Ok("map: metres for a pixel are wrong", sizes);
        // as in the game: whole metres, and clicks a few pixels off
        double worst = 0; for (int i = 0; i < 500; i++) {
            double turn = r.NextDouble() * 6.28; var pins = new List<MapPin>(); foreach (var c in new[] { new[] { 150, 120 }, new[] { 1400, 200 }, new[] { 700, 850 } }) { double x, z; At(100, 50, .5, turn, i % 2 == 0, c[0], c[1], out x, out z); pins.Add(new MapPin { PX = c[0] + r.Next(-3, 4), PY = c[1] + r.Next(-3, 4), X = Math.Round(x), Z = Math.Round(z) }); }
            string why; var f = MapFit.From(pins, out why); double gx, gz, tx, tz; At(100, 50, .5, turn, i % 2 == 0, 800, 450, out tx, out tz); f.ToGame(800, 450, out gx, out gz); worst = Math.Max(worst, Math.Sqrt((gx - tx) * (gx - tx) + (gz - tz) * (gz - tz))); if (f.Verdict != "good") worst = 999;
        }
        RunTests.Ok("map: normal clicking is off by " + worst + " m", worst < 5);
        // what cannot work is refused, with a reason
        Func<double[][], string> no = l => { string w; var f = MapFit.From(l.Select(q => new MapPin { PX = q[0], PY = q[1], X = q[2], Z = q[3] }).ToList(), out w); return f == null ? w : "taken, " + f.Verdict; };
        RunTests.Ok("map: two spots are taken", no(new[] { new double[] { 0, 0, 0, 0 }, new double[] { 100, 0, 50, 0 } }).StartsWith("Three"));
        RunTests.Ok("map: spots in one line are taken", no(new[] { new double[] { 0, 0, 0, 0 }, new double[] { 100, 0, 50, 0 }, new double[] { 300, 2, 150, 1 } }).Contains("line"));
        RunTests.Ok("map: the same spot three times is taken", no(new[] { new double[] { 5, 5, 9, 9 }, new double[] { 5, 5, 9, 9 }, new double[] { 5, 5, 9, 9 } }).Contains("line"));
        RunTests.Ok("map: a spot without a number is taken", no(new[] { new double[] { 0, 0, double.NaN, 0 }, new double[] { 100, 0, 50, 0 }, new double[] { 0, 100, 0, 50 } }) != "" && no(new[] { new double[] { 0, 0, double.NaN, 0 }, new double[] { 100, 0, 50, 0 }, new double[] { 0, 100, 0, 50 } }).StartsWith("One"));
        RunTests.Ok("map: one spot clicked in the wrong place still counts as good", no(new[] { new double[] { 0, 0, 0, 0 }, new double[] { 1000, 0, 500, 0 }, new double[] { 0, 1000, 0, 500 }, new double[] { 1000, 1000, 250, 250 } }) == "taken, wrong");
    }
}
