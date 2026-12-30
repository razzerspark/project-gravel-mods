// Live Dash: what you drive, where it is and how fast it goes, for the mod manager's dashboard on your second screen. By razzerspark.
// Vehicle, speed and trip come from the loader's documented calls only: Controlled, MachineName and PlayerPos, on any version of the game.
// Engine, gear, pedal, track speed and parking brake are read where the game's own printout of a machine reads them ("speed, tread_speed,
// rpm, engine_load, pedal, ... park_brake", its code at 0x116DB64), on the one build this was checked against; on any other they stay out.
// How the ground lies under it comes from the two calls that Host Tools uses to see whether a vehicle has rolled over, on that build only.
// It hooks nothing and changes nothing. The speed is the way the vehicle really went, by the game's own clock of
// 60 ticks a second. Ten times a second it writes one small block to now.txt beside this mod: only while the mod manager wants it.
// Works for whoever drives: the host, a guest, or alone.
#include "game.h"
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
static const uintptr_t kUnbraked = 0x5E9, kSpeed = 0x6DC, kTread = 0x6E0, kPedal = 0x6E8, kRpm = 0xCD0, kRuns = 0xCD4, kGear = 0xCEC;      // on the machine
static const uintptr_t kKind = 0x28, kCanPark = 0xB0, kLoad = 0x2C0, kGears = 0x128, kParts = 0x100;      // questions the machine answers; how many gears its kind has
static uintptr_t g_end;                                   // where the game's program ends in memory; 0: not that build
static uint64_t g_gears;
static bool g_engine;
struct Engine { bool ok, runs, geared, park, brake; float rpm, load, pedal, tread, speed; int gear; };
static Engine g_now;
struct Bodies { uint32_t* p; uint64_t n, room; };
struct Pose { float x[4], y[4], z[4], w[4]; double at[4]; char more[0x60]; };      // the way its three sides point (left, up, ahead), and where it is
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
    e.park = ((bool (*)(uintptr_t))Ask(m, kCanPark))(m); e.brake = !*(const uint8_t*)(m + kUnbraked);
    e.geared = g_gears > 1 && g_gears <= 20 && e.gear >= 0 && (uint64_t)e.gear < g_gears;
    // a figure no machine can have means that this one keeps other things there: then none of them is believed
    e.ok = e.rpm >= 0 && e.rpm < 10000 && fabsf(e.pedal) <= 1.01f && fabsf(e.speed) < 200 && fabsf(e.tread) < 200;
    g_now = e;
}
// How every part of the vehicle stands against its first one, for the moving drawing: a second block behind the first 512 bytes, which
// an older app does not read. The list is the one that Lean has just asked for; nothing of it is kept. Written with ChatGPT Astra for razzerspark.
static char poseText[3900];
static ULONGLONG poseAt;
static uint32_t entry;
static bool Proper(const Pose& p) {
    const float* r[] = {p.x,p.y,p.z};
    for(int i=0;i<3;i++){
        if(!(fabs(p.at[i]) < 1e9)) return false;
        for(int j=0;j<=i;j++){
            double d=0;
            for(int k=0;k<3;k++) d+=double(r[i][k])*r[j][k];
            if(!(fabs(d-(i==j?1:0)) < .002)) return false;
        }
    }
    return (p.x[0]*p.y[1]-p.x[1]*p.y[0])*p.z[2]+(p.x[1]*p.y[2]-p.x[2]*p.y[1])*p.z[0]+(p.x[2]*p.y[0]-p.x[0]*p.y[2])*p.z[1]>.995;
}
static void Capture(uintptr_t site,const Bodies& b,const Pose& first){
    if(!Proper(first)||b.n>24||!Readable((uintptr_t)b.p,b.n*sizeof(uint32_t))) return;
    const float* a[]={first.x,first.y,first.z};
    size_t used=0;
    auto field=[&](double x,bool start){
        if(!(fabs(x)<=500)||used+16>=sizeof poseText)return false;
        poseText[used++]=start?'\t':' ';
        int k=int(x*1000+(x<0?-.5:.5));
        if(k<0){poseText[used++]='-';k=-k;}
        char digits[12];int i=0;
        do{digits[i++]=char('0'+k%10);k/=10;}while(k);
        while(i)poseText[used++]=digits[--i];
        return true;
    };
    for(int i=0;i<3;i++)if(!field(a[i][1],!i))return;
    for(uint64_t k=1;k<b.n;k++){
        for(uint64_t j=0;j<k;j++)if(b.p[j]==b.p[k])return;
        alignas(32) Pose q={};
        ((void (*)(void*, uintptr_t, uint32_t))(ml->game+kPose))(&q,site+kPhysics,b.p[k]);
        if(!Proper(q)||Way(q.at,first.at)>499)return;
        const float* r[]={q.x,q.y,q.z};
        for(int j=-1;j<3;j++)for(int i=0;i<3;i++){
            double d=0;
            for(int u=0;u<3;u++)d+=a[i][u]*(j<0?q.at[u]-first.at[u]:double(r[j][u]));
            if(!field(d,j<0&&!i))return;
        }
    }
    poseText[used]=0;poseAt=g_ticked;
}
static void Lean(uintptr_t site, uintptr_t m) {
    if (g_ticked - g_leaned < 100) return;
    poseAt = 0; g_leaned = g_ticked; g_level = false;
    if (!g_engine || !InGame(Ask(m, kParts))) return;
    Bodies b = {};
    ((void (*)(uintptr_t, Bodies*))Ask(m, kParts))(m, &b);
    if (!b.p) return;
    if (b.n && Readable((uintptr_t)b.p,sizeof(uint32_t))) {
        alignas(32) Pose p = {};
        ((void (*)(void*, uintptr_t, uint32_t))(ml->game + kPose))(&p, site + kPhysics, b.p[0]);
        Capture(site,b,p);
        const double up = p.z[1], side = p.x[1];
        if (fabs(up) <= 1.001 && fabs(side) <= 1.001 && fabs(p.y[1]) <= 1.001 && (up || side || p.y[1])) {
            const double deg = 57.29577951308232;
            const double flat = sqrt((double)p.z[0] * p.z[0] + (double)p.z[2] * p.z[2]);
            g_climb = atan2(up, flat) * deg; g_grade = flat > 0 ? up / flat * 100 : 0; g_roll = atan2(side, sqrt(p.x[0] * p.x[0] + p.x[2] * p.x[2])) * deg; g_level = true;
        }
    }
    ((void (*)(void*))(ml->game + kFree))(b.p);
}
// ---- what this kind of machine can say of itself: load, joints, blade, grade hold. All of it stands in the game's own printout of a
// machine too ("hauler tip gate payload_kg", "joints slew boom stick bucket", "joints lift pitch angle tilt", "bed load_kg",
// "grade_hold ... y ... offset", its code at 0x116DD4E to 0x116EE47 and 0x1172116), read from the same places. Angles are kept in radians.
enum Kind { kPlain, kDigger, kDozer, kLoader, kHauler, kHook, kRoller, kFormat };      // kFormat: made in the game's mod format
static Kind g_kind;
typedef uintptr_t (*FindFn)(uintptr_t site, uintptr_t machine);                          // the machine itself, if it is one of that kind
static const uintptr_t kHold = 0x270, kTip = 0x1E0;
static char g_more[1024];
static size_t g_mores;
static void Sort(uintptr_t site, uintptr_t m) {
    static const struct { uint32_t find; Kind kind; } kinds[] = { { kIsDigger, kDigger }, { kIsDozer, kDozer }, { kIsLoader, kLoader }, { kIsHauler, kHauler }, { kIsHook, kHook }, { kIsRoller, kRoller } };
    g_kind = kPlain;
    if (!g_engine || !Readable(m, 0x1C20)) return;
    if (*(const uintptr_t*)m == (uintptr_t)ml->game + kFormatTable) { if (Readable(m, 0x1F68)) g_kind = kFormat; return; }
    for (auto& k : kinds) if (((FindFn)(ml->game + k.find))(site, m) == m) { g_kind = k.kind; return; }
}
static void Say(const char* name, double v, double least, double most) {                 // a figure that cannot be is not said
    if (!(v >= least && v <= most) || g_mores + 64 > sizeof g_more) return;
    char t[kBlock];
    const size_t n = AddLine(t, 0, name, v);
    memcpy(g_more + g_mores, t, n); g_mores += n;
}
// ---- the grade sticks. The game has eight groups of them, in the order of its own list of names: Red, Blue, Yellow, Green, Black, Purple,
// Pink, Cyan. Where the hold is switched on (its code at 0xD2BDB0) a machine keeps what it follows: +0x5F4 says level or sticks, +0x5F8 which
// group, +0x5F0 the height wanted under the edge now, +0x60C the group picked on the wheel (-1 the nearest, -2 level). How far the edge
// is off is worked out as the game does it for its own scripts (0x1E2200): height wanted + offset - height of the edge.
static const uintptr_t kEdge = 0x278, kSticks = 0x1650;     // where its edge is: (machine, out), it only works that out; the eight groups on the site
struct Edge { double at[4]; float way[4], wide, more[23]; };
static void Grade(uintptr_t m, bool on) {
    const auto F = [m](uintptr_t at) { return (double)*(const float*)(m + at); };
    const bool level = *(const uint8_t*)(m + 0x5F4) != 0;
    const int32_t group = *(const int32_t*)(m + (on ? 0x5F8 : 0x60C));
    Say("gradeMode", !on ? 0 : level ? 2 : 1, 0, 2);
    if (!(on && level) && group >= 0 && group < 8) Say("gradeGroup", group, 0, 7);
    if (!on || !InGame(Ask(m, kEdge))) return;
    alignas(32) Edge e = {};
    if (!(((uintptr_t (*)(uintptr_t, void*))Ask(m, kEdge))(m, &e) & 255)) return;
    const double off = e.at[1] - (F(0x5F0) + F(0x608));     // above: too high, cut. Below: fill
    Say("gradeDiff", off, -50, 50);
    const double flat = sqrt((double)e.way[0] * e.way[0] + (double)e.way[2] * e.way[2]);
    if (!(flat > 0.1)) return;                              // it stands on end
    const double want = (e.way[0] * F(0x600) + e.way[2] * F(0x604)) / flat;
    Say("gradeTilt", fabs((atan2(e.way[1], flat) - atan2(want, 1)) * 57.29577951308232), 0, 180);
}
static void Sticks(uintptr_t site) {                        // the nearest one of all groups, for whoever has no blade too
    if (!g_have || !Readable(site + kSticks, 8 * 0x20)) return;
    const double* p = g_at[(g_next + kSpan) % (kSpan + 1)];
    double best = 500; int group = -1;
    for (int k = 0; k < 8; k++) {
        const uintptr_t list = *(const uintptr_t*)(site + kSticks + k * 0x20 + 8);
        const uint64_t n = *(const uint64_t*)(site + kSticks + k * 0x20 + 16);
        if (!n || n > 4096 || !Readable(list, n * 0x18)) continue;
        for (uint64_t i = 0; i < n; i++) {
            const float* s = (const float*)(list + i * 0x18);
            const double x = s[0] - p[0], z = s[1] - p[2], d = sqrt(x * x + z * z);
            if (d < best) { best = d; group = k; }
        }
    }
    if (group >= 0) { Say("nearGroup", group, 0, 7); Say("nearSticks", best, 0, 500); }
}
static void More(uintptr_t site, uintptr_t m) {
    g_mores = 0;
    if (!g_engine || !g_now.ok) return;
    const auto F = [m](uintptr_t at) { return (double)*(const float*)(m + at); };
    const auto Turn = [&](const char* name, uintptr_t at) { Say(name, F(at) * 57.29577951308232, -720, 720); };
    const char* kind = "";
    switch (g_kind) {
    case kDigger: kind = "excavator"; Turn("boomAngle", 0x1868); Turn("stickAngle", 0x186C); Turn("bucketTurn", 0x1870); Turn("slewAngle", 0x1864); break;
    case kDozer: kind = "dozer"; Turn("bladeLift", 0x1C10); Turn("bladePitch", 0x1C14); Turn("bladeTurn", 0x1C18); Turn("bladeTilt", 0x1C1C); break;
    case kLoader: kind = "large_loader"; Turn("armAngle", 0x13B4); Turn("bucketTurn", 0x13B8); Turn("bend", 0x13B0); break;
    case kHauler: kind = "hauler"; Say("payloadTonnes", F(0x140C) / 1000, 0, 2000); Turn("bedAngle", 0x13F4); Turn("gateAngle", 0x1204); break;
    case kHook: kind = "hooklift"; Turn("bedAngle", 0x1204); Turn("hookSwing", 0x1208); Say("hookSlide", F(0x120C), -50, 50); Say("hookLocked", *(const uint8_t*)(m + 0x1210) != 0, 0, 1); break;
    case kRoller: kind = "compactor"; Say("vibration", *(const uint8_t*)(m + 0x1188) != 0, 0, 1); break;
    case kFormat: {
        const uintptr_t plan = *(const uintptr_t*)(m + 0x1D70);
        if (Readable(plan, 0xBE1) && *(const uint8_t*)(plan + 0xBE0)) {                 // it has a bed
            const int32_t bed = *(const int32_t*)(m + 0x1F00);
            const uintptr_t list = *(const uintptr_t*)(site + kLoads); const uint64_t beds = *(const uint64_t*)(site + kLoads + 8);
            if (bed >= 0 && (uint64_t)bed < beds && beds < 100000 && Readable(list + (uintptr_t)bed * 4, 4)) Say("payloadTonnes", (double)*(const float*)(list + (uintptr_t)bed * 4) / 1000, 0, 2000);
            if (InGame(Ask(m, kTip))) { alignas(32) unsigned char t[64] = {}; ((void (*)(void*, uintptr_t))Ask(m, kTip))(t, m); if (t[0x14]) Say("bedAngle", (double)*(const float*)t * 57.29577951308232, -360, 360); }
        }
        break; }
    default: break;
    }
    if (InGame(Ask(m, kHold)) && ((uintptr_t (*)(uintptr_t))Ask(m, kHold))(m)) {
        const bool on = *(const uint8_t*)(m + 0x5EC) && g_now.runs;
        Say("holdGrade", on, 0, 1); Say("tiltLock", *(const uint8_t*)(m + 0x5FC) != 0, 0, 1);
        if (on) { Say("holdHeight", F(0x5F0), -5000, 9000); Say("holdOffset", F(0x608), -100, 100); }
        Grade(m, on);
    }
    Sticks(site);
    if (*kind && g_mores + 32 < sizeof g_more) { g_mores += Add(g_more + g_mores, 0, "kind\t"); g_mores += Add(g_more + g_mores, 0, kind); g_mores += Add(g_more + g_mores, 0, "\n"); }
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
    char b[kBlock + 4096 + 1536];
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
    // The legacy reader stops at byte 512. Both ends identify the same snapshot.
    memset(b+kBlock,' ',4096 + 1536);
    if (!still && g_seated && g_mores) {                  // third block: the load and the joints, one to a line
        char* more = b + kBlock + 4096;
        size_t a = Add(more, 0, "more1\t"); a = AddNo(more, a, g_count); a = Add(more, a, "\n");
        memcpy(more + a, g_more, g_mores); a += g_mores;
        a += Add(more + a, 0, "end\t"); a += AddNo(more + a, 0, g_count); Add(more + a, 0, "\n");
    }
    if(!still && g_seated && poseAt && now-poseAt<=150){
        char* tail=b+kBlock;
        size_t a=Add(tail,0,"parts1\t");
        a=AddNo(tail,a,g_count);a=Add(tail,a,"\t");a=AddNo(tail,a,ms);
        a=Add(tail,a,"\t");a=AddNo(tail,a,entry);a=Add(tail,a,"\nt\t");
        a=AddNo(tail,a,poseAt);
        size_t len=strlen(poseText);
        memcpy(tail+a,poseText,len);a+=len;
        a+=Add(tail+a,0,"\nend\t");a+=AddNo(tail+a,0,g_count);a+=Add(tail+a,0,"\t");a+=AddNo(tail+a,0,ms);
    }
    DWORD put = 0;
    if (SetFilePointer(g_file, 0, nullptr, FILE_BEGIN) != 0 || !WriteFile(g_file, b, sizeof b, &put, nullptr) || put != sizeof b) Shut();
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
        g_mores = 0; g_kind = kPlain;
        if (seated) { Meet(m); Sort(site, m); } else { g_engine = false; g_now = {}; }
        g_level = false; g_leaned = poseAt = 0; ++entry;
        g_wrote = 0;                                      // and said at once
    }
    if (seated) { Feel(m); if (g_ticked - g_leaned >= 100) More(site, m); Lean(site, m); }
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
    if (ml->game && ml->game_id && !strcmp(ml->game_id, kGameBuild)) g_end = (uintptr_t)ml->game + *(const uint32_t*)(ml->game + *(const int32_t*)(ml->game + 0x3C) + 0x50);
    const bool ok = ml->Subscribe(kMod, ML_TICK, (void*)&Tick);
    if (ok) ml->Subscribe(kMod, ML_FRAME, (void*)&Frame);
    ml->Log(kMod, ok ? g_end ? "ON: ready for the dashboard, reading only" : "ON: speed and trip only, the engine readings need another version of the game" : "OFF: this game is not as expected");
    return TRUE;
}
