// After an update of Dirt Town: looks where the places in source/mods/game.h have gone. "build.bat game" starts it. It only reads the game's exe.
//
// game-places.txt holds, for each place, a few short stretches of the game's code that belong to it, with ?? for what changes from version to
// version. Kinds: start = the place is where the stretch begins; at = it is so many bytes further; target = it is what the four bytes there
// point to; data = it is the number in the four bytes there. Several stretches vote. No vote, or a split one, means: look at it by hand.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

static class GamePlaces
{
    class Stretch { public string Kind, Name; public uint Was; public int Pos; public int[] Bytes; }

    static byte[] code; static uint first;

    static void Load(string exe)
    {
        var b = File.ReadAllBytes(exe); int pe = BitConverter.ToInt32(b, 0x3C), n = BitConverter.ToUInt16(b, pe + 6), at = pe + 24 + BitConverter.ToUInt16(b, pe + 20);
        for (int i = 0; i < n; i++, at += 40)
        {
            if (Encoding.ASCII.GetString(b, at, 8).TrimEnd('\0') != ".text") continue;
            first = BitConverter.ToUInt32(b, at + 12); int size = (int)Math.Min(BitConverter.ToUInt32(b, at + 8), BitConverter.ToUInt32(b, at + 16));
            code = new byte[size]; Array.Copy(b, BitConverter.ToInt32(b, at + 20), code, 0, size); return;
        }
        throw new Exception("this is not a program that I can read");
    }

    // where a stretch lies: every place, but no more than two are ever needed. The longest run without ?? is looked for first
    static List<int> Find(int[] p)
    {
        int best = 0, len = 0; for (int i = 0; i < p.Length; ) { int j = i; while (j < p.Length && p[j] >= 0) j++; if (j - i > len) { best = i; len = j - i; } i = j + 1; }
        var found = new List<int>(); byte a = (byte)p[best]; int end = code.Length - (p.Length - best);
        for (int i = Array.IndexOf(code, a, best); i >= 0 && i <= end; i = Array.IndexOf(code, a, i + 1))
        {
            int s = i - best, k = 0; while (k < p.Length && (p[k] < 0 || code[s + k] == p[k])) k++;
            if (k == p.Length) { found.Add(s); if (found.Count > 1) break; }
        }
        return found;
    }

    static int Main(string[] args)
    {
        string source = args[0], exe = args.Length > 1 ? args[1] : "";
        try
        {
            if (exe == "")
            {
                string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Project Gravel", "settings.ini");
                var m = File.Exists(settings) ? Regex.Match(File.ReadAllText(settings), @"(?m)^game\s*=\s*([^\r\n]+?)\s*$") : Match.Empty;
                if (m.Success) exe = Path.Combine(m.Groups[1].Value, "dirttown.exe");
            }
            if (Directory.Exists(exe)) exe = Path.Combine(exe, "dirttown.exe");
            if (exe == "" || !File.Exists(exe)) { Console.WriteLine("I could not find dirttown.exe. Say where it is: build.bat game \"C:\\...\\Dirt Town\""); return 2; }
            Load(exe);
        }
        catch (Exception e) { Console.WriteLine("I could not read the game: " + e.Message); return 2; }

        string head = File.ReadAllText(Path.Combine(source, "mods", "game.h")), now = head;
        var all = File.ReadAllLines(Path.Combine(source, "tools", "game-places.txt")).Where(l => l != "" && l[0] != '#').Select(l => l.Split('|')).Select(x => new Stretch
        {
            Kind = x[0], Name = x[1], Was = Convert.ToUInt32(x[2], 16), Pos = int.Parse(x[3]),
            Bytes = Enumerable.Range(0, x[4].Length / 2).Select(i => x[4][2 * i] == '?' ? -1 : Convert.ToInt32(x[4].Substring(2 * i, 2), 16)).ToArray()
        }).ToList();
        int same = 0, moved = 0, open = 0;
        foreach (Match g in Regex.Matches(head, @"(?m)^GAME (k\w+) = (0x[0-9A-F]+);"))
        {
            string name = g.Groups[1].Value; uint was = Convert.ToUInt32(g.Groups[2].Value, 16); var votes = new List<uint>(); int tries = 0; bool other = false;
            foreach (var s in all.Where(s => s.Name == name))
            {
                tries++; var f = Find(s.Bytes); if (f.Count != 1) { if (s.Kind == "start") other = true; continue; } int at = f[0] + s.Pos;
                uint here = first + (uint)at;
                votes.Add(s.Kind == "start" || s.Kind == "at" ? here : s.Kind == "data" ? BitConverter.ToUInt32(code, at) : (uint)(here + 4 + BitConverter.ToInt32(code, at)));
            }
            var by = votes.GroupBy(v => v).OrderByDescending(v => v.Count()).ToList();
            if (by.Count == 0) { open++; Console.WriteLine("LOOK    " + name.PadRight(18) + "was 0x" + was.ToString("X") + (tries == 0 ? ", has no stretch in game-places.txt" : ", none of its " + tries + " stretches is there any more")); continue; }
            if (by.Count > 1) { open++; Console.WriteLine("LOOK    " + name.PadRight(18) + "was 0x" + was.ToString("X") + ", the stretches do not agree: " + string.Join(", ", by.Select(v => "0x" + v.Key.ToString("X") + " (" + v.Count() + ")").ToArray())); continue; }
            uint is_ = by[0].Key; string how = by[0].Count() + " of " + tries;
            if (other) { open++; Console.WriteLine("CHANGED " + name.PadRight(18) + "is at 0x" + is_.ToString("X") + ", but its own code is not what it was. Read it before you trust it"); }
            else if (is_ == was) { same++; continue; }
            else moved++;
            if (is_ != was) Console.WriteLine("MOVED   " + name.PadRight(18) + "0x" + was.ToString("X") + " -> 0x" + is_.ToString("X") + "   (" + how + " say so)");
            now = now.Replace("GAME " + name + " = 0x" + was.ToString("X") + ";", "GAME " + name + " = 0x" + is_.ToString("X") + ";");
        }
        Console.WriteLine();
        Console.WriteLine(same + " are where they were, " + moved + " have moved, " + open + " must be looked at by hand.");
        if (moved == 0 && open == 0) { Console.WriteLine("game.h fits this version of the game."); return 0; }
        string to = Path.Combine(source, "out", "game.h"); Directory.CreateDirectory(Path.GetDirectoryName(to)); File.WriteAllText(to, now, new UTF8Encoding(false));
        Console.WriteLine("The numbers that moved are in out/game.h, a copy. They are a SUGGESTION: what the game does there may have changed too.");
        Console.WriteLine("Read docs/GAME-UPDATE.md before you use them.");
        return 1;
    }
}
