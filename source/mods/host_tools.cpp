// Host Tools: what is going on in the game you host, and a lockdown. By razzerspark.
// Once every two seconds it reads the game's own lists of players and vehicles and writes them to live.txt beside this mod,
// for the mod manager to show. It changes nothing there. In a lockdown the game's own checks say no to every guest: the order
// check for a new vehicle and the "may it go" check for sending one back, so the guest is told why. Guests need nothing.
// The same two checks hold the host's limits (how many vehicles may be out) and protect vehicles from being sent back.
// The mod manager can also ask for vehicles to be sent back (orders.txt) and name places where guests cannot spawn (zones.txt).
// It can also ask for one to be set upright on the nearest clear ground, or beside the station, both with the game's own calls; and it
// can say something to the guests: the game shows a guest what the host answers, and this is such an answer. Guests need nothing for it.
// What each guest may do goes by their Steam account, which the game takes from the Steam connection itself: see players.txt below.
#include "game.h"
#include "modloader.h"
#include <string.h>
#include <math.h>

static const char kMod[] = "host_tools";
static const char kLocked[] = "the host has locked spawning for now";
static const char kKept[] = "the host has protected this one";
static const char kStay[] = "the host has locked this for now";
static const uint64_t kStock = 34;                        // how many rows are the game's own
struct GameText { const char* p; uint64_t n; };
struct Row { const char *id, *name, *low; uint64_t type; };
struct Span { const Row* p; uint64_t n; };
struct Person { int player; int pad; GameText name; char rest[0x10]; };
static_assert(sizeof(Person) == 0x28 && sizeof(Row) == 0x20, "the game's layouts");
typedef const char* (*CheckFn)(uintptr_t site, int player, const GameText* row);
typedef const char* (*MayGoFn)(uintptr_t site, int player, int machine);
typedef bool (*SendBackFn)(uintptr_t site, int player, int machine, int agreed);
typedef bool (*InUseFn)(uintptr_t site, uint64_t machine);
typedef const GameText* (*RowFn)(uintptr_t site, uint64_t machine);
typedef void* (*CatalogFn)(Span* out);
typedef void* (*WhereFn)(double* out, uintptr_t machine);
struct Bodies { uint32_t* p; uint64_t n, room; };
struct Size { float minX, maxX, minZ, maxZ, high; int pad; Bodies bodies; };
struct Pose { float x[4], y[4], z[4], w[4]; double at[4]; char more[0x60]; };
static_assert(sizeof(Size) == 0x30, "the game's layout");
typedef const char* (*MayMoveFn)(uintptr_t site, uint64_t machine);
typedef bool (*SizeFn)(uintptr_t site, uint64_t machine, int world, Size* out);
typedef bool (*SearchFn)(uintptr_t site, const Size* size, float x, float z, float yaw, float turn, float from, float to, float* outX, float* outZ, int vehicle);
typedef void (*PutFn)(uintptr_t site, uint64_t machine, float x, float z, float yaw, void* none);
typedef const char* (*StationFn)(uintptr_t site, uint64_t machine, uintptr_t walker);
typedef void* (*PoseFn)(void* out, uintptr_t physics, uint32_t body);
typedef void (*FreeFn)(void* p);
typedef void (*AnswerFn)(uintptr_t site, int kind, int player, int machine, const GameText* row, const char* why);

static const MLApi* ml;
static CheckFn g_order;
static MayGoFn g_mayGo;
#include "host_card.h"
#include "game_map.h"
#include "zone_shape.h"
template <class F> static F Game(uint32_t rva) { return (F)((uintptr_t)ml->game + rva); }
static bool On(const char* name) {
    char v[16] = "";
    ml->Setting(kMod, name, v, sizeof v);
    return !_stricmp(v, "true") || !_stricmp(v, "on") || !_stricmp(v, "yes") || !strcmp(v, "1");
}
static int Num(const char* name, int most) {              // a whole number, read live; 0 = no limit
    char v[16] = "";
    ml->Setting(kMod, name, v, sizeof v);
    const char* p = v;
    while (*p == ' ') p++;
    int n = 0;
    while (*p >= '0' && *p <= '9' && n < 10000) n = n * 10 + *p++ - '0';
    return n > most ? most : n;
}
static uint64_t Hash(const char* t, size_t n) {           // letter case does not count
    uint64_t h = 1469598103934665603ull;
    for (size_t i = 0; i < n; i++) { unsigned char c = (unsigned char)t[i]; if (c >= 'A' && c <= 'Z') c += 32; h = (h ^ c) * 1099511628211ull; }
    return h;
}
static bool Guest() { int me = 0; return ml->Session(&me) && me != 0; }
static int Me() { int me = 0; ml->Session(&me); return me; }

// ---- small text helpers
static size_t Add(char* out, size_t n, size_t at, const char* t) { while (*t && at + 1 < n) out[at++] = *t++; out[at] = 0; return at; }
static size_t AddCut(char* out, size_t n, size_t at, const char* t, size_t len, size_t most) {   // at most `most` bytes, whole letters only
    if (len > most) { len = most; while (len && ((unsigned char)t[len] & 0xC0) == 0x80) len--; }
    for (size_t i = 0; i < len && at + 1 < n; i++) out[at++] = (unsigned char)t[i] < 32 ? ' ' : t[i];
    out[at] = 0;
    return at;
}
static size_t AddNo(char* out, size_t n, size_t at, uint64_t v) {
    char d[24]; int k = 24;
    d[--k] = 0;
    do d[--k] = (char)('0' + v % 10); while (v /= 10);
    return Add(out, n, at, d + k);
}
static size_t AddInt(char* out, size_t n, size_t at, int64_t v) { if (v < 0) { at = Add(out, n, at, "-"); v = -v; } return AddNo(out, n, at, (uint64_t)v); }

// ---- the game's lists
static uintptr_t MachineAt(uintptr_t site, int64_t number) {
    const uintptr_t* list = *(const uintptr_t* const*)(site + kMachines);
    return list && number >= 0 && (uint64_t)number < *(const uint64_t*)(site + kMachineCount) ? list[number] : 0;
}
static int OwnerOf(uintptr_t site, int number) {          // -1: nobody's
    const unsigned char* owner = *(const unsigned char* const*)(site + kOwners);
    return owner ? (int)owner[number] - 1 : -1;
}
static int DriverOf(uintptr_t site, int number) {         // the player whose game moves it: its driver's, while somebody is in it
    const int* who = *(const int* const*)(site + kMovedBy);
    return who ? who[number] : -1;
}
// Who sits at the wheel, -1 for nobody. Not the same as DriverOf with somebody in it: a parked vehicle belongs to the host's game and one that
// was just left to whoever left it, and a passenger counts as somebody in it as well. So it is the game's own mark for a taken seat that counts.
static int AtWheel(uintptr_t site, int number) {
    const int who = DriverOf(site, number);
    if (who < 0 || who > 7) return -1;
    if (who == *(const int*)(site + kMyNumber)) return *(const int*)(site + kMyState) == 2 && *(const int*)(site + kMySeat) == number ? who : -1;
    const uint8_t* taken = *(const uint8_t* const*)(site + kSeated);
    return taken && taken[number] ? who : -1;
}
static uint64_t SteamOf(uintptr_t site, int player) {     // from the Steam connection itself, as the game's own ban uses it; 0 for the host
    return player >= 0 && player < 8 ? *(const uint64_t*)(site + kSteamIds + 8 * (size_t)player) : 0;
}
static void Where(uintptr_t machine, double* out) {
    alignas(32) double p[8] = {};
    const uintptr_t* table = *(const uintptr_t* const*)machine;
    ((WhereFn)table[0xF0 / 8])(p, machine);
    out[0] = p[0]; out[1] = p[1]; out[2] = p[2];
}
static int Upright(uintptr_t site, uintptr_t machine) {   // 100 stands, 0 lies on its side, -100 is upside down
    Bodies b = {};
    const uintptr_t* table = *(const uintptr_t* const*)machine;
    ((void (*)(uintptr_t, Bodies*))table[0x100 / 8])(machine, &b);
    int up = 100;
    if (b.p && b.n) {
        alignas(32) Pose p = {};
        Game<PoseFn>(kPose)(&p, site + kPhysics, b.p[0]);
        up = (int)(p.y[1] * 100);
    }
    if (b.p) Game<FreeFn>(kFree)(b.p);
    return up;
}
static void NameOf(uintptr_t site, int player, char* out, size_t n) {
    const char no[2] = { (char)(player >= 0 && player <= 9 ? '0' + player : '?'), 0 };
    Add(out, n, Add(out, n, 0, "Player "), no);
    const Person* p = *(const Person* const*)(site + kRoster);
    const uint64_t count = *(const uint64_t*)(site + kRosterCount);
    if (!p || count > 64) return;
    for (uint64_t i = 0; i < count; i++)
        if (p[i].player == player && p[i].name.p && p[i].name.n && p[i].name.n <= 256) { AddCut(out, n, 0, p[i].name.p, (size_t)p[i].name.n, 32); return; }
}
static const Row* RowNamed(const Span& c, const GameText* id, bool* own) {
    if (!id || !id->p || !c.p || c.n > 4096) return nullptr;
    for (uint64_t i = 0; i < c.n; i++) {
        const uint16_t t = (uint16_t)c.p[i].type;
        if ((t != 0x100 && t != 0x102) || !c.p[i].id || strlen(c.p[i].id) != id->n || memcmp(c.p[i].id, id->p, (size_t)id->n)) continue;
        if (own) *own = i < kStock;
        return &c.p[i];
    }
    return nullptr;
}
static const char* Shown(const Row* r) { return r->name && *r->name ? r->name : r->id; }

// ---- live.txt: one line a player and one a vehicle, tabs between, "end" last so that half a file is never taken for a whole one
struct Seen { uintptr_t machine; ULONGLONG first, used; double at[3]; uint32_t serial; };
static const int kMost = 1024;
static Seen g_seen[kMost];
static ULONGLONG g_joined[8], g_since;
static uint64_t g_who[8];
static char g_name[8][41];                                 // so that a note can say who left
static char g_bad[128];                                   // who was refused last, for the card
static ULONGLONG g_badAt;
static int g_people, g_fleet;
static uint64_t g_minutes;
static uintptr_t g_site;
static uint32_t g_serial;                                 // each vehicle gets its own number, never used twice while the game runs
static uint64_t g_run;                                    // and this start of the game too, so that yesterday's numbers mean nothing
static wchar_t g_live[MAX_PATH + 32], g_new[MAX_PATH + 32], g_keepFile[MAX_PATH + 32], g_limitFile[MAX_PATH + 32], g_playerFile[MAX_PATH + 32], g_orderFile[MAX_PATH + 32], g_welcomeFile[MAX_PATH + 32], g_zoneFile[MAX_PATH + 32], g_kindFile[MAX_PATH + 32];
static char g_text[512 * 1024];
static char g_shown[96];                                  // for the host's display: "3 players, 8 vehicles, 1 h 5 min"
static bool g_blank;                                      // the file already says that there is nothing to show

// ---- small files from the mod manager, read again when they are saved
struct Limit { uint64_t id; int most; };
static Limit g_limit[512];
static int g_limits, g_kepts, g_types, g_typed;
struct Type { uint64_t id; int most; char name[33]; };     // "=Excavators <tab> 3", and "excavator <tab> @Excavators" for each that is one
static Type g_type[32];
static struct { uint64_t vehicle, type; } g_typeOf[2048];
static uint32_t g_kept[256];
static uint64_t g_keepKind[512];                          // keep.txt: every vehicle of these kinds is protected, one id a line, "end" last
static int g_keepKinds;
// players.txt: "guest <tab> what they may <tab> most vehicles" for everybody who is not named, and one line for each Steam account
// that is: "76561... <tab> what they may <tab> most vehicles <tab> no spawning until (Unix time, 0 = no ban) <tab> only in this start of the game
// <tab> their own Q vehicle <tab> their list", the last two may be empty; "not <tab> list <tab> vehicle" for each that a list does not allow; "end" last
enum { kMaySpawn = 1, kMayQ = 2, kMayMods = 4, kMayInLock = 8, kNoLimits = 16, kInZones = 32 };
static const uint64_t kForGood = 9999999999ull;
struct Rights { uint64_t steam, until, run; int may, most, list; char q[64]; };
static Rights g_guest = { 0, 0, 0, kMaySpawn | kMayQ | kMayMods, 0, 0, "" }, g_player[1024];
struct Not { uint64_t id; int list; };
static Not g_not[8192];
static int g_nots;
static int g_players;
// orders.txt: "run <tab> this start of the game", then the numbers of vehicles to send back, "right <tab> number" to set one upright or
// "station <tab> number" to put it beside the station; done one by one, with the game's own checks.
// zones.txt: the same first line, then "zone <tab> x <tab> z <tab> metres <tab> name": no spawning for guests who stand in there. "end" last.
// "light <tab> x <tab> z <tab> metres <tab> name": only light vehicles there, and "small <tab> vehicle" for each that is one.
static shape::Points g_corners;                           // of all zones with corners; "from" and "n" in a zone say which are its own, n = 0: a circle
struct Zone { double x, z, r; int from, n; bool light; char name[41]; };
static Zone g_zone[64];
static uint64_t g_small[512];
static int g_zones, g_smalls, g_lights, g_orders;
enum { kBack, kRight, kToStation };
static struct { uint32_t serial; int what; } g_orderOf[128];
// "kick <tab> player <tab> Steam account" in orders.txt: that player is sent out of the game with the game's own kick, if it is still the same one
static struct { int player; uint64_t steam; ULONGLONG until; } g_kick;
static bool g_canKick;
// "say <tab> player, -1 for all <tab> text" in orders.txt too. A guest sees a line for five seconds, so it is said three times: the
// same line again only stays longer. welcome.txt: "welcome <tab> text" for everybody who joins.
struct Say { char text[176]; ULONGLONG next; int left; };
static Say g_say[8];
// zones.txt also has "area <tab> x <tab> z <tab> metres <tab> name" for every zone, whatever may be spawned there: whoever comes into one
// is told its name, exactly as the host wrote it. A guest needs nothing installed for that: it is the game's own line of text.
struct Area { double x, z, r; int from, n, stay; uint64_t id; char name[151]; };
static Area g_area[64];
static int g_areas;
template <class T> static bool Inside(const T& a, double x, double z, double slack) {
    if (a.n) return shape::In(g_corners.at + a.from, a.n, x, z, slack);
    x -= a.x; z -= a.z;
    return x * x + z * z <= (a.r + slack) * (a.r + slack);
}
static uint64_t g_inside[8];                              // one bit for each area that a player is in
static ULONGLONG g_lookAt;
// "stay <tab> seconds" in front of an area or a shape: its name stays that long, for as long as the player is inside. Without it: five seconds, as ever.
// It is the same line said again before it fades, so it only stays. Never over anything else that is said, and at most once a minute for the same zone.
static const int kUsual = 5, kLongest = 30;
static struct { char text[176]; ULONGLONG until, next, last; uint64_t id; int stay; } g_spot[8];      // next: when it is said again, 0: it is not; last: for the last time
static struct { uint64_t id; ULONGLONG at; } g_long[8][4];
static int Stay(int p, const Area& a, ULONGLONG now) {     // how long this player gets to read it now
    if (a.stay <= kUsual) return kUsual;
    int old = 0;
    for (int i = 0; i < 4; i++) {
        if (g_long[p][i].id == a.id && now - g_long[p][i].at < 60000) return kUsual;
        if (g_long[p][i].at < g_long[p][old].at) old = i;
    }
    g_long[p][old] = { a.id, now };
    return a.stay;
}
// fleet.txt: "run" as above, then "no <tab> vehicle <tab> what it is called", like "EX01": told to whoever gets in at the wheel.
struct Call { uint32_t serial; char name[80]; };
static Call g_call[512];
static int g_calls;
static bool g_numbered;                                   // the mod manager gave out numbers since this start of the game
static uint32_t g_wheel[8];                               // the vehicle that each player was told about last, while still in it
static struct { uint32_t serial; ULONGLONG since, gone; } g_got[8];
static struct { char text[176]; ULONGLONG until; } g_ride[8];
static wchar_t g_fleetFile[MAX_PATH], g_mapFile[MAX_PATH];
static char g_welcome[176];
static bool Changed(const wchar_t* path, uint64_t& stamp) {
    WIN32_FILE_ATTRIBUTE_DATA a = {};
    uint64_t now = 0;
    if (GetFileAttributesExW(path, GetFileExInfoStandard, &a)) now = ((((uint64_t)a.ftLastWriteTime.dwHighDateTime << 32) | a.ftLastWriteTime.dwLowDateTime) ^ ((uint64_t)a.nFileSizeLow << 40)) | 1;
    if (now == stamp) return false;
    stamp = now;
    return true;
}
static size_t Read(const wchar_t* path) {
    HANDLE f = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, nullptr, OPEN_EXISTING, 0, nullptr);
    if (f == INVALID_HANDLE_VALUE) return 0;
    DWORD n = 0;
    if (!ReadFile(f, g_text, (DWORD)sizeof g_text - 1, &n, nullptr)) n = 0;
    CloseHandle(f);
    g_text[n] = 0;
    return n;
}
static uint64_t Digits(const char* t, const char* end) { uint64_t v = 0; while (t < end && *t >= '0' && *t <= '9') v = v * 10 + (uint64_t)(*t++ - '0'); return v; }
template <class F> static void Lines(size_t n, F each) {   // each(start, tab or end, end)
    for (size_t i = 0, from = 0; i <= n; i++) {
        if (i < n && g_text[i] != '\n' && g_text[i] != '\r') continue;
        const char *a = g_text + from, *b = g_text + i, *c = a;
        while (c < b && *c != '\t') c++;
        if (b > a) each(a, c, b);
        from = i + 1;
    }
}
static bool Whole(size_t n) {                             // the last line is there, so all of it is
    while (n && (g_text[n - 1] == '\r' || g_text[n - 1] == '\n')) n--;
    return n >= 3 && !memcmp(g_text + n - 3, "end", 3);
}
static int64_t Signed(const char* t, const char* end) { const bool minus = t < end && *t == '-'; const int64_t v = (int64_t)Digits(t + minus, end); return minus ? -v : v; }
static void Tell(int player, const char* text, size_t len, ULONGLONG when) {
    if (player < 0 || player > 7 || !len) return;
    AddCut(g_say[player].text, sizeof g_say[player].text, Add(g_say[player].text, sizeof g_say[player].text, 0, "Host: "), text, len, 160);
    g_say[player].next = when; g_say[player].left = 3;
}
static void Calls() {                                     // the numbers, from the mod manager
    static uint64_t calls;
    static bool mine;
    if (Changed(g_fleetFile, calls)) {
        const size_t n = Read(g_fleetFile);
        if (calls && !Whole(n)) calls = 2;
        else {
            mine = false; g_calls = 0; g_numbered = false;
            Lines(n, [](const char* a, const char* tab, const char* end) {
                if (tab - a == 3 && !memcmp(a, "run", 3)) { g_numbered = mine = Digits(tab + 1, end) == g_run; return; }
                if (!mine || g_calls >= 512 || tab - a != 2 || memcmp(a, "no", 2) || tab == end) return;
                const char* text = tab + 1;
                while (text < end && *text != '\t') text++;
                if (text + 1 >= end) return;
                Call& c = g_call[g_calls++];
                c.serial = (uint32_t)Digits(tab + 1, text);
                AddCut(c.name, sizeof c.name, 0, text + 1, (size_t)(end - text - 1), 79);
            });
        }
    }
}
static void Files() {
    static uint64_t orders, zones, hello;
    static int stay;
    static bool mine;
    if (Changed(g_orderFile, orders)) {
        const size_t n = Read(g_orderFile);
        if (orders && !Whole(n)) orders = 2;              // half of it: look again
        else {
            mine = false;
            Lines(n, [](const char* a, const char* tab, const char* end) {
                const size_t k = (size_t)(tab - a);
                if (tab != end && k == 3 && !memcmp(a, "run", 3)) { mine = Digits(tab + 1, end) == g_run; return; }
                if (!mine) return;
                if (tab == end) { if (*a >= '0' && *a <= '9' && g_orders < 128) g_orderOf[g_orders++] = { (uint32_t)Digits(a, end), kBack }; return; }
                const int what = k == 5 && !memcmp(a, "right", 5) ? kRight : k == 7 && !memcmp(a, "station", 7) ? kToStation : kBack;
                if (what != kBack) { if (g_orders < 128) g_orderOf[g_orders++] = { (uint32_t)Digits(tab + 1, end), what }; return; }
                if (k == 4 && !memcmp(a, "kick", 4)) {
                    const char* who = tab + 1;
                    while (who < end && *who != '\t') who++;
                    if (who < end && who == tab + 2) g_kick = { tab[1] - '0', Digits(who + 1, end), GetTickCount64() + 5000 };
                    return;
                }
                if (k != 3 || memcmp(a, "say", 3)) return;
                const char* text = tab + 1;
                while (text < end && *text != '\t') text++;
                if (text >= end) return;
                const int64_t who = Signed(tab + 1, text);
                for (int p = 0; p < 8; p++) if (p != Me() && (who < 0 || who == p)) Tell(p, text + 1, (size_t)(end - text - 1), 0);
                char said[161];
                AddCut(said, sizeof said, 0, text + 1, (size_t)(end - text - 1), 160);
                ml->Log(kMod, who < 0 ? "said to everybody: %s" : "said to one player: %s", said);
            });
        }
    }
    if (Changed(g_zoneFile, zones)) {
        const size_t n = Read(g_zoneFile);
        if (zones && !Whole(n)) zones = 2;
        else {
            static Area old[64];
            const int olds = g_areas;
            memcpy(old, g_area, sizeof old);
            mine = false; g_zones = g_smalls = g_lights = g_areas = g_corners.used = stay = 0;
            Lines(n, [](const char* a, const char* tab, const char* end) {
                if (tab - a == 3 && !memcmp(a, "run", 3)) { mine = Digits(tab + 1, end) == g_run; return; }
                if (!mine) return;
                const bool light = tab - a == 5 && !memcmp(a, "light", 5);
                if (tab - a == 4 && !memcmp(a, "stay", 4)) { const uint64_t v = tab < end ? Digits(tab + 1, end) : 0; stay = v > (uint64_t)kLongest ? kLongest : (int)v; return; }
                const int stays = stay;
                stay = 0;
                if (tab - a == 5 && !memcmp(a, "shape", 5)) {
                    const char* f[3] = {};
                    int j = 0;
                    for (const char* p = tab; p < end && j < 3; p++) if (*p == '\t') f[j++] = p + 1;
                    if (j < 3 || f[2] >= end || *f[0] < '0' || *f[0] > '2' || f[1] != f[0] + 2 || g_areas >= 64) return;
                    const int from = g_corners.used, n = shape::Read(f[1], f[2] - 1, g_corners);
                    if (!n) return;
                    Area& r = g_area[g_areas++];
                    r.x = r.z = 0; r.from = from; r.n = n; r.stay = stays; r.r = shape::Radius(g_corners.at + from, n);
                    AddCut(r.name, sizeof r.name, 0, f[2], (size_t)(end - f[2]), 150);
                    r.id = Hash(f[1], (size_t)(end - f[1]));
                    for (const char* c = r.name; *c; c++) r.id = (r.id ^ (unsigned char)*c) * 1099511628211ull;
                    if (*f[0] == '2' || g_zones >= 64) return;
                    Zone& z = g_zone[g_zones++];
                    z.x = z.z = 0; z.r = r.r; z.from = from; z.n = n; z.light = *f[0] == '1'; g_lights += z.light;
                    AddCut(z.name, sizeof z.name, 0, f[2], (size_t)(end - f[2]), 40);
                    return;
                }
                if (tab - a == 4 && !memcmp(a, "area", 4) && g_areas < 64) {
                    const char* f[4] = {};
                    int j = 0;
                    for (const char* p = tab; p < end && j < 4; p++) if (*p == '\t') f[j++] = p + 1;
                    Area& r = g_area[g_areas];
                    if (j < 4 || f[3] >= end) return;
                    r.x = (double)Signed(f[0], end); r.z = (double)Signed(f[1], end); r.r = (double)Digits(f[2], end);
                    AddCut(r.name, sizeof r.name, 0, f[3], (size_t)(end - f[3]), 150);
                    r.id = Hash(f[0], (size_t)(f[2] - f[0]));
                    for (const char* c = r.name; *c; c++) r.id = (r.id ^ (unsigned char)*c) * 1099511628211ull;      // here letter case counts: another name is news
                    r.from = r.n = 0; r.stay = stays;
                    if (r.r > 0) g_areas++;
                    return;
                }
                if (tab - a == 5 && !memcmp(a, "small", 5)) { if (g_smalls < 512 && end > tab + 1) g_small[g_smalls++] = Hash(tab + 1, (size_t)(end - tab - 1)); return; }
                if ((!light && (tab - a != 4 || memcmp(a, "zone", 4))) || g_zones >= 64) return;
                const char* at[4] = {};
                int k = 0;
                for (const char* p = tab; p < end && k < 4; p++) if (*p == '\t') at[k++] = p + 1;
                if (k < 4) return;
                Zone& z = g_zone[g_zones];
                z.x = (double)Signed(at[0], end); z.z = (double)Signed(at[1], end); z.r = (double)Digits(at[2], end);
                AddCut(z.name, sizeof z.name, 0, at[3], (size_t)(end - at[3]), 40);
                z.light = light; z.from = z.n = 0;
                if (z.r > 0) { g_zones++; g_lights += light; }
            });
            for (int i = 0; i < 8; i++) {                 // who is in one that was there before is not told again
                uint64_t now = 0;
                for (int k = 0; k < g_areas; k++) for (int j = 0; j < olds; j++) if (old[j].id == g_area[k].id && (g_inside[i] >> j & 1)) now |= 1ull << k;
                g_inside[i] = now;
            }
            if (g_lights) ml->Log(kMod, "zones read: %d without spawning, %d for light vehicles", g_zones - g_lights, g_lights);
            else ml->Log(kMod, "zones read: %d without spawning", g_zones);
        }
    }
    Calls();
    if (Changed(g_welcomeFile, hello)) {
        const size_t n = Read(g_welcomeFile);
        if (hello && !Whole(n)) hello = 2;
        else {
            g_welcome[0] = 0;
            Lines(n, [](const char* a, const char* tab, const char* end) { if (tab - a == 7 && !memcmp(a, "welcome", 7) && tab < end) AddCut(g_welcome, sizeof g_welcome, 0, tab + 1, (size_t)(end - tab - 1), 160); });
        }
    }
    static uint64_t limits, kept, people, kinds;
    if (Changed(g_kindFile, kinds)) {
        const size_t n = Read(g_kindFile);
        if (kinds && !Whole(n)) kinds = 2;                // half of it: look again
        else {
            g_keepKinds = 0;
            Lines(n, [](const char* a, const char* tab, const char* end) { if (*a != '#' && *a != '=' && g_keepKinds < 512 && !(end - a == 3 && !memcmp(a, "end", 3))) g_keepKind[g_keepKinds++] = Hash(a, (size_t)(tab - a)); });
            ml->Log(kMod, "protected kinds read: %d", g_keepKinds);
        }
    }
    if (Changed(g_limitFile, limits)) {                   // "excavator <tab> 2"
        g_limits = g_types = g_typed = 0;
        Lines(Read(g_limitFile), [](const char* a, const char* tab, const char* end) {
            if (*a == '#' || tab == end) return;
            if (tab[1] == '@') { if (g_typed < 2048) g_typeOf[g_typed++] = { Hash(a, (size_t)(tab - a)), Hash(tab + 2, (size_t)(end - tab - 2)) }; return; }
            if (*a == '=' && tab[1] >= '0' && tab[1] <= '9' && g_types < 32) {
                Type& y = g_type[g_types++];
                const uint64_t n = Digits(tab + 1, end);
                y.id = Hash(a + 1, (size_t)(tab - a - 1)); y.most = n > 999 ? 999 : (int)n;
                AddCut(y.name, sizeof y.name, 0, a + 1, (size_t)(tab - a - 1), 32);
                return;
            }
            if (g_limits >= 512 || tab[1] < '0' || tab[1] > '9') return;
            const uint64_t most = Digits(tab + 1, end);
            g_limit[g_limits++] = { Hash(a, (size_t)(tab - a)), most > 999 ? 999 : (int)most };
        });
        ml->Log(kMod, "limits read: %d kind(s) of vehicle have one", g_limits + g_types);
    }
    if (Changed(g_playerFile, people)) {
        const size_t got = Read(g_playerFile);
        if (people && !Whole(got)) { people = 2; return; }     // caught half written: the old rules stay, look again
        g_players = g_nots = 0;
        g_guest = { 0, 0, 0, kMaySpawn | kMayQ | kMayMods, 0, 0, "" };
        Lines(got, [](const char* a, const char* tab, const char* end) {
            if (*a == '#' || tab == end) return;
            const char* f[8] = { a };                     // where each part begins
            int n = 1;
            for (const char* c = tab; c < end && n < 8; c++) if (*c == '\t') f[n++] = c + 1;
            const auto number = [&](int k) { return k < n && f[k] < end && *f[k] >= '0' && *f[k] <= '9'; };
            if (tab - a == 3 && !memcmp(a, "not", 3)) {
                if (n >= 3 && number(1) && g_nots < 8192 && end > f[2]) g_not[g_nots++] = { Hash(f[2], (size_t)(end - f[2])), (int)Digits(f[1], end) };
                return;
            }
            if (!number(1) || !number(2)) return;         // cut off or not ours
            Rights r = { Digits(a, tab), number(3) ? Digits(f[3], end) : 0, number(4) ? Digits(f[4], end) : 0, (int)(Digits(f[1], end) & 63), 0, number(6) ? (int)Digits(f[6], end) : 0, "" };
            const uint64_t most = Digits(f[2], end);
            r.most = most > 99 ? 99 : (int)most;
            if (n > 5) { const char* e = n > 6 ? f[6] - 1 : end; if ((size_t)(e - f[5]) < sizeof r.q) AddCut(r.q, sizeof r.q, 0, f[5], (size_t)(e - f[5]), sizeof r.q - 1); }
            if (tab - a == 5 && !memcmp(a, "guest", 5)) { r.steam = r.until = r.run = 0; g_guest = r; }
            else if (tab - a == 17 && r.steam && g_players < 1024) g_player[g_players++] = r;
        });
        ml->Log(kMod, "players read: %d with rules of their own", g_players);
    }
    if (Changed(g_keepFile, kept)) {                      // "run <tab> this start of the game", then one of its numbers a line
        g_kepts = 0;
        static bool ours;
        ours = false;
        Lines(Read(g_keepFile), [](const char* a, const char* tab, const char* end) {
            if (tab != end) { ours = tab - a == 3 && !memcmp(a, "run", 3) && Digits(tab + 1, end) == g_run; return; }
            if (ours && g_kepts < 256) g_kept[g_kepts++] = (uint32_t)Digits(a, end);
        });
    }
}
static const Rights& RightsOf(uintptr_t site, int player) {
    const uint64_t steam = SteamOf(site, player);
    for (int i = 0; steam && i < g_players; i++) if (g_player[i].steam == steam) return g_player[i];
    return g_guest;
}
static uint64_t Clock() {                                 // seconds since 1970, as the file has them
    FILETIME f;
    GetSystemTimeAsFileTime(&f);
    return ((((uint64_t)f.dwHighDateTime << 32) | f.dwLowDateTime) / 10000000ull) - 11644473600ull;
}
static const char* Barred(const Rights& r) {              // may not spawn for a while: why, and how much longer
    static char t[96];
    if (!r.until || (r.run && r.run != g_run)) return nullptr;
    if (r.until >= kForGood) return r.run ? "the host has stopped you spawning in this game" : "the host has stopped you spawning";
    const uint64_t now = Clock();
    if (now >= r.until) return nullptr;
    const uint64_t left = (r.until - now + 59) / 60;      // whole minutes, never "0 more"
    const bool hours = left > 120, days = left > 2880;
    const uint64_t n = days ? (left + 1439) / 1440 : hours ? (left + 59) / 60 : left;
    size_t k = Add(t, sizeof t, 0, "the host has stopped you spawning for ");
    k = AddNo(t, sizeof t, k, n);
    Add(t, sizeof t, k, days ? " more days" : hours ? " more hours" : n == 1 ? " more minute" : " more minutes");
    return t;
}
static bool Kept(uintptr_t site, int number) {            // protected by the host
    const uintptr_t m = MachineAt(site, number);
    if (!m || number >= kMost) return false;
    if (g_keepKinds) {
        const GameText* id = Game<RowFn>(kRowOf)(site, (uint64_t)number);
        const uint64_t h = id && id->p && id->n < 256 ? Hash(id->p, (size_t)id->n) : 0;
        for (int i = 0; h && i < g_keepKinds; i++) if (g_keepKind[i] == h) return true;
    }
    if (g_site == site && g_seen[number].machine == m) for (int i = 0; i < g_kepts; i++) if (g_kept[i] == g_seen[number].serial) return true;
    return OwnerOf(site, number) == Me() && On("protect my vehicles");
}

static void Write(size_t n) {
    HANDLE f = CreateFileW(g_new, GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (f == INVALID_HANDLE_VALUE) return;
    DWORD w = 0;
    const bool ok = WriteFile(f, g_text, (DWORD)n, &w, nullptr) && w == n;
    CloseHandle(f);
    if (ok) MoveFileExW(g_new, g_live, MOVEFILE_REPLACE_EXISTING);
}
static size_t Tab(size_t at) { return Add(g_text, sizeof g_text, at, "\t"); }
static size_t No(size_t at, int64_t v) { return AddInt(g_text, sizeof g_text, Tab(at), v); }
static size_t Str(size_t at, const char* t, size_t most) { return AddCut(g_text, sizeof g_text, Tab(at), t, strlen(t), most); }
static size_t Head(const char* state, bool locked) {
    size_t at = Add(g_text, sizeof g_text, 0, "live\t2\t");
    at = Add(g_text, sizeof g_text, at, state);
    return Add(g_text, sizeof g_text, at, locked ? "\tlocked" : "\topen");
}
static void Come(const char* who, const char* what) { char t[80]; Add(t, sizeof t, Add(t, sizeof t, 0, who), what); ml->Toast(t); }
static void Live(uintptr_t site, ULONGLONG now) {
    int me = 0;
    const bool online = ml->Session(&me) != 0;
    if (online && me != 0) {                              // somebody else's game: their business, nothing of it is written
        if (g_blank) return;
        g_blank = true; g_site = 0;
        Write(Add(g_text, sizeof g_text, Head("guest", false), "\t0\t0\r\nend\r\n"));
        return;
    }
    g_blank = false;
    const uint64_t n = *(const uint64_t*)(site + kMachineCount);
    if (n > (uint64_t)kMost) return;
    if (site != g_site) { g_site = site; g_since = now; memset(g_seen, 0, sizeof g_seen); memset(g_joined, 0, sizeof g_joined); memset(g_who, 0, sizeof g_who); }
    size_t at = Head(online ? "hosting" : "alone", On("lockdown"));
    at = No(at, (int64_t)((now - g_since) / 1000));
    at = Add(g_text, sizeof g_text, AddNo(g_text, sizeof g_text, Tab(at), g_run), g_canKick ? "\r\ncan\tshapes\ttimes\tkick\r\n" : "\r\ncan\tshapes\ttimes\r\n");      // what the mod manager may ask of this Host Tools besides

    int people = 0, fleet = 0;

    // players: the roster, their Steam connection, where their walker stands
    const Person* p = *(const Person* const*)(site + kRoster);
    const uint64_t count = *(const uint64_t*)(site + kRosterCount), walkers = *(const uint64_t*)(site + kWalkers);
    bool here[8] = {};
    for (uint64_t i = 0; online && p && count <= 64 && i < count; i++) {
        const int who = p[i].player;
        if (who < 0 || who > 7 || here[who]) continue;
        here[who] = true;
        people++;
        const uint64_t steam = SteamOf(site, who);
        if (!g_joined[who] || g_who[who] != steam) {      // another player in the same place
            g_joined[who] = now; g_who[who] = steam;
            g_say[who].left = 0; g_inside[who] = 0; g_spot[who].until = g_spot[who].next = 0; memset(g_long[who], 0, sizeof g_long[who]); g_ride[who].until = 0; g_got[who] = {}; g_wheel[who] = 0;
            if (g_welcome[0] && who != me && now - g_since > 5000) Tell(who, g_welcome, strlen(g_welcome), now + 20000);     // once they stand on the site
        }
        char name[41];
        NameOf(site, who, name, sizeof name);
        if (g_joined[who] == now && who != me && now - g_since > 5000 && On("tell joins")) Come(name, " joined");
        memcpy(g_name[who], name, sizeof name);
        at = Add(g_text, sizeof g_text, at, "player");
        at = No(at, who);
        at = AddNo(g_text, sizeof g_text, Tab(at), steam);
        at = Str(at, name, 40);
        at = No(at, (int64_t)((now - g_joined[who]) / 1000));
        const uintptr_t w = MachineAt(site, (int64_t)(walkers + (uint64_t)who));
        double xyz[3] = {};
        if (w) Where(w, xyz);
        at = No(at, (int64_t)xyz[0]); at = No(at, (int64_t)xyz[2]);
        at = Add(g_text, sizeof g_text, at, "\r\n");
    }
    if (!online) {                                        // on your own the game keeps no roster, but the app wants to know where you stand
        const uintptr_t w = MachineAt(site, (int64_t)walkers);
        double xyz[3] = {};
        if (w) {
            Where(w, xyz);
            at = Add(g_text, sizeof g_text, at, "player\t0\t0\tYou");
            at = No(at, (int64_t)((now - g_since) / 1000));
            at = No(at, (int64_t)xyz[0]); at = No(at, (int64_t)xyz[2]);
            at = Add(g_text, sizeof g_text, at, "\r\n");
        }
    }
    for (int i = 0; i < 8; i++) if (!here[i]) {
        if (online && g_joined[i] && i != me && On("tell leaves")) Come(g_name[i], " left");
        g_joined[i] = 0; g_who[i] = 0; g_say[i].left = 0; }

    // vehicles: what can be ordered at the station, so no walkers, buckets or buildings
    Span c = {};
    Game<CatalogFn>(kCatalog)(&c);
    for (int i = 0; i < (int)n && at + 600 < sizeof g_text; i++) {
        const uintptr_t m = MachineAt(site, i);
        if (!m) { g_seen[i].machine = 0; continue; }
        bool own = false;
        const Row* r = RowNamed(c, Game<RowFn>(kRowOf)(site, (uint64_t)i), &own);
        if (!r) continue;
        fleet++;
        const bool used = Game<InUseFn>(kInUse)(site, (uint64_t)i);
        double xyz[3];
        Where(m, xyz);
        Seen& s = g_seen[i];
        if (s.machine != m) { s.machine = m; s.serial = ++g_serial; s.first = s.used = now; memcpy(s.at, xyz, sizeof xyz); }
        const double x = xyz[0] - s.at[0], y = xyz[1] - s.at[1], z = xyz[2] - s.at[2];
        const bool moved = x * x + y * y + z * z > 0.25;
        if (used || moved) s.used = now;
        if (moved) memcpy(s.at, xyz, sizeof xyz);
        const char* stays = Game<MayGoFn>(kMayGo)(site, me, i);
        at = Add(g_text, sizeof g_text, at, "vehicle");
        at = No(at, i);
        at = Str(at, r->id, 120);
        at = Str(at, Shown(r), 60);
        at = No(at, OwnerOf(site, i));
        at = No(at, used ? AtWheel(site, i) : -1);
        at = Add(g_text, sizeof g_text, at, used ? "\tused" : moved ? "\tmoving" : "\tidle");
        at = No(at, (int64_t)((now - s.first) / 1000)); at = No(at, (int64_t)((now - s.used) / 1000));
        at = No(at, (int64_t)xyz[0]); at = No(at, (int64_t)xyz[2]);
        at = Add(g_text, sizeof g_text, at, own ? "\tgame" : "\tmod");
        at = Str(at, stays ? stays : "", 80);
        at = No(at, s.serial); at = No(at, Kept(site, i)); at = No(at, used || moved ? 100 : Upright(site, m));
        at = Add(g_text, sizeof g_text, at, "\r\n");
    }
    const uint64_t minutes = (now - g_since) / 60000;
    g_people = people; g_fleet = fleet; g_minutes = minutes;
    size_t k = AddNo(g_shown, sizeof g_shown, 0, (uint64_t)people);
    k = Add(g_shown, sizeof g_shown, k, people == 1 ? " player, " : " players, ");
    k = AddNo(g_shown, sizeof g_shown, k, (uint64_t)fleet);
    k = Add(g_shown, sizeof g_shown, k, fleet == 1 ? " vehicle, " : " vehicles, ");
    if (minutes >= 60) { k = AddNo(g_shown, sizeof g_shown, k, minutes / 60); k = Add(g_shown, sizeof g_shown, k, " h "); }
    k = AddNo(g_shown, sizeof g_shown, k, minutes % 60);
    Add(g_shown, sizeof g_shown, k, " min");
    Write(Add(g_text, sizeof g_text, at, "end\r\n"));
}

// ---- the limits
// The Q Vehicle mod, when it is installed: the vehicle that goes back for the one it is bringing right now, or -1.
static int Replaced(int player) {
    typedef int (*Fn)(int);
    const HMODULE m = GetModuleHandleW(L"zz_q_vehicle.dll");
    const Fn f = m ? (Fn)(void*)GetProcAddress(m, "PG_Replaces") : nullptr;
    return f ? f(player) : -1;
}
static const Type* TypeOf(const Row* r) {
    if (!g_types || !r) return nullptr;
    const uint64_t id = Hash(r->id, strlen(r->id));
    for (int i = 0; i < g_typed; i++) if (g_typeOf[i].vehicle == id) for (int k = 0; k < g_types; k++) if (g_type[k].id == g_typeOf[i].type) return &g_type[k];
    return nullptr;
}
static bool Bringing(int player) {                        // is this order the Q key's? (Q Vehicle 3.4 and later say so)
    typedef int (*Fn)(int);
    const HMODULE m = GetModuleHandleW(L"zz_q_vehicle.dll");
    const Fn f = m ? (Fn)(void*)GetProcAddress(m, "PG_Bringing") : nullptr;
    return f && f(player);
}
static const char* Full(uintptr_t site, int player, const Span& c, const Row* want, bool own, int each) {   // the first limit that is reached, else null
    static char t[96];
    const uint64_t n = *(const uint64_t*)(site + kMachineCount);
    if (!want || n > (uint64_t)kMost) return nullptr;
    int most = -1;
    const uint64_t id = Hash(want->id, strlen(want->id));
    for (int i = 0; i < g_limits; i++) if (g_limit[i].id == id) most = g_limit[i].most;
    const int all = Num("vehicles on the site", 99), mods = Num("modded vehicles", 99);
    const Type* type = TypeOf(want);
    if (most < 0 && !each && !all && !mods && !type) return nullptr;
    int same = 0, alike = 0, theirs = 0, total = 0, modded = 0;
    int gone = Replaced(player);
    if (gone >= 0 && Kept(site, gone)) gone = -1;         // that one will stay
    for (int i = 0; i < (int)n; i++) {
        if (i == gone || !MachineAt(site, i)) continue;
        bool o = false;
        const Row* r = RowNamed(c, Game<RowFn>(kRowOf)(site, (uint64_t)i), &o);
        if (!r) continue;
        total++; modded += !o; same += r == want; alike += type && TypeOf(r) == type; theirs += OwnerOf(site, i) == player;
    }
    size_t k = 0;
    if (most == 0) return "the host does not allow this one right now";
    if (most > 0 && same >= most) { k = AddNo(t, sizeof t, 0, (uint64_t)most); k = Add(t, sizeof t, k, " of these is the most here, and "); k = AddNo(t, sizeof t, k, (uint64_t)same); Add(t, sizeof t, k, same == 1 ? " is out" : " are out"); return t; }
    if (type && type->most == 0) { Add(t, sizeof t, Add(t, sizeof t, 0, "the host allows none of these right now: "), type->name); return t; }
    if (type && alike >= type->most) { k = Add(t, sizeof t, 0, type->name); k = Add(t, sizeof t, k, ": the most here is "); k = AddNo(t, sizeof t, k, (uint64_t)type->most); Add(t, sizeof t, k, ", send one back first"); return t; }
    if (each && theirs >= each) { k = Add(t, sizeof t, 0, "you have your "); k = AddNo(t, sizeof t, k, (uint64_t)each); Add(t, sizeof t, k, each == 1 ? " vehicle: send it back first" : " vehicles: send one back first"); return t; }
    if (mods && !own && modded >= mods) { k = Add(t, sizeof t, 0, "this site has its "); k = AddNo(t, sizeof t, k, (uint64_t)mods); Add(t, sizeof t, k, mods == 1 ? " modded vehicle already" : " modded vehicles already"); return t; }
    if (all && total >= all) { k = Add(t, sizeof t, 0, "this site has its "); k = AddNo(t, sizeof t, k, (uint64_t)all); Add(t, sizeof t, k, all == 1 ? " vehicle: it has to go back first" : " vehicles: send one back first"); return t; }
    return nullptr;
}

// ---- the lockdown
// The Blocked Attempts Log mod, when it is installed: it writes down who tried what.
static void Keep(const char* who, const char* what) {
    typedef void (*KeepFn)(const char*, const char*);
    const HMODULE m = GetModuleHandleW(L"blocked_attempts_log.dll");
    const KeepFn f = m ? (KeepFn)(void*)GetProcAddress(m, "PG_Keep") : nullptr;
    if (f) f(who, what);
}
// For the Q Vehicle mod: the vehicle that Q brings this player, "" for the usual one.
extern "C" __declspec(dllexport) __attribute__((externally_visible)) const char* PG_QOf(uintptr_t site, int player) { return Guest() || player == Me() ? "" : RightsOf(site, player).q; }
static const Zone* Zoned(uintptr_t site, int player, uint64_t id) {      // stands where the host does not allow this vehicle
    if (!g_zones) return nullptr;
    const uint64_t n = *(const uint64_t*)(site + kMachineCount);
    uintptr_t m = 0;
    for (int i = 0; i < (int)n && i < kMost && !m; i++) if (MachineAt(site, i) && AtWheel(site, i) == player && Game<InUseFn>(kInUse)(site, (uint64_t)i)) m = MachineAt(site, i);
    if (!m) m = MachineAt(site, (int64_t)(*(const uint64_t*)(site + kWalkers) + (uint64_t)player));      // on foot
    if (!m) return nullptr;
    double p[3];
    Where(m, p);
    bool small = false;
    for (int i = 0; i < g_smalls && !small; i++) small = g_small[i] == id;
    const Zone* light = nullptr;
    for (int i = 0; i < g_zones; i++) {                   // where two of them meet, a closed one counts first
        if (!Inside(g_zone[i], p[0], p[2], 0)) continue;
        if (!g_zone[i].light) return &g_zone[i];
        if (!light && !small) light = &g_zone[i];
    }
    return light;
}
// Stands a vehicle up on the nearest clear, flat, dry ground. It is what the game does itself when it brings one to the station.
static const char* Right(uintptr_t site, int number, uintptr_t machine) {
    Size s = {};
    if (!Game<SizeFn>(kSize)(site, (uint64_t)number, 0, &s) || !s.bodies.p) { if (s.bodies.p) Game<FreeFn>(kFree)(s.bodies.p); return "the game cannot measure it"; }
    alignas(32) Pose p = {};
    Game<PoseFn>(kPose)(&p, site + kPhysics, s.bodies.p[0]);
    double at[3];
    Where(machine, at);
    float x = 0, z = 0, yaw = 0;
    bool ok = false;
    for (int way = 0; way < 2 && !ok; way++) {            // the way it points now, else across it
        yaw = atan2f(p.z[0], p.z[2]) + (float)way * 1.5707964f;
        ok = Game<SearchFn>(kSearch)(site, &s, (float)at[0], (float)at[2], yaw, 0.0f, 0.0f, 25.0f, &x, &z, 1);
    }
    Game<FreeFn>(kFree)(s.bodies.p);
    if (!ok) return "no clear flat ground within 25 metres";
    *(char*)(machine + 0x5E9) = 0;                        // as the game does before it
    Game<PutFn>(kPut)(site, (uint64_t)number, x, z, yaw, nullptr);
    return nullptr;
}
// one vehicle that the mod manager wants sent back or helped, a moment apart
static void Send(uintptr_t site) {
    const uint32_t want = g_orderOf[0].serial;
    const int how = g_orderOf[0].what;
    memmove(g_orderOf, g_orderOf + 1, (size_t)--g_orders * sizeof g_orderOf[0]);
    const uint64_t n = *(const uint64_t*)(site + kMachineCount);
    for (int i = 0; i < (int)n && i < kMost; i++) {
        const uintptr_t m = MachineAt(site, i);
        if (!m || g_site != site || g_seen[i].machine != m || g_seen[i].serial != want) continue;
        Span c = {};
        Game<CatalogFn>(kCatalog)(&c);
        const Row* r = RowNamed(c, Game<RowFn>(kRowOf)(site, (uint64_t)i), nullptr);
        if (!r) return;
        char what[64], whose[41] = "nobody";
        AddCut(what, sizeof what, 0, Shown(r), strlen(Shown(r)), 60);
        const int owner = OwnerOf(site, i);
        if (owner >= 0) NameOf(site, owner, whose, sizeof whose);
        if (how != kBack) {
            const char* why = Game<InUseFn>(kInUse)(site, (uint64_t)i) ? "someone is in it" : Game<MayMoveFn>(kMayMove)(site, (uint64_t)i);
            if (!why && how == kRight) why = Right(site, i, m);
            else if (!why) {
                const uintptr_t w = MachineAt(site, (int64_t)(*(const uint64_t*)(site + kWalkers) + (uint64_t)Me()));
                why = w ? Game<StationFn>(kStation)(site, (uint64_t)i, w) : "not now";
            }
            char t[176];
            size_t k = Add(t, sizeof t, 0, why ? "Not moved: " : how == kRight ? "Back on its wheels: " : "Beside the station: ");
            k = Add(t, sizeof t, k, what);
            if (why) Add(t, sizeof t, Add(t, sizeof t, k, ", "), why);
            ml->Toast(t);
            if (why) ml->Log(kMod, "left [%s] of %s: %s", what, whose, why);
            else ml->Log(kMod, how == kRight ? "stood up %s of %s" : "put by the station: %s of %s", what, whose);
            return;
        }
        const char* no = Kept(site, i) ? "it is protected" : Game<InUseFn>(kInUse)(site, (uint64_t)i) ? "someone is in it" : Game<MayGoFn>(kMayGo)(site, Me(), i);
        if (!no && Game<SendBackFn>(kSendBack)(site, Me(), i, 1)) ml->Log(kMod, "sent back %s of %s", what, whose);
        else ml->Log(kMod, "kept [%s] of %s: %s", what, whose, no ? no : "the game said no");
        return;
    }
}
static ULONGLONG g_noted, g_next, g_remind;
static bool Locked(uintptr_t site, int player) { return !Guest() && player != Me() && On("lockdown") && !(RightsOf(site, player).may & kMayInLock); }
static const char* Order(uintptr_t site, int player, const GameText* row) {
    if (Guest()) return g_order(site, player, row);
    const bool host = player == Me();
    if (host && !On("limits for the host too")) return g_order(site, player, row);
    const Rights& mine = RightsOf(site, player);
    Span c = {};
    Game<CatalogFn>(kCatalog)(&c);
    bool own = false;
    const Row* r = RowNamed(c, row, &own);
    const char *no = nullptr, *what = "a vehicle", *how = nullptr;
    if (!host) {                                          // the first of these that stops them
        const bool bike = row && row->n == 8 && row->p && !memcmp(row->p, "dirtbike", 8);
        if ((no = Barred(mine)) != nullptr) how = " tried to spawn while stopped: ";
        else if (Locked(site, player)) { no = kLocked; how = " tried to spawn in the lockdown: "; }
        else if (!(mine.may & kMaySpawn)) { no = "the host does not let you spawn vehicles"; how = " may not spawn, but tried: "; }
        else if (!(mine.may & kMayQ) && (bike || Bringing(player))) { no = "the host has switched Q off for you"; how = " may not use Q, but tried: "; }
        else if (const Zone* zone = mine.may & kInZones ? nullptr : Zoned(site, player, r ? Hash(r->id, strlen(r->id)) : row && row->p ? Hash(row->p, (size_t)row->n) : 0)) {
            static char t[96];
            Add(t, sizeof t, Add(t, sizeof t, 0, zone->light ? "only light vehicles may be spawned here: " : "the host allows no spawning here: "), zone->name);
            no = t; how = zone->light ? " tried where only light vehicles may be spawned: " : " tried to spawn in a closed area: ";
        }
        else if (!(mine.may & kMayMods) && r && !own) { no = "the host does not let you spawn modded vehicles"; how = " may not spawn modded vehicles, but tried: "; }
        else if (mine.list && r) {
            const uint64_t id = Hash(r->id, strlen(r->id));
            for (int i = 0; i < g_nots && !no; i++) if (g_not[i].list == mine.list && g_not[i].id == id) { no = "the host does not let you spawn this one"; how = " tried one that is not on their list: "; }
        }
    }
    const char* full = no || (!host && (mine.may & kNoLimits)) ? nullptr : Full(site, player, c, r, own, !host && mine.most ? mine.most : Num("vehicles per player", 99));
    if (!no && !full) return g_order(site, player, row);
    char who[41], shown[64];
    NameOf(site, player, who, sizeof who);
    if (r) { AddCut(shown, sizeof shown, 0, Shown(r), strlen(Shown(r)), 60); what = shown; }
    if (full) { ml->Log(kMod, "%s (player %d) wanted [%s]: at the limit", who, player, what); return full; }     // nothing wrong done, so no note about it
    if (no == kLocked) ml->Log(kMod, "%s (player %d) tried to spawn [%s] in the lockdown: refused", who, player, what);
    else ml->Log(kMod, "%s (player %d) wanted [%s]: refused, %s", who, player, what, no);
    Keep(who, what);
    Add(g_bad, sizeof g_bad, Add(g_bad, sizeof g_bad, Add(g_bad, sizeof g_bad, Add(g_bad, sizeof g_bad, 0, "Refused: "), who), ", "), what);
    g_badAt = GetTickCount64();
    const ULONGLONG now = GetTickCount64();
    if (On("tell the host") && now >= g_noted) {          // one note in five seconds, however often they press
        char t[160];
        Add(t, sizeof t, Add(t, sizeof t, Add(t, sizeof t, 0, who), how), what);
        ml->Toast(t);
        g_noted = now + 5000;
    }
    return no;
}
static const char* MayGo(uintptr_t site, int player, int machine) {
    if (Locked(site, player) && On("lockdown stops send back")) return kStay;
    return !Guest() && player != Me() && Kept(site, machine) ? kKept : g_mayGo(site, player, machine);
}
// What the card on the host's screen says, and where: "display place" is "bottom" for the loader's own card, or how far from
// left and from the top in percent, like "98 2".
static void Card(ULONGLONG now) {
    static ULONGLONG next;
    static bool on, own;
    static char place[24], shows[64];
    static card::Text t;
    static int was = 1;
    if (now >= next) {
        next = now + 250;
        int me = 0;
        on = On("host display") && g_shown[0] && ml->Session(&me) && me == 0;
        place[0] = shows[0] = 0;
        ml->Setting(kMod, "display place", place, sizeof place); ml->Setting(kMod, "display shows", shows, sizeof shows);
        const char* p = place;
        while (*p == ' ') p++;
        own = *p >= '0' && *p <= '9';
        if (on && own) {
            const uint64_t x = Digits(p, place + strlen(place));
            while (*p >= '0' && *p <= '9') p++;
            while (*p == ' ' || *p == ',') p++;
            const uint64_t y = Digits(p, place + strlen(place));
            const int size = Num("display size", 200), clear = Num("display see-through", 90);
            memset(&t, 0, sizeof t);
            t.on = true; t.locked = On("lockdown"); t.at = now;
            t.x = (x > 100 ? 100 : (float)x) / 100; t.y = (y > 100 ? 100 : (float)y) / 100; t.size = (size < 50 ? 50 : (float)size) / 100; t.clear = (float)clear / 100;
            const bool players = strstr(shows, "players") != nullptr, vehicles = strstr(shows, "vehicles") != nullptr;
            char* l = t.line[0];
            const size_t n = sizeof t.line[0];
            size_t k = 0;
            if (players) k = Add(l, n, AddNo(l, n, 0, (uint64_t)g_people), g_people == 1 ? " player" : " players");
            if (vehicles) { if (k) k = Add(l, n, k, ", "); Add(l, n, AddNo(l, n, k, (uint64_t)g_fleet), g_fleet == 1 ? " vehicle" : " vehicles"); }
            if (strstr(shows, "time")) {
                k = Add(t.line[1], n, 0, "Hosting for ");
                if (g_minutes >= 60) k = Add(t.line[1], n, AddNo(t.line[1], n, k, g_minutes / 60), " h ");
                Add(t.line[1], n, AddNo(t.line[1], n, k, g_minutes % 60), " min");
            }
            if (g_bad[0] && now - g_badAt < 30000 && strstr(shows, "refused")) AddCut(t.bad, sizeof t.bad, 0, g_bad, strlen(g_bad), 120);
            card::Put(t);
        } else if (was) { memset(&t, 0, sizeof t); card::Put(t); }
        was = on && own;
    }
    static ULONGLONG since;                               // painting starts a moment after it was asked for: no loader card for that blink
    if (!on || !own) since = 0; else if (!since) since = now;
    if (!on || (own && (now < card::g_drawn + 1000 || now < since + 1000))) return;
    MLCard c = {};                                        // the loader's, also when the game lets us paint nothing
    c.title = "Your game"; c.state = g_shown; c.hint = On("lockdown") ? "LOCKDOWN ON" : nullptr;
    ml->Card(&c);
}
// A note on the host's own screen stays two and a half seconds. These are to be read while driving, so each is shown twice in a row,
// which makes five, and a second one waits until the first is over.
static struct { char text[2][176]; ULONGLONG next; int left, times[2], shown; bool more; } g_note;
static void Shorter() { if (g_note.shown >= 2) g_note.left = 0; }      // it was there for as long as any note: something else is due, or its zone is left behind
static void Note(const char* t, int times = 2) {
    if (g_note.left || g_note.next) { Add(g_note.text[1], sizeof g_note.text[1], 0, t); g_note.times[1] = times; g_note.more = true; Shorter(); return; }
    Add(g_note.text[0], sizeof g_note.text[0], 0, t); g_note.left = g_note.times[0] = times; g_note.shown = 0;
}
static void Notes(ULONGLONG now) {
    if (now < g_note.next) return;
    if (g_note.left) { ml->Toast(g_note.text[0]); g_note.left--; g_note.shown++; if (g_note.more) Shorter(); g_note.next = now + 2400; return; }
    g_note.next = 0;
    if (g_note.more) { g_note.more = false; Note(g_note.text[1], g_note.times[1]); }
}
// Twice a second: who sits at which wheel. A vehicle that was only just spawned has no number yet, so that is waited for a little.
static void Rides(uintptr_t site, ULONGLONG now) {
    const uint64_t count = *(const uint64_t*)(site + kMachineCount), walkers = *(const uint64_t*)(site + kWalkers);
    int at[8] = { -1, -1, -1, -1, -1, -1, -1, -1 };
    for (int i = 0; i < (int)count && i < kMost; i++) {
        const int d = AtWheel(site, i);
        if (d < 0 || d > 7 || at[d] >= 0 || (uint64_t)i == walkers + (uint64_t)d || !Game<InUseFn>(kInUse)(site, (uint64_t)i)) continue;
        const uintptr_t m = MachineAt(site, i);
        if (m && g_site == site && g_seen[i].machine == m && g_seen[i].serial) at[d] = i;
    }
    const int me = Me();
    static bool wait;
    if (wait) Calls();                                    // somebody waits for a number: do not wait for the next round as well
    wait = false;
    for (int p = 0; p < 8; p++) {
        if (p != me && (!g_joined[p] || now - g_joined[p] < 15000)) continue;
        auto& got = g_got[p];
        if (at[p] < 0) {                                  // out for a second and a half: the next time counts again
            if (got.serial && !got.gone) got.gone = now;
            if (got.serial && now - got.gone >= 1500) { got = {}; g_wheel[p] = 0; g_ride[p].until = 0; }
            continue;
        }
        const uint32_t serial = g_seen[at[p]].serial;
        got.gone = 0;
        if (got.serial != serial) { got.serial = serial; got.since = now; }
        if (g_wheel[p] == serial || now - got.since < 900) continue;      // sits there for a moment already: while a vehicle changes hands nobody is told
        const char* name = nullptr;
        for (int i = 0; i < g_calls && !name; i++) if (g_call[i].serial == serial) name = g_call[i].name;
        if (!name) {
            if (now - got.since < (g_numbered ? 12000u : 5000u)) { wait = true; continue; }
            Span c = {};
            Game<CatalogFn>(kCatalog)(&c);
            const Row* r = RowNamed(c, Game<RowFn>(kRowOf)(site, (uint64_t)at[p]), nullptr);
            if (!r) continue;
            name = Shown(r);
        }
        g_wheel[p] = serial;
        AddCut(g_ride[p].text, sizeof g_ride[p].text, Add(g_ride[p].text, sizeof g_ride[p].text, 0, "VEHICLE ENTERED: "), name, strlen(name), 150);
        g_ride[p].until = now + 20000;
    }
    if (g_ride[me & 7].until) { g_ride[me & 7].until = 0; Note(g_ride[me & 7].text); }
}
// Twice a second: where everybody is, at the wheel or on foot, and which areas that makes.
static void Areas(uintptr_t site, ULONGLONG now) {
    const uint64_t count = *(const uint64_t*)(site + kMachineCount), walkers = *(const uint64_t*)(site + kWalkers);
    uintptr_t at[8] = {};
    for (int i = 0; i < (int)count && i < kMost; i++) {
        const int d = AtWheel(site, i);
        if (d < 0 || d > 7 || at[d] || (uint64_t)i == walkers + (uint64_t)d) continue;      // their own figure is not what they drive
        const uintptr_t m = MachineAt(site, i);
        if (m && Game<InUseFn>(kInUse)(site, (uint64_t)i)) at[d] = m;
    }
    const int me = Me();
    for (int p = 0; p < 8; p++) {
        if (p != me && (!g_joined[p] || now - g_joined[p] < 15000)) continue;      // still on the way in
        const uintptr_t m = at[p] ? at[p] : MachineAt(site, (int64_t)(walkers + (uint64_t)p));
        if (!m) continue;
        double w[3];
        Where(m, w);
        uint64_t in = 0;
        const Area* told = nullptr;
        for (int k = 0; k < g_areas; k++) {
            if (!Inside(g_area[k], w[0], w[2], g_inside[p] >> k & 1 ? 3 : 0)) continue;      // out only 3 m past the line: no coming and going along it
            in |= 1ull << k;
            if (!(g_inside[p] >> k & 1) && (!told || g_area[k].r < told->r)) told = &g_area[k];      // into several at once: the smallest
        }
        g_inside[p] = in;
        if (g_spot[p].id) {                               // left the zone whose name is still up: then it does not stay longer
            bool still = false;
            for (int k = 0; k < g_areas && !still; k++) still = (in >> k & 1) && g_area[k].id == g_spot[p].id;
            if (!still) { g_spot[p].id = 0; g_spot[p].next = 0; if (p == me) Shorter(); }
        }
        if (!in) g_spot[p].until = 0;                     // gone again before it could be said
        if (!told) continue;
        AddCut(g_spot[p].text, sizeof g_spot[p].text, Add(g_spot[p].text, sizeof g_spot[p].text, 0, "AREA ENTERED: "), told->name, strlen(told->name), 150);
        g_spot[p].until = now + 20000; g_spot[p].next = 0; g_spot[p].id = told->id; g_spot[p].stay = Stay(p, *told, now);
    }
    if (g_spot[me & 7].until) { g_spot[me & 7].until = 0; Note(g_spot[me & 7].text, (g_spot[me & 7].stay * 2 + 4) / 5); }
}
// The map on the host's screen: how it should look, and where everybody is, five times a second. Where the host is, the frame asks itself.
static void Map(uintptr_t site, ULONGLONG now) {
    static ULONGLONG next, file;
    static uint64_t stamp;
    static bool want;
    if (now < next) return;
    next = now + 200;
    int me = 0;
    const bool on = On("map") && ml->Session(&me) && me == 0 && site;
    if (!on) { gamemap::Hide(); want = false; stamp = 0; return; }
    if (!want || now >= file) {
        file = now + 1000;
        if (!want) stamp = 1;                             // looked for anew each time it is switched on
        want = true;
        if (Changed(g_mapFile, stamp) && gamemap::Read(g_mapFile, g_run) < 0) stamp = 1;
    }
    gamemap::Dot dot[160];
    int n = 0;
    bool sits[8] = {};
    const uint64_t count = *(const uint64_t*)(site + kMachineCount), walkers = *(const uint64_t*)(site + kWalkers);
    for (int i = 0; i < (int)count && i < kMost && n < 150; i++) {
        if (walkers != ~0ull && (uint64_t)i >= walkers && (uint64_t)i < walkers + 8) continue;      // their own figures come below
        const uintptr_t m = MachineAt(site, i);
        if (!m || !Game<InUseFn>(kInUse)(site, (uint64_t)i)) continue;
        const int d = AtWheel(site, i);
        if (d >= 0 && d < 8) sits[d] = true;
        if (d == me) continue;
        double w[3];
        Where(m, w);
        dot[n].x = (float)w[0]; dot[n].z = (float)w[2]; dot[n++].man = d >= 0;
    }
    for (int p = 0; p < 8; p++) {
        if (p == me || sits[p] || !g_joined[p] || now - g_joined[p] < 15000) continue;
        const uintptr_t m = MachineAt(site, (int64_t)(walkers + (uint64_t)p));
        if (!m) continue;
        double w[3];
        Where(m, w);
        dot[n].x = (float)w[0]; dot[n].z = (float)w[2]; dot[n++].man = true;
    }
    char place[24] = {};
    ml->Setting(kMod, "map place", place, sizeof place);
    const char* q = place;
    const uint64_t x = Digits(q, place + strlen(place));
    while (*q >= '0' && *q <= '9') q++;
    while (*q == ' ' || *q == ',') q++;
    const uint64_t y = Digits(q, place + strlen(place));
    const int size = Num("map size", 250), clear = Num("map see-through", 80), wide = Num("map metres", 5000);
    AcquireSRWLockExclusive(&gamemap::g_lock);
    memcpy(gamemap::g_dot, dot, sizeof dot);
    gamemap::g_dots = n;
    auto& h = gamemap::g_how;
    h.on = true; h.at = now; h.x = (x > 100 ? 100 : (float)x) / 100; h.y = (y > 100 ? 100 : (float)y) / 100;
    h.size = (size < 50 ? 50 : (float)size) / 100; h.clear = (float)clear / 100; h.metres = wide < 50 ? 50 : (float)wide;
    ReleaseSRWLockExclusive(&gamemap::g_lock);
}
static void Frame(uintptr_t site) { gamemap::Frame(site); card::Frame(site); }
// The game asks this in every picture, between two steps, on its main thread: where a kick from its own menu runs as well.
typedef void (*FriendsFn)(void*, unsigned char);
typedef bool (*KickFn)(void*, uintptr_t, int, bool);
static FriendsFn g_friends;
static uintptr_t g_ticked;                                // the site of the last step, and when that was
static ULONGLONG g_tickedAt;
static void Friends(void* session, unsigned char on) {
    g_friends(session, on);
    if (!g_kick.until) return;
    const auto k = g_kick;
    const ULONGLONG now = GetTickCount64();
    int me = -1;
    const bool host = ml->Session(&me) && me == 0;
    if (host && g_ticked && now - g_tickedAt > 1000 && now < k.until) return;      // a pause: a moment more
    g_kick = {};
    const char* why = !host ? "you do not host" : now >= k.until || !g_ticked || now - g_tickedAt > 1000 ? "the game stood still" : k.player < 1 || k.player > 7 || k.steam >> 32 != 0x01100001 ? "no such player" :
        *(const uint64_t*)(g_ticked + kSteamIds + 8 * (uintptr_t)k.player) != k.steam ? "they have left already" : !session || *((const unsigned char*)session + 0x1BBC) != 1 ? "the game is not ready" : nullptr;
    if (!why && !Game<KickFn>(kKick)(session, g_ticked, k.player, false)) why = "the game said no";
    ml->Log(kMod, why ? "kick of player %d: not done, %s" : "player %d was kicked%s", k.player, why ? why : "");
    ml->Toast(why ? "Nobody was kicked. Please check again" : "The player was kicked");
}
static void Tick(uintptr_t site) {
    g_ticked = site; g_tickedAt = GetTickCount64();
    if (ml->KeyPressed(kMod, "map key") && !Guest()) ml->SetSetting(kMod, "map", On("map") ? "false" : "true");
    if (ml->KeyPressed(kMod, "display key")) ml->SetSetting(kMod, "host display", On("host display") ? "false" : "true");
    if (ml->KeyPressed(kMod, "lockdown key") && !Guest()) {
        const bool on = !On("lockdown");
        ml->SetSetting(kMod, "lockdown", on ? "true" : "false");
        ml->Toast(on ? "LOCKDOWN ON: guests cannot spawn vehicles" : "Lockdown off: everybody can spawn again");
        ml->Log(kMod, on ? "lockdown on" : "lockdown off");
        g_next = 0;
        g_remind = GetTickCount64() + 300000;
    }
    const ULONGLONG now = GetTickCount64();
    Card(now);
    Map(site, now);
    static ULONGLONG sent;
    if (g_orders && now >= sent) { sent = now + 700; if (Guest()) g_orders = 0; else Send(site); }
    for (int i = 0; i < 8; i++) {
        Say& y = g_say[i];
        if (!y.left || now < y.next) continue;
        if (Guest() || !g_joined[i]) { y.left = 0; continue; }
        static const GameText kAny = { "truck", 5 };          // the answer names a vehicle, but a guest is only shown the text
        Game<AnswerFn>(kAnswer)(site, 2, i, -1, &kAny, y.text);
        y.next = now + 4000; y.left--;
    }
    if (site && now >= g_lookAt) {
        g_lookAt = now + 500;
        if (!Guest() && g_areas && On("tell areas")) Areas(site, now); else for (int i = 0; i < 8; i++) { g_inside[i] = 0; g_spot[i].until = g_spot[i].next = 0; }
        if (!Guest() && On("tell vehicles")) Rides(site, now); else for (int i = 0; i < 8; i++) { g_wheel[i] = 0; g_got[i] = {}; g_ride[i].until = 0; }
    }
    Notes(now);
    for (int i = 0; i < 8; i++) {                         // after what the host says, never over it, and never two at once
        static ULONGLONG free[8];
        const bool ride = g_ride[i].until != 0;
        auto* until = ride ? &g_ride[i].until : &g_spot[i].until;
        if (!*until || g_say[i].left || now < g_say[i].next || now < free[i]) continue;
        if (!Guest() && g_joined[i] && i != Me() && now < *until) {
            static const GameText kAny = { "truck", 5 };
            Game<AnswerFn>(kAnswer)(site, 2, i, -1, &kAny, ride ? g_ride[i].text : g_spot[i].text);
            free[i] = now + 3000;
            if (ride) g_spot[i].next = 0;
            else if (g_spot[i].stay > kUsual) { g_spot[i].last = now + (ULONGLONG)(g_spot[i].stay - kUsual) * 1000; g_spot[i].next = now + 4000 < g_spot[i].last ? now + 4000 : g_spot[i].last; }
        }
        *until = 0;
    }
    for (int i = 0; i < 8; i++) {                         // the name of a zone that stays longer
        auto& t = g_spot[i];
        if (!t.next || now < t.next) continue;
        if (Guest() || !g_joined[i] || i == Me() || !site || g_say[i].left || now < g_say[i].next || t.until || g_ride[i].until) { t.next = 0; continue; }
        static const GameText kAny = { "truck", 5 };
        Game<AnswerFn>(kAnswer)(site, 2, i, -1, &kAny, t.text);
        t.next = t.next >= t.last ? 0 : t.next + 4000 < t.last ? t.next + 4000 : t.last;
    }
    if (now < g_next) return;
    g_next = now + 2000;
    if (!Guest()) Files();
    if (On("live list")) Live(site, now);
    if (Guest() || !On("lockdown")) { g_remind = 0; return; }
    if (now >= g_remind) { if (!On("quiet")) ml->Toast("The lockdown is on: guests cannot spawn vehicles"); g_remind = now + 300000; }     // so that nobody forgets it
}

static bool Starts(uint32_t rva, const char* bytes, size_t n) { return !memcmp((const char*)ml->game + rva, bytes, n); }
extern "C" __attribute__((externally_visible)) BOOL WINAPI DllMain(HINSTANCE h, DWORD why, LPVOID) {
    if (why != DLL_PROCESS_ATTACH) return TRUE;
    DisableThreadLibraryCalls(h);
    if (!(ml = MLBind())) return TRUE;
    if (ml->version < 5 || !ml->game_id || strcmp(ml->game_id, kGameBuild)) { ml->Log(kMod, "OFF: made for game build %s only", kGameBuild); return TRUE; }
    DWORD n = GetModuleFileNameW(h, g_live, MAX_PATH);
    while (n && g_live[n - 1] != L'\\' && g_live[n - 1] != L'/') n--;
    g_live[n] = 0;
    lstrcpyW(g_new, g_live); lstrcpyW(g_keepFile, g_live); lstrcpyW(g_limitFile, g_live); lstrcpyW(g_playerFile, g_live); lstrcpyW(g_orderFile, g_live); lstrcpyW(g_zoneFile, g_live); lstrcpyW(g_welcomeFile, g_live); lstrcpyW(g_kindFile, g_live); lstrcpyW(g_fleetFile, g_live);
    lstrcpyW(g_mapFile, g_live); lstrcatW(g_mapFile, L"map.bin");
    lstrcatW(g_live, L"live.txt"); lstrcatW(g_new, L"live.new"); lstrcatW(g_keepFile, L"protected.txt"); lstrcatW(g_limitFile, L"..\\whitelist\\limits.txt"); lstrcatW(g_playerFile, L"..\\whitelist\\players.txt"); lstrcatW(g_orderFile, L"orders.txt"); lstrcatW(g_zoneFile, L"zones.txt"); lstrcatW(g_welcomeFile, L"welcome.txt"); lstrcatW(g_fleetFile, L"fleet.txt"); lstrcatW(g_kindFile, L"..\\whitelist\\keep.txt");
    SYSTEMTIME st;
    GetLocalTime(&st);
    g_run = ((((uint64_t)st.wDay * 24 + st.wHour) * 60 + st.wMinute) * 60 + st.wSecond) * 1000 + st.wMilliseconds + 1;
    const bool ok = n && Starts(kSendBack, "\x41\x57\x41\x56\x41\x55\x41\x54\x55\x57\x56\x53\x48\x83\xEC\x58", 16) && Starts(kMayGo, "\x53\x48\x83\xEC\x30\x89\xD3\x45\x89\xC1\x4C\x3B\x89\x68\x57\x01", 16) &&
        Starts(kInUse, "\x48\x8B\x81\x18\x5C\x01\x00\x44\x8B\x91\x14\x5C\x01\x00\x44\x39", 16) &&
        Starts(kRowOf, "\x57\x56\x53\x48\x83\xEC\x20\x4C\x8B\x81\x68\x57\x01", 13) &&
        Starts(kCatalog, "\x41\x57\x41\x56\x41\x55\x41\x54\x55\x57\x56\x53\x48\x81\xEC\x68", 16) && Starts(kMayMove, "\x53\x48\x83\xEC\x20\x49\x89\xC8\x80\xB9\xBA\x63\x01\x00\x00\x75", 16) && Starts(kSize, "\x41\x57\x41\x56\x41\x55\x41\x54\x55\x57\x56\x53\x48\x81\xEC\x58", 16) && Starts(kSearch, "\x41\x54\x55\x57\x56\x53\x48\x81\xEC\xB0\x00\x00\x00\xC5\xF8\x11", 16) && Starts(kPut, "\x57\x56\x53\x48\x81\xEC\x90\x00\x00\x00\xC5\xF8\x11\xB4\x24\x80", 16) && Starts(kStation, "\x41\x56\x55\x57\x56\x53\x48\x81\xEC\x10\x01\x00\x00\xC5\xF8\x11", 16) && Starts(kPose, "\x53\x48\x83\xEC\x20\x48\x8B\x42\x28\x48\x8B\x50\x38\x44\x89\x44", 16) && Starts(kFree, "\xE9\xAB\x58\xCD\xFF\x90\x90\x90\x90\x90\x90\x90\x90\x90\x90\x90", 16) && Starts(kAnswer, "\x41\x57\x41\x56\x41\x55\x41\x54\x55\x57\x56\x53\x48\x81\xEC\x48", 16) &&
        ml->HookCall(kMod, kAtOrder, kCheck, (void*)&Order, (void**)&g_order) && ml->HookCall(kMod, kAtMayGo, kMayGo, (void*)&MayGo, (void**)&g_mayGo) &&
        ml->Subscribe(kMod, ML_TICK, (void*)&Tick);
    g_canKick = ok && Starts(kKick, "\x41\x57\x41\x56\x55\x57\x56\x53\x48\x81\xEC\xE8\x00\x00\x00\x0F\xB6\x81\xBC\x1B\x00\x00", 22) && Starts(kFriends, "\x53\x48\x83\xEC\x20\x38\x91\x14\x13\x00\x00", 11) &&
        ml->HookCall(kMod, kAtFriends, kFriends, (void*)&Friends, (void**)&g_friends);      // all else works without it
    if (ok) ml->Subscribe(kMod, ML_FRAME, (void*)&Frame);      // without it the loader's card is used
    ml->Log(kMod, ok ? "ON: watching the game you host, limits and lockdown ready" : "OFF: this game is not as expected");
    return TRUE;
}

// ---- Dear ImGui (MIT licence), for host_card.h
#pragma GCC diagnostic push
#pragma GCC diagnostic ignored "-Wall"
#pragma GCC diagnostic ignored "-Wextra"
#pragma GCC diagnostic ignored "-Wunused-function"
#pragma GCC optimize("Os")
#include "imgui.cpp"
#include "imgui_draw.cpp"
#include "imgui_tables.cpp"
#include "imgui_widgets.cpp"
#pragma GCC diagnostic pop
