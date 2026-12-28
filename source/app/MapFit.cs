// Project Gravel Mod Manager: lays a picture of a site over the real place, from a few spots that somebody clicked on it.
// It finds how far to turn, stretch and move the picture, and whether it is mirrored. Straight from above only.
// Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Linq;

class MapPin { public double PX, PY, X, Z; }              // the same spot twice: on the picture in pixels, in the game in metres

class MapFit {
    public const int Least = 3;                           // two would do, but could not tell a mirrored picture from a normal one
    public double Scale, Turn, X0, Z0; public bool Mirrored;      // metres for one pixel, how far it is turned (radians), where pixel 0,0 lies
    public double Worst, Usual;                           // how far the clicked spots are off, in metres: the worst one, and on average

    // null with a reason when it cannot work. It never guesses
    public static MapFit From(IList<MapPin> pins, out string why) {
        why = ""; if (pins == null || pins.Count < Least) { why = "Three spots are needed."; return null; }
        if (pins.Any(p => !Fine(p.PX) || !Fine(p.PY) || !Fine(p.X) || !Fine(p.Z))) { why = "One of the spots has no place."; return null; }
        if (Flat(pins.Select(p => new[] { p.PX, p.PY }).ToList()) || Flat(pins.Select(p => new[] { p.X, p.Z }).ToList())) { why = "The spots are too close together or in one line. Pick one further to the side."; return null; }
        MapFit a = Try(pins, false), b = Try(pins, true); return a.Usual <= b.Usual ? a : b;
    }
    static bool Fine(double v) { return !double.IsNaN(v) && !double.IsInfinity(v) && Math.Abs(v) < 1e7; }
    // nearly in one line, or on one heap: then turning and mirroring cannot be told apart
    static bool Flat(List<double[]> l) {
        double mx = l.Average(p => p[0]), my = l.Average(p => p[1]), a = 0, b = 0, c = 0; foreach (var p in l) { a += (p[0] - mx) * (p[0] - mx); b += (p[1] - my) * (p[1] - my); c += (p[0] - mx) * (p[1] - my); }
        double mid = (a + b) / 2, d = Math.Sqrt((a - b) * (a - b) / 4 + c * c), wide = mid + d, thin = Math.Max(0, mid - d); return wide < 1 || Math.Sqrt(thin / wide) < .12;
    }
    static MapFit Try(IList<MapPin> l, bool mirrored) {   // least squares: the turn, size and place for which all spots together are off the least
        double s = mirrored ? -1 : 1, px = l.Average(p => p.PX), py = l.Average(p => s * p.PY), x = l.Average(p => p.X), z = l.Average(p => p.Z), re = 0, im = 0, n = 0;
        foreach (var p in l) { double u = p.PX - px, v = s * p.PY - py, q = p.X - x, r = p.Z - z; re += q * u + r * v; im += r * u - q * v; n += u * u + v * v; }
        re /= n; im /= n; var f = new MapFit { Mirrored = mirrored, Scale = Math.Sqrt(re * re + im * im), Turn = Math.Atan2(im, re), X0 = x - (re * px - im * py), Z0 = z - (im * px + re * py) };
        var off = l.Select(f.Off).ToList(); f.Worst = off.Max(); f.Usual = Math.Sqrt(off.Average(o => o * o)); return f;
    }
    public void ToGame(double px, double py, out double x, out double z) { double c = Scale * Math.Cos(Turn), s = Scale * Math.Sin(Turn), v = Mirrored ? -py : py; x = c * px - s * v + X0; z = s * px + c * v + Z0; }
    public void ToPicture(double x, double z, out double px, out double py) { double c = Math.Cos(Turn) / Scale, s = Math.Sin(Turn) / Scale, q = x - X0, r = z - Z0; px = c * q + s * r; py = -s * q + c * r; if (Mirrored) py = -py; }
    public double Off(MapPin p) { double x, z; ToGame(p.PX, p.PY, out x, out z); return Math.Sqrt((x - p.X) * (x - p.X) + (z - p.Z) * (z - p.Z)); }
    // good enough to put zones on it? The game gives whole metres and nobody clicks to the pixel, so a few metres are normal
    public string Verdict { get { return Worst <= 5 ? "good" : Worst <= 15 ? "rough" : "wrong"; } }
}
