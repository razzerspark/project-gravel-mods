// Live Dash: what you drive, where it is and how fast it goes, for the mod manager's dashboard on your second screen. By razzerspark.
// Vehicle, speed and trip come from the loader's documented calls only: Controlled, MachineName and PlayerPos, on any version of the game.
// Engine, gear, pedal, track speed and parking brake are read where the game's own printout of a machine reads them ("speed, tread_speed,
// rpm, engine_load, pedal, ... park_brake", its code at 0x116DB64), on the one build this was checked against; on any other they stay out.
// How the ground lies under it comes from the two calls that Host Tools uses to see whether a vehicle has rolled over, on that build only.
// It hooks nothing and changes nothing. The speed is the way the vehicle really went, by the game's own clock of
// 60 ticks a second. Ten times a second it writes one small block to now.txt beside this mod: only while the mod manager wants it.
// Works for whoever drives: the host, a guest, or alone.
#include "modloader.h"
#include <string.h>
#include <math.h>
#include <initializer_list>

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
static const char kGame[] = "8bc760ee0dcf";               // the build the places below belong to
static const uintptr_t kFree = 0x5E9, kSpeed = 0x6DC, kTread = 0x6E0, kPedal = 0x6E8, kRpm = 0xCD0, kRuns = 0xCD4, kGear = 0xCEC;      // on the machine
static const uintptr_t kKind = 0x28, kCanPark = 0xB0, kLoad = 0x2C0, kGears = 0x128, kParts = 0x100;      // questions the machine answers; how many gears its kind has
static uintptr_t g_end;                                   // where the game's program ends in memory; 0: not that build
static uint64_t g_gears;
static bool g_engine;
struct Engine { bool ok, runs, geared, park, brake; float rpm, load, pedal, tread, speed; int gear; };
static Engine g_now;
struct Bodies { uint32_t* p; uint64_t n, room; };
struct Pose { float x[4], y[4], z[4], w[4]; double at[4]; char more[0x60]; };      // the way its three sides point (left, up, ahead), and where it is
static const uint32_t kPose = 0x4B4180, kGive = 0x1CFA970, kPhysics = 0x4A40;     // as in Host Tools
static bool g_level;                                      // the lean is known
static double g_climb, g_roll, g_grade;                            // degrees: nose up, right side down
static ULONGLONG g_leaned;

static size_t Add(char* o, size_t at, const char* t) { while (*t && at + 1 < kBlock) o[at++] = *t++; return at; }
static size_t AddNo(char* o, size_t at, uint64_t v) { char d[24]; int k = 23; d[k] = 0; do d[--k] = (char)('0' + v % 10); while (v /= 10); return Add(o, at, d + k); }
static size_t AddThree(char* o, size_t at, double v) {    // three places, never negative here
    const uint64_t n = (uint64_t)(v * 1000 + 0.5), r = n % 1000;
    at = AddNo(o, at, n / 1000);
    const char p[5] = { '.', (char)('0' + r / 100), (char)('0' + r / 10 % 10), (char)('0' + r % 10), 0 };
    return Add(o, at, p);
}
static double Way(const double* a, const double* b) { const double x = a[0] - b[0], y = a[1] - b[1], z = a[2] - b[2]; return sqrt(x * x + y * y + z * z); }
static size_t AddLine(char* o, size_t at, const char* name, double v) { at = Add(o, at, name); at = Add(o, at, "\t"); if (v <= -0.0005) { at = Add(o, at, "-"); v = -v; } at = AddThree(o, at, v < 0 ? 0 : v); return Add(o, at, "\n"); }
static bool InGame(uintptr_t p) { return p >= (uintptr_t)ml->game && p < g_end; }
static bool Readable(uintptr_t p, size_t n) {
    MEMORY_BASIC_INFORMATION i;
    return p && VirtualQuery((const void*)p, &i, sizeof i) && i.State == MEM_COMMIT && !(i.Protect & (PAGE_NOACCESS | PAGE_GUARD)) && p + n <= (uintptr_t)i.BaseAddress + i.RegionSize;
}
static uintptr_t Ask(uintptr_t m, uintptr_t what) { return *(const uintptr_t*)(*(const uintptr_t*)m + what); }
static void Meet(uintptr_t m) {                           // once for each vehicle: is all of it where it should be
    g_engine = false; g_gears = 0; g_now = {};
    if (!g_end || !Readable(m, kGear + 4) || !InGame(*(const uintptr_t*)m) || !Readable(*(const uintptr_t*)m, kLoad + 8)) return;
    for (uintptr_t q : { kKind, kCanPark, kLoad }) if (!InGame(Ask(m, q))) return;
    const uintptr_t kind = ((uintptr_t (*)(uintptr_t))Ask(m, kKind))(m);
    if (Readable(kind, kGears + 8)) g_gears = *(const uint64_t*)(kind + kGears);
    g_engine = true;
}
static void Feel(uintptr_t m) {                           // on the game's own thread, between two of its ticks
    if (!g_engine) return;
    Engine e = {};
    e.runs = *(const uint8_t*)(m + kRuns) == 2; e.rpm = *(const float*)(m + kRpm); e.pedal = *(const float*)(m + kPedal);
    e.speed = *(const float*)(m + kSpeed); e.tread = *(const float*)(m + kTread); e.gear = *(const int32_t*)(m + kGear);
    e.load = ((float (*)(uintptr_t))Ask(m, kLoad))(m);
    e.park = ((bool (*)(uintptr_t))Ask(m, kCanPark))(m); e.brake = !*(const uint8_t*)(m + kFree);
    e.geared = g_gears > 1 && g_gears <= 20 && e.gear >= 0 && (uint64_t)e.gear < g_gears;
    // a figure no machine can have means that this one keeps other things there: then none of them is believed
    e.ok = e.rpm >= 0 && e.rpm < 10000 && fabsf(e.pedal) <= 1.01f && fabsf(e.speed) < 200 && fabsf(e.tread) < 200;
    g_now = e;
}
static void Lean(uintptr_t site, uintptr_t m) {
    if (g_ticked - g_leaned < 90) return;
    g_leaned = g_ticked; g_level = false;
    if (!g_engine || !InGame(Ask(m, kParts))) return;
    Bodies b = {};
    ((void (*)(uintptr_t, Bodies*))Ask(m, kParts))(m, &b);
    if (!b.p) return;
    if (b.n) {
        alignas(32) Pose p = {};
        ((void (*)(void*, uintptr_t, uint32_t))(ml->game + kPose))(&p, site + kPhysics, b.p[0]);
        const double up = p.z[1], side = p.x[1];
        if (fabs(up) <= 1.001 && fabs(side) <= 1.001 && fabs(p.y[1]) <= 1.001 && (up || side || p.y[1])) {
            const double deg = 57.29577951308232;
            const double flat = sqrt((double)p.z[0] * p.z[0] + (double)p.z[2] * p.z[2]);
            g_climb = atan2(up, flat) * deg; g_grade = flat > 0 ? up / flat * 100 : 0; g_roll = atan2(side, sqrt(p.x[0] * p.x[0] + p.x[2] * p.x[2])) * deg; g_level = true;
        }
    }
    ((void (*)(void*))(ml->game + kGive))(b.p);
}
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
        if (!still && g_have) {                           // the spot on the map, in whole metres: the mod manager knows the zones
            const double* p = g_at[(g_next + kSpan) % (kSpan + 1)];
            for (int i = 0; i < 3; i += 2) if (fabs(p[i]) < 1e6) {
                n = Add(b, n, i ? "z\t" : "x\t"); if (p[i] <= -0.5) n = Add(b, n, "-");
                n = AddNo(b, n, (uint64_t)(fabs(p[i]) + 0.5)); n = Add(b, n, "\n");
            }
        }
        const Engine& e = g_now;
        if (!still && e.ok) {
            n = AddLine(b, n, "rpm", e.rpm);
            n = AddLine(b, n, "trackSpeed", fabsf(e.tread) * 3.6);
            if (e.runs) {
                if (e.load >= 0 && e.load <= 1.001f) n = AddLine(b, n, "engineLoad", e.load * 100);
                n = AddLine(b, n, "throttle", fabsf(e.pedal) * 100);
                if (e.geared) { n = Add(b, n, "gear\t"); n = AddNo(b, n, e.speed < -0.1f ? 0 : (uint64_t)e.gear + 1); n = Add(b, n, "\n"); }      // 0: backwards
            }
            if (g_level) {
                n = AddLine(b, n, "incline", g_climb); n = AddLine(b, n, "roll", g_roll);
                if (fabs(g_climb) < 60) n = AddLine(b, n, "grade", g_grade);
            }
            if (e.park) { n = Add(b, n, e.brake ? "brake\t1\n" : "brake\t0\n"); }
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
        if (seated) Meet(m); else { g_engine = false; g_now = {}; }
        g_level = false; g_leaned = 0;
        g_wrote = 0;                                      // and said at once
    }
    if (seated) { Feel(m); Lean(site, m); }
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
    if (ml->game && ml->game_id && !strcmp(ml->game_id, kGame)) g_end = (uintptr_t)ml->game + *(const uint32_t*)(ml->game + *(const int32_t*)(ml->game + 0x3C) + 0x50);
    const bool ok = ml->Subscribe(kMod, ML_TICK, (void*)&Tick);
    if (ok) ml->Subscribe(kMod, ML_FRAME, (void*)&Frame);
    ml->Log(kMod, ok ? g_end ? "ON: ready for the dashboard, reading only" : "ON: speed and trip only, the engine readings need another version of the game" : "OFF: this game is not as expected");
    return TRUE;
}
