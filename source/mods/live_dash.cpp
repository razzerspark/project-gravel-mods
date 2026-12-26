// Live Dash: what you drive, where it is and how fast it goes, for the mod manager's dashboard on your second screen. By razzerspark.
// It asks the loader, by its documented calls only: Controlled, MachineName and PlayerPos. It hooks nothing, changes nothing and knows no
// address of the game, so it needs no particular build of it. The speed is the way the vehicle really went, by the game's own clock of
// 60 ticks a second. Ten times a second it writes one small block to now.txt beside this mod: only while the mod manager wants it.
// Works for whoever drives: the host, a guest, or alone.
#include "modloader.h"
#include <string.h>
#include <math.h>

static const char kMod[] = "live_dash";
static const MLApi* ml;
static const int kSpan = 15;                              // ticks the speed is measured over: a quarter of a second
static const DWORD kBlock = 512;                          // the block's size: always the same, so that one write replaces all of it
static HANDLE g_file = INVALID_HANDLE_VALUE;
static wchar_t g_path[MAX_PATH + 32];
static uintptr_t g_machine;
static char g_name[128];
static double g_at[kSpan + 1][3], g_from[3], g_trip;      // where it was at the last ticks; where the trip was measured last
static int g_have, g_next;
static bool g_seated, g_moved;
static ULONGLONG g_wrote, g_looked, g_ticked;
static uint32_t g_count;
static bool g_on;

static size_t Add(char* o, size_t at, const char* t) { while (*t && at + 1 < kBlock) o[at++] = *t++; return at; }
static size_t AddNo(char* o, size_t at, uint64_t v) { char d[24]; int k = 23; d[k] = 0; do d[--k] = (char)('0' + v % 10); while (v /= 10); return Add(o, at, d + k); }
static size_t AddThree(char* o, size_t at, double v) {    // three places, never negative here
    const uint64_t n = (uint64_t)(v * 1000 + 0.5), r = n % 1000;
    at = AddNo(o, at, n / 1000);
    const char p[5] = { '.', (char)('0' + r / 100), (char)('0' + r / 10 % 10), (char)('0' + r % 10), 0 };
    return Add(o, at, p);
}
static double Way(const double* a, const double* b) { const double x = a[0] - b[0], y = a[1] - b[1], z = a[2] - b[2]; return sqrt(x * x + y * y + z * z); }
static bool Wanted() {
    char v[16] = "";
    ml->Setting(kMod, "send readings", v, sizeof v);
    return !_stricmp(v, "true") || !_stricmp(v, "on") || !_stricmp(v, "yes") || !strcmp(v, "1");
}
static void Shut() { if (g_file != INVALID_HANDLE_VALUE) { CloseHandle(g_file); g_file = INVALID_HANDLE_VALUE; } }

static void Write() {
    const ULONGLONG now = GetTickCount64();
    if (now - g_looked >= 1000 || !g_looked) {
        g_looked = now;
        const bool on = Wanted();
        if (on != g_on) { g_on = on; ml->Log(kMod, on ? "sending readings to the mod manager" : "not sending readings"); if (!on) Shut(); }
    }
    if (!g_on || now - g_wrote < 100) return;
    g_wrote = now;
    if (g_file == INVALID_HANDLE_VALUE) {                 // kept in memory by Windows, as it is marked temporary
        g_file = CreateFileW(g_path, GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, nullptr, OPEN_ALWAYS, FILE_ATTRIBUTE_TEMPORARY, nullptr);
        if (g_file == INVALID_HANDLE_VALUE) return;
    }
    char b[kBlock];
    int me = 0;
    const int in = ml->Session(&me);
    const bool still = now - g_ticked > 700;              // the game draws but its clock stands: paused, or a menu
    FILETIME t; GetSystemTimeAsFileTime(&t);
    const uint64_t ms = ((((uint64_t)t.dwHighDateTime << 32) | t.dwLowDateTime) / 10000) - 11644473600000ull;
    g_count++;
    size_t n = Add(b, 0, "dash\t1\t");
    n = AddNo(b, n, g_count); n = Add(b, n, "\t"); n = AddNo(b, n, ms); n = Add(b, n, "\t");
    n = Add(b, n, !g_seated ? "idle" : still ? "paused" : "active"); n = Add(b, n, "\t");
    n = Add(b, n, !in ? "alone" : me ? "guest" : "host"); n = Add(b, n, "\n");
    if (g_seated) {
        n = Add(b, n, "vehicle\t"); n = Add(b, n, g_name); n = Add(b, n, "\n");
        if (!still && g_have > kSpan) {
            const double* first = g_at[g_next];           // the oldest of the ring, kSpan ticks ago
            const double* last = g_at[(g_next + kSpan) % (kSpan + 1)];
            n = Add(b, n, "speed\t"); n = AddThree(b, n, Way(first, last) / kSpan * 60 * 3.6); n = Add(b, n, "\n");
            n = Add(b, n, "trip\t"); n = AddThree(b, n, g_trip / 1000); n = Add(b, n, "\n");
        }
    }
    n = Add(b, n, "end\t"); n = AddNo(b, n, g_count); n = Add(b, n, "\n");
    memset(b + n, ' ', kBlock - n);
    DWORD put = 0;
    if (SetFilePointer(g_file, 0, nullptr, FILE_BEGIN) != 0 || !WriteFile(g_file, b, kBlock, &put, nullptr) || put != kBlock) Shut();
}

static void Tick(uintptr_t site) {
    g_ticked = GetTickCount64();
    const uintptr_t m = g_on && site ? ml->Controlled(site) : 0;
    char name[sizeof g_name] = "";
    const bool seated = m && ml->MachineName(m, name, sizeof name) > 0 && _strnicmp(name, "walker", 6);      // on foot it is the player's figure
    if (seated != g_seated || m != g_machine || strcmp(name, g_name)) {      // got in, got out or changed over: everything from the start
        g_seated = seated; g_machine = m; g_have = g_next = 0; g_trip = 0; g_moved = false;
        for (char* c = name; *c; c++) if ((unsigned char)*c < 32) *c = ' ';
        memcpy(g_name, name, sizeof g_name);
        g_wrote = 0;                                      // and said at once
    }
    double p[3];
    if (seated && ml->PlayerPos(site, p)) {
        if (g_have && Way(p, g_at[(g_next + kSpan) % (kSpan + 1)]) > 5) { g_have = g_next = 0; g_moved = false; }      // more than 5 m in one tick: it was put somewhere
        memcpy(g_at[g_next], p, sizeof p);
        g_next = (g_next + 1) % (kSpan + 1);
        if (g_have <= kSpan) g_have++;
        if (!g_moved) { memcpy(g_from, p, sizeof p); g_moved = true; }
        else { const double w = Way(p, g_from); if (w >= 0.5) { g_trip += w; memcpy(g_from, p, sizeof p); } }      // half a metre at a time: shaking on the spot is no trip
    } else { g_have = g_next = 0; g_moved = false; }          // not known now: nothing old is sent on
    Write();
}
static void Frame(uintptr_t) { Write(); }                 // keeps it fresh while the game's clock stands still

extern "C" BOOL WINAPI DllMain(HINSTANCE h, DWORD why, LPVOID) {
    if (why != DLL_PROCESS_ATTACH) return TRUE;
    DisableThreadLibraryCalls(h);
    if (!(ml = MLBind())) return TRUE;
    if (ml->version < 5 || !ml->Controlled || !ml->MachineName || !ml->PlayerPos || !ml->Session) { ml->Log(kMod, "OFF: needs a newer mod loader"); return TRUE; }
    DWORD n = GetModuleFileNameW(h, g_path, MAX_PATH);
    while (n && g_path[n - 1] != L'\\') n--;
    if (!n || n >= MAX_PATH) { ml->Log(kMod, "OFF: its own folder was not found"); return TRUE; }
    memcpy(g_path + n, L"now.txt", sizeof L"now.txt");
    const bool ok = ml->Subscribe(kMod, ML_TICK, (void*)&Tick);
    if (ok) ml->Subscribe(kMod, ML_FRAME, (void*)&Frame);
    ml->Log(kMod, ok ? "ON: ready for the dashboard, reading only" : "OFF: this game is not as expected");
    return TRUE;
}
