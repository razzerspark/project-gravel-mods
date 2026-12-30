// A QR code for a short address (up to 106 letters), drawn as black and white squares. Written for this app from the public standard
// (ISO/IEC 18004): letters as bytes, sizes 3 to 6, error correction M, so a phone still reads it with a reflection on the screen.
// Long(): up to 855 letters for a design somebody shares, sizes 5 to 20, error correction L. Made by razzerspark.
using System;
using System.Collections.Generic;
using System.Text;

static class Qr {
    // for the sizes 3, 4, 5 and 6: how many blocks, how many bytes of text in each, how many bytes to repair each
    static readonly int[][] Sizes = { new[] { 1, 44, 26 }, new[] { 2, 32, 18 }, new[] { 2, 43, 24 }, new[] { 4, 27, 16 } };

    // for the sizes 5 to 20 with L: how many bytes to repair each block, how many blocks and bytes in each, how many longer ones and bytes in those
    static readonly int[][] Longer = { new[] { 26, 1, 108, 0, 0 }, new[] { 18, 2, 68, 0, 0 }, new[] { 20, 2, 78, 0, 0 }, new[] { 24, 2, 97, 0, 0 }, new[] { 30, 2, 116, 0, 0 }, new[] { 18, 2, 68, 2, 69 }, new[] { 20, 4, 81, 0, 0 }, new[] { 24, 2, 92, 2, 93 }, new[] { 26, 4, 107, 0, 0 }, new[] { 30, 3, 115, 1, 116 }, new[] { 22, 5, 87, 1, 88 }, new[] { 24, 5, 98, 1, 99 }, new[] { 28, 1, 107, 5, 108 }, new[] { 30, 5, 120, 1, 121 }, new[] { 28, 3, 113, 4, 114 }, new[] { 28, 3, 107, 5, 108 } };
    static readonly int[][] Marks = { new[] { 6, 22, 38 }, new[] { 6, 24, 42 }, new[] { 6, 26, 46 }, new[] { 6, 28, 50 }, new[] { 6, 30, 54 }, new[] { 6, 32, 58 }, new[] { 6, 34, 62 }, new[] { 6, 26, 46, 66 }, new[] { 6, 26, 48, 70 }, new[] { 6, 26, 50, 74 }, new[] { 6, 30, 54, 78 }, new[] { 6, 30, 56, 82 }, new[] { 6, 30, 58, 86 }, new[] { 6, 34, 62, 90 } };

    public static bool[,] Long(string s) {                // null: longer than the biggest of these
        int count = Encoding.UTF8.GetByteCount(s); for (int i = 0; i < Longer.Length; i++) { var l = Longer[i]; if (count + (i + 5 < 10 ? 2 : 3) <= l[1] * l[2] + l[3] * l[4]) { var each = new int[l[1] + l[3]]; for (int b = 0; b < each.Length; b++) each[b] = b < l[1] ? l[2] : l[4]; return Draw(Encoding.UTF8.GetBytes(s), i + 5, each, l[0], 1); } } return null;
    }
    public static bool[,] Make(string s) {                // [row, column], true is black. The white border around it is up to who draws it
        var t = Encoding.UTF8.GetBytes(s); int size = -1; for (int i = 0; i < Sizes.Length && size < 0; i++) if (t.Length + 2 <= Sizes[i][0] * Sizes[i][1]) size = i;
        if (size < 0) throw new ArgumentException("too long for this QR code"); var each = new int[Sizes[size][0]]; for (int b = 0; b < each.Length; b++) each[b] = Sizes[size][1]; return Draw(t, size + 3, each, Sizes[size][2], 0);
    }
    static bool[,] Draw(byte[] t, int version, int[] each, int repair, int level) {
        int blocks = each.Length, room = 0, most = 0, n = 17 + 4 * version; foreach (int e in each) { room += e; most = Math.Max(most, e); }

        // the text: a mark for bytes, its length, the bytes, an end, and filling
        var bits = new List<bool>(); Action<int, int> put = (v, count) => { for (int i = count - 1; i >= 0; i--) bits.Add((v >> i & 1) == 1); };
        put(4, 4); put(t.Length, version < 10 ? 8 : 16); foreach (var b in t) put(b, 8); put(0, 4);
        var data = new byte[room]; for (int i = 0; i < bits.Count; i++) if (bits[i]) data[i / 8] |= (byte)(128 >> i % 8);
        for (int i = bits.Count / 8, k = 0; i < data.Length; i++, k++) data[i] = (byte)(k % 2 == 0 ? 0xEC : 0x11);

        // the blocks take turns, first with the text, then with what repairs it
        var parts = new byte[blocks][]; var fixes = new byte[blocks][]; for (int b = 0, at = 0; b < blocks; b++) { parts[b] = new byte[each[b]]; Array.Copy(data, at, parts[b], 0, each[b]); at += each[b]; fixes[b] = Repair(parts[b], repair); }
        bits.Clear(); for (int i = 0; i < most; i++) for (int b = 0; b < blocks; b++) if (i < each[b]) put(parts[b][i], 8); for (int i = 0; i < repair; i++) for (int b = 0; b < blocks; b++) put(fixes[b][i], 8);

        // the fixed shapes
        var m = new bool[n, n]; var held = new bool[n, n]; Action<int, int, bool> set = (r, c, v) => { if (r < 0 || c < 0 || r >= n || c >= n) return; m[r, c] = v; held[r, c] = true; };
        foreach (var at in new[] { new[] { 3, 3 }, new[] { 3, n - 4 }, new[] { n - 4, 3 } }) for (int r = -4; r <= 4; r++) for (int c = -4; c <= 4; c++) { int d = Math.Max(Math.Abs(r), Math.Abs(c)); set(at[0] + r, at[1] + c, d != 2 && d != 4); }
        var spots = version < 7 ? new[] { n - 7 } : Marks[version - 7]; foreach (int u in spots) foreach (int v in spots) if (!(u == 6 && (v == 6 || v == n - 7) || v == 6 && u == n - 7)) for (int r = -2; r <= 2; r++) for (int c = -2; c <= 2; c++) set(u + r, v + c, Math.Max(Math.Abs(r), Math.Abs(c)) != 1);
        if (version >= 7) { int w = version << 12; for (int i = 17; i >= 12; i--) if ((w >> i & 1) == 1) w ^= 0x1F25 << i - 12; w |= version << 12; for (int i = 0; i < 18; i++) { set(i / 3, n - 11 + i % 3, (w >> i & 1) == 1); set(n - 11 + i % 3, i / 3, (w >> i & 1) == 1); } }
        for (int i = 8; i < n - 8; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); }
        for (int i = 0; i < 9; i++) { if (!held[8, i]) set(8, i, false); if (!held[i, 8]) set(i, 8, false); if (i < 8) { set(8, n - 1 - i, false); set(n - 1 - i, 8, false); } }

        // the text runs up and down in pairs of columns, from the right
        int next = 0; for (int right = n - 1, way = 0; right > 0; right -= 2, way++) { if (right == 6) right--; for (int k = 0; k < n; k++) for (int c = right; c > right - 2; c--) { int r = way % 2 == 0 ? n - 1 - k : k; if (!held[r, c]) { m[r, c] = next < bits.Count && bits[next]; next++; } } }

        // eight patterns to lay over it: the one that is easiest to read is taken
        bool[,] best = null; int least = int.MaxValue; for (int mask = 0; mask < 8; mask++) { var x = Laid(m, held, n, mask, level); int bad = Badness(x, n); if (bad < least) { least = bad; best = x; } } return best;
    }
    static bool[,] Laid(bool[,] m, bool[,] held, int n, int mask, int level) {
        var x = (bool[,])m.Clone(); for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) if (!held[r, c]) {
            bool turn; switch (mask) { case 0: turn = (r + c) % 2 == 0; break; case 1: turn = r % 2 == 0; break; case 2: turn = c % 3 == 0; break; case 3: turn = (r + c) % 3 == 0; break; case 4: turn = (r / 2 + c / 3) % 2 == 0; break; case 5: turn = r * c % 2 + r * c % 3 == 0; break; case 6: turn = (r * c % 2 + r * c % 3) % 2 == 0; break; default: turn = ((r + c) % 2 + r * c % 3) % 2 == 0; break; } if (turn) x[r, c] = !x[r, c]; }
        // which pattern and how much repair, twice: M is 00, L is 01
        int know = level << 3 | mask, word = know << 10; for (int i = 14; i >= 10; i--) if ((word >> i & 1) == 1) word ^= 0x537 << i - 10; word = (know << 10 | word) ^ 0x5412; Func<int, bool> bit = i => (word >> i & 1) == 1;
        for (int i = 0; i < 6; i++) x[i, 8] = bit(i); x[7, 8] = bit(6); x[8, 8] = bit(7); x[8, 7] = bit(8); for (int i = 9; i < 15; i++) x[8, 14 - i] = bit(i);
        for (int i = 0; i < 8; i++) x[8, n - 1 - i] = bit(i); for (int i = 8; i < 15; i++) x[n - 15 + i, 8] = bit(i); x[n - 8, 8] = true; return x;
    }
    static int Badness(bool[,] x, int n) {
        int bad = 0, black = 0; for (int turned = 0; turned < 2; turned++) for (int a = 0; a < n; a++) {
            int run = 0, seen = 0; bool was = false; for (int b = 0; b < n; b++) { bool v = turned == 0 ? x[a, b] : x[b, a]; if (b > 0 && v == was) run++; else run = 1; was = v; if (run == 5) bad += 3; else if (run > 5) bad++; seen = (seen << 1 | (v ? 1 : 0)) & 2047; if (b >= 10 && (seen == 0x5D0 || seen == 0x05D)) bad += 40; if (turned == 0 && v) black++; } }
        for (int r = 1; r < n; r++) for (int c = 1; c < n; c++) if (x[r, c] == x[r - 1, c] && x[r, c] == x[r, c - 1] && x[r, c] == x[r - 1, c - 1]) bad += 3; return bad + Math.Abs(black * 20 / (n * n) - 10) * 10;
    }
    static int Times(int a, int b) { int r = 0; for (int i = 7; i >= 0; i--) { r = r << 1 ^ (r >> 7) * 0x11D; r ^= (b >> i & 1) * a; } return r; }
    static byte[] Repair(byte[] t, int count) {
        var by = new int[count]; by[count - 1] = 1; int root = 1; for (int i = 0; i < count; i++) { for (int j = 0; j < count; j++) { by[j] = Times(by[j], root); if (j + 1 < count) by[j] ^= by[j + 1]; } root = Times(root, 2); }
        var r = new int[count]; foreach (var b in t) { int f = b ^ r[0]; Array.Copy(r, 1, r, 0, count - 1); r[count - 1] = 0; for (int i = 0; i < count; i++) r[i] ^= Times(by[i], f); } var o = new byte[count]; for (int i = 0; i < count; i++) o[i] = (byte)r[i]; return o;
    }
}
