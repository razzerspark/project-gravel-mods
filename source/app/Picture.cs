// A picture of the host's own as a stamp: made small, few colours, then every row as lines of one colour, which is what the
// game's paint can do. The original stays where it is and nothing is sent anywhere. Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

static class Pictures {
    public const int Most = 1500;                         // lines, as in the mod
    public static string Folder { get { return Path.Combine(Core.Home, "pictures"); } }
    // the text of pic-<id>.txt: "PIC1 <tab> name", "x,y,u,v,r,RRGGBB" for each line, "end"
    public static string Make(string file, string name) {
        if (new FileInfo(file).Length > 40 * 1024 * 1024) throw new Oops("That picture is too big. Use one under 40 MB.");
        Bitmap b; try { using (var i = Image.FromFile(file)) { Turn(i); b = new Bitmap(i.Width, i.Height, PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(b)) g.DrawImage(i, 0, 0, i.Width, i.Height); } }
        catch (IOException) { throw; } catch (Exception) { throw new Oops("That file is not a picture that can be read. Use a PNG or JPG."); }
        using (b) foreach (var t in new[] { new[] { 48, 16 }, new[] { 48, 10 }, new[] { 40, 10 }, new[] { 32, 8 }, new[] { 24, 6 }, new[] { 20, 4 } }) {
            var lines = Lines(b, t[0], t[1]); if (lines.Count == 0) throw new Oops("There is nothing to see in that picture."); if (lines.Count > Most) continue;
            return "PIC1\t" + name + "\n" + string.Join("\n", lines.ToArray()) + "\nend\n";
        }
        throw new Oops("That picture has too much detail. Try a simple one, like a logo.");
    }
    static void Turn(Image i) {                           // phones save photos lying down, with a note how to turn them
        try { if (!i.PropertyIdList.Contains(274)) return; var v = i.GetPropertyItem(274).Value; int o = v[0] | v[1];      // one of the two is 0, whichever way round the number was written
              if (o == 3) i.RotateFlip(RotateFlipType.Rotate180FlipNone); if (o == 6) i.RotateFlip(RotateFlipType.Rotate90FlipNone); if (o == 8) i.RotateFlip(RotateFlipType.Rotate270FlipNone); } catch { }
    }
    static List<string> Lines(Bitmap b, int grid, int colours) {
        double k = (double)grid / Math.Max(b.Width, b.Height); int w = Math.Max(1, (int)Math.Round(b.Width * k)), h = Math.Max(1, (int)Math.Round(b.Height * k)); var dot = Small(b, w, h);
        var seen = dot.Where(d => d != null).ToList(); var o = new List<string>(); if (seen.Count == 0) return o; var few = Few(seen, colours); double u = 4.0 / grid; Func<double, string> n = v => v.ToString("0.####", CultureInfo.InvariantCulture);
        for (int y = 0; y < h; y++) for (int x = 0; x < w;) {
            if (dot[y * w + x] == null) { x++; continue; } int c = Near(few, dot[y * w + x]), from = x; while (x < w && dot[y * w + x] != null && Near(few, dot[y * w + x]) == c) x++;
            string up = n((h - y - .5) * u); double more = x - from == 1 ? .22 : 0;      // a dot alone comes out thin: a very short line covers it
            o.Add(n((from + .5 - more - w / 2.0) * u) + "," + up + "," + n((x - .5 + more - w / 2.0) * u) + "," + up + "," + n(u * .75) + "," + few[c][0].ToString("X2") + few[c][1].ToString("X2") + few[c][2].ToString("X2"));
        }
        return o;
    }
    static int[][] Small(Bitmap b, int w, int h) {        // the mean of what lies under each dot; null = see-through
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var p = new byte[d.Stride * b.Height]; int stride = d.Stride; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d);
        var o = new int[w * h][];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int x0 = (int)((long)x * b.Width / w), x1 = Math.Max(x0 + 1, (int)((long)(x + 1) * b.Width / w)), y0 = (int)((long)y * b.Height / h), y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * b.Height / h)); long r = 0, g = 0, bl = 0, a = 0, n = 0;
            for (int j = y0; j < y1 && j < b.Height; j++) for (int i = x0; i < x1 && i < b.Width; i++) { int q = j * stride + i * 4, t = p[q + 3]; bl += p[q] * t; g += p[q + 1] * t; r += p[q + 2] * t; a += t; n++; }
            if (n > 0 && a >= 128 * n) o[y * w + x] = new[] { (int)(r / a), (int)(g / a), (int)(bl / a) };
        }
        return o;
    }
    static int Far(int[] a, int[] b) { int r = a[0] - b[0], g = a[1] - b[1], c = a[2] - b[2]; return 2 * r * r + 4 * g * g + 3 * c * c; }
    static int Near(List<int[]> few, int[] c) { int at = 0, best = int.MaxValue; for (int i = 0; i < few.Count; i++) { int f = Far(few[i], c); if (f < best) { best = f; at = i; } } return at; }
    static List<int[]> Few(List<int[]> all, int most) {   // the colours that are farthest apart first, then each moved to the middle of its own
        var few = new List<int[]> { all.GroupBy(c => (c[0] >> 4) << 8 | (c[1] >> 4) << 4 | c[2] >> 4).OrderByDescending(g => g.Count()).First().First() };
        while (few.Count < most) { var next = all.OrderByDescending(c => few.Min(f => Far(f, c))).First(); if (few.Min(f => Far(f, next)) < 900) break; few.Add(next); }
        for (int round = 0; round < 8; round++) {
            var sum = few.Select(f => new long[4]).ToArray(); foreach (var c in all) { var s = sum[Near(few, c)]; s[0] += c[0]; s[1] += c[1]; s[2] += c[2]; s[3]++; }
            few = sum.Where(s => s[3] > 0).Select(s => new[] { (int)(s[0] / s[3]), (int)(s[1] / s[3]), (int)(s[2] / s[3]) }).ToList();
        }
        return few;
    }
    public static string Add(string file) {               // gives its id
        string name = new string(Path.GetFileNameWithoutExtension(file).Select(c => c < 32 || c > 126 ? ' ' : c).ToArray()).Trim(); if (name.Length > 24) name = name.Substring(0, 24).Trim(); if (name == "") name = "Picture";
        string t = Make(file, name), id; using (var h = SHA256.Create()) id = BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(t)), 0, 8).Replace("-", "").ToLowerInvariant();
        Directory.CreateDirectory(Folder); string p = PathOf(id); File.WriteAllText(p + ".new", t, new UTF8Encoding(false)); File.Copy(p + ".new", p, true); File.Delete(p + ".new"); return id;
    }
    public static string PathOf(string id) { return Path.Combine(Folder, "pic-" + id + ".txt"); }
    public static List<string> Ids() { try { return new DirectoryInfo(Folder).GetFiles("pic-*.txt").OrderBy(f => f.LastWriteTimeUtc).Select(f => f.Name).Where(n => System.Text.RegularExpressions.Regex.IsMatch(n, @"\Apic-[0-9a-f]{16}\.txt\z")).Select(n => n.Substring(4, 16)).ToList(); } catch { return new List<string>(); } }
}
