using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

static class OneCopy {
    // After a restart the old copy may still be closing, so that one is waited for. Anybody else is told soon.
    public static int Patience(string[] args) { return Array.IndexOf(args, "--after-update") >= 0 ? 10000 : 1500; }
    // Only a sharing or lock violation means another copy may be running.
    public static bool Take(out FileStream held, int waitMs) {
        held = null;
        try {
            Directory.CreateDirectory(Core.Home);
            string path = Path.Combine(Core.Home, "app.lock");
            var timer = Stopwatch.StartNew();
            for (;;) {
                try {
                    held = File.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                    return true;
                } catch (IOException e) {
                    int code = e.HResult & 65535;
                    if (code != 32 && code != 33) return true;
                    if (timer.ElapsedMilliseconds >= waitMs) return false;
                    Thread.Sleep(50);
                }
            }
        } catch (Exception) { return true; }
    }
}
