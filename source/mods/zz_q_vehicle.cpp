// Q Vehicle: in a game you host nobody gets a dirt bike, and the Q key brings everybody the vehicle of your choice.
// By razzerspark. Q (the game's "call the dirt bike") asks the host for a bike to be put beside the player. The host's
// game gets that request here first and lets its bike delivery build, place and hand over the chosen vehicle: on clear ground
// beside the player, who is then put in its seat. Guests need nothing.
#include "modloader.h"
#include <string.h>

static const char kMod[] = "zz_q_vehicle";              // zz: loaded last, so that the other mods judge the vehicle, not the bike
static const char kBuild[] = "8bc760ee0dcf";
static const char kWhy[] = "dirt bikes are turned off by the host";
static const char kBusy[] = "your last one is still in use";
static const uint32_t kCheck = 0xD52AD0;                  // the order check: (site, player, row) -> why not, or null
static const uint32_t kMenuCheck = 0xD52B80;              // the same as the menu and Q ask it: (site, row)
static const uint32_t kAsk = 0xD52C60;                    // this player's order beside them: (site, row, why, call)
static const uint32_t kBring = 0x10BAC40;                 // the host's delivery: (site, player, row, why, call) -> its number, -1
static const uint32_t kReply = 0x109E700;                 // the host's answer to everyone
static const uint32_t kSendBack = 0x10BE590;              // the host sends one back for a player: (site, player, number, 0)
static const uint32_t kMayGo = 0x109D710;                 // may it go: (site, player, number) -> why not, or null
static const uint32_t kRowOf = 0xD521B0;                 // the catalog id of a machine on the site: (site, number)
static const uint32_t kMake = 0x10B36F0;                  // builds one: (site, row) -> its number
static const uint32_t kSpot = 0xD5CBC0;                   // a bike's place beside a player: (out, site, walker, number)
static const uint32_t kPut = 0xFA6860;                    // puts a bike there: (site, number, x, z, yaw, null)
static const uint32_t kPutDown = 0xD5E420;                // puts any vehicle down, as at the station: (site, number, player, { x, z, yaw }, 1)
static const uint32_t kSize = 0xD4E440;                   // the ground a vehicle takes up: (site, number, 0, out Size)
static const uint32_t kSearch = 0xD4FBF0;                 // room for that near a point: flat, dry, nothing in the way
static const uint32_t kWhere = 0x1BE01D0;                 // where a walker stands: (out four doubles, walker)
static const uint32_t kFree = 0x1CFA970;
static const uint32_t kGetIn = 0xDB1C90;                  // this player gets in, as with the key at the door: (site, number)
static const uint32_t kCatalog = 0x5837E0;                // the station's catalog: its own rows, then the mods'
struct Text { const char* p; uint64_t n; };               // how the game passes a name
struct Row { const char *id, *name, *low; uint64_t type; };
struct Span { const Row* p; uint64_t n; };
typedef const char* (*CheckFn)(uintptr_t site, int player, const Text* row);
typedef const char* (*CheckFnNo)(uintptr_t site, int player, int machine);
typedef const char* (*MenuCheckFn)(uintptr_t site, const Text* row);
typedef int (*AskFn)(uintptr_t site, const Text* row, void* why, int call);
typedef int (*BringFn)(uintptr_t site, int player, const Text* row, void* why, int call);
typedef void* (*ReplyFn)(void* out, uintptr_t site, int kind, int player, int machine, const Text* row, const Text* why);
typedef bool (*SendBackFn)(uintptr_t site, int player, int machine, int board);
typedef const Text* (*RowFn)(uintptr_t site, uint64_t machine);
typedef void* (*CatalogFn)(Span* out);
struct Spot { float x, z, yaw; bool ok; };
struct Size { float minX, maxX, minZ, maxZ, high; int pad; void* bodies; uint64_t n, room; };
typedef int (*MakeFn)(uintptr_t site, const Text* row);
typedef Spot* (*SpotFn)(Spot* out, uintptr_t site, uintptr_t walker, int machine);
typedef void (*PutFn)(uintptr_t site, uint64_t machine, float x, float z, float yaw, void* none);
typedef bool (*PutDownFn)(uintptr_t site, uint64_t machine, int player, const float* at, int settle);
typedef bool (*SizeFn)(uintptr_t site, uint64_t machine, int world, Size* out);
typedef bool (*SearchFn)(uintptr_t site, const Size* size, float x, float z, float yaw, float turn, float from, float to, float* outX, float* outZ, int vehicle);
typedef void* (*WhereFn)(double* out, uintptr_t walker);
typedef void (*FreeFn)(void* p);
typedef void (*GetInFn)(uintptr_t site, uint64_t machine);

static const MLApi* ml;
static CheckFn g_order, g_beside, g_menu;
static MenuCheckFn g_qMenu;
static AskFn g_qAsk;
static BringFn g_bringMe, g_bringGuest, g_callGuest;
static ReplyFn g_reply;
static MakeFn g_make; static SpotFn g_spot; static PutFn g_put;
static bool g_seat;                                       // the chosen one has a driver's seat; a trailer has none
template <class F> static F Game(uint32_t rva) { return (F)((uintptr_t)ml->game + rva); }

static size_t Add(char* out, size_t n, size_t at, const char* t) { while (*t && at + 1 < n) out[at++] = *t++; out[at] = 0; return at; }
static size_t AddCut(char* out, size_t n, size_t at, const char* t, size_t len, size_t most) {   // at most `most` bytes, whole letters only
    if (len > most) { len = most; while (len && ((unsigned char)t[len] & 0xC0) == 0x80) len--; }
    for (size_t i = 0; i < len && at + 1 < n; i++) out[at++] = (unsigned char)t[i] < 32 ? ' ' : t[i];
    out[at] = 0;
    return at;
}
static uint64_t Hash(const char* t, size_t n) {           // letter case does not count
    uint64_t h = 1469598103934665603ull;
    for (size_t i = 0; i < n; i++) { unsigned char c = (unsigned char)t[i]; if (c >= 'A' && c <= 'Z') c += 32; h = (h ^ c) * 1099511628211ull; }
    return h;
}
static bool On(const char* name) {                        // a true / false setting, read live
    char v[16] = "";
    ml->Setting(kMod, name, v, sizeof v);
    return _stricmp(v, "false") && _stricmp(v, "off") && _stricmp(v, "no") && strcmp(v, "0");
}
static int Num(const char* name, int normal, int least, int most) {   // a whole number, read live; anything else counts as the normal one
    char v[16] = "";
    ml->Setting(kMod, name, v, sizeof v);
    const char* p = v;
    while (*p == ' ') p++;
    if (*p < '0' || *p > '9') return normal;
    int n = 0;
    while (*p >= '0' && *p <= '9' && n < 10000) n = n * 10 + *p++ - '0';
    return n < least ? least : n > most ? most : n;
}
static bool Guest() { int me = 0; return ml->Session(&me) && me != 0; }   // in someone else's game: their rules
static bool IsBike(const Text* r) { return r && r->p && r->n == 8 && !memcmp(r->p, "dirtbike", 8); }

// ---- what Q brings
static char g_id[128], g_show[44];                        // "" = Q brings nothing, as before
static Text g_want = { g_id, 0 };
// The usual one, or for this order the player's own: Host Tools 1.4 knows who gets what.
struct Choice { const Text* id; const char* show; bool seat; };
static Choice g_now = { &g_want, g_show, false };
static bool Swaps() { return g_want.n != 0 && !Guest() && On("q vehicle on"); }
static bool g_inMenu, g_inAsk, g_inBring;                 // this very check / order / delivery is Q's
static wchar_t g_names[MAX_PATH + 32];
static char g_text[256 * 1024];
static uint64_t g_seen;

static bool IsVehicle(const Row& r) { const uint16_t t = (uint16_t)r.type; return (t == 0x100 || t == 0x102) && r.id && *r.id; }
static const char* NameOfRow(const Row& r) { return r.name && *r.name ? r.name : r.id; }
// "vehicle names.txt" beside the mod: "id <tab> name" for each, for looking up and for the CHOOSE bat
static void WriteNames(const Span& c) {
    size_t at = 0;
    g_text[0] = 0;
    for (uint64_t i = 0; i < c.n && at + 300 < sizeof g_text; i++) {
        if (!IsVehicle(c.p[i]) || !strcmp(c.p[i].id, "dirtbike")) continue;
        at = AddCut(g_text, sizeof g_text, at, c.p[i].id, strlen(c.p[i].id), 120);
        at = Add(g_text, sizeof g_text, at, "\t");
        at = AddCut(g_text, sizeof g_text, at, NameOfRow(c.p[i]), strlen(NameOfRow(c.p[i])), 100);
        at = Add(g_text, sizeof g_text, at, "\r\n");
    }
    HANDLE f = CreateFileW(g_names, GENERIC_WRITE, FILE_SHARE_READ, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (f == INVALID_HANDLE_VALUE) return;
    DWORD w = 0;
    WriteFile(f, g_text, (DWORD)at, &w, nullptr);
    CloseHandle(f);
}
static void Look() {                                      // once a second: another choice, or other vehicles?
    if (Guest()) { g_seen = 0; g_want.n = 0; return; }
    Span c = {};
    Game<CatalogFn>(kCatalog)(&c);
    if (!c.p || !c.n || c.n > 4096) return;
    char v[128] = "";
    ml->Setting(kMod, "q vehicle", v, sizeof v);
    size_t from = 0, n = strlen(v);
    while (n && (unsigned char)v[n - 1] <= 32) n--;
    while (from < n && (unsigned char)v[from] <= 32) from++;
    n -= from;
    const uint64_t rows = Hash((const char*)c.p, (size_t)c.n * sizeof(Row)), want = Hash(v + from, n), seen = (rows * 31 + want) | 1;
    static uint64_t rowsSeen;
    if (rows != rowsSeen) { rowsSeen = rows; WriteNames(c); }
    if (seen == g_seen) return;
    g_seen = seen;
    g_want.n = 0;
    if (!n || want == Hash("none", 4)) { ml->Log(kMod, "Q brings nothing"); return; }
    for (int byName = 0; byName < 2; byName++)            // the game's id first, then the name in the shop
        for (uint64_t i = 0; i < c.n; i++) {
            if (!IsVehicle(c.p[i]) || !strcmp(c.p[i].id, "dirtbike") || strlen(c.p[i].id) >= sizeof g_id) continue;
            const char* t = byName ? NameOfRow(c.p[i]) : c.p[i].id;
            if (Hash(t, strlen(t)) != want) continue;
            const size_t k = Add(g_id, sizeof g_id, 0, c.p[i].id);
            AddCut(g_show, sizeof g_show, 0, NameOfRow(c.p[i]), strlen(NameOfRow(c.p[i])), 40);
            g_want.n = k;
            g_seat = (uint16_t)c.p[i].type == 0x100;
            ml->Log(kMod, "Q brings: %s [%s]", g_show, g_id);
            return;
        }
    ml->Log(kMod, "Q brings nothing: this game has no vehicle called \"%s\"", v + from);
}

// ---- each player's last one, so that a Q takes the old one away
// The Blocked Attempts Log mod, when it is installed: it writes down who tried what.
static void Keep(const char* who, const char* what) {
    typedef void (*KeepFn)(const char*, const char*);
    const HMODULE m = GetModuleHandleW(L"blocked_attempts_log.dll");
    const KeepFn f = m ? (KeepFn)(void*)GetProcAddress(m, "PG_Keep") : nullptr;
    if (f) f(who, what);
}
static bool Blocked(const Text* row, int player) {
    if (!IsBike(row) || Guest() || !On("q vehicle on")) return false;
    int me = 0;
    ml->Session(&me);
    return !(player == me && On("host can spawn anything"));
}

struct Last { uintptr_t site, machine; int number; ULONGLONG when; int quick; };      // quick: how many in a row, each soon after the one before
static Last g_last[8];
static uintptr_t MachineAt(uintptr_t site, int number) {
    const uintptr_t* list = *(const uintptr_t* const*)(site + 0x15760);
    return list && number >= 0 && (uint64_t)number < *(const uint64_t*)(site + 0x15768) ? list[number] : 0;
}
static int LastOf(uintptr_t site, int player) {           // its number, while it is on the site and still theirs
    if (player < 0 || player > 7) return -1;
    const Last& l = g_last[player];
    const unsigned char* owner = *(const unsigned char* const*)(site + 0x15EC8);
    if (l.site != site || !l.machine || MachineAt(site, l.number) != l.machine || !owner || owner[l.number] != player + 1) return -1;
    return l.number;
}

// The site's roster, the list behind the game's own "... joined" note: { data, count } of { player, name }.
struct Person { int player; int pad; Text name; char rest[0x10]; };
static_assert(sizeof(Person) == 0x28 && sizeof(Row) == 0x20, "the game's layouts");
static void NameOf(uintptr_t site, int player, char* out, size_t n) {
    const char no[2] = { (char)(player >= 0 && player <= 9 ? '0' + player : '?'), 0 };
    Add(out, n, Add(out, n, 0, "Player "), no);
    const Person* p = *(const Person* const*)(site + 0x16328);
    const uint64_t count = *(const uint64_t*)(site + 0x16330);
    if (!p || count > 64) return;
    for (uint64_t i = 0; i < count; i++)
        if (p[i].player == player && p[i].name.p && p[i].name.n && p[i].name.n <= 256) { AddCut(out, n, 0, p[i].name.p, (size_t)p[i].name.n, 32); return; }
}

// ---- the host's note. The loader shows one for 2.5 s, so it is handed in again until its time is up.
static bool g_ready;                                      // kRowOf is where it should be
static char g_note[96];
static ULONGLONG g_until, g_next, g_look;
static void Note(const char* a, const char* b, const char* c) {
    Add(g_note, sizeof g_note, Add(g_note, sizeof g_note, Add(g_note, sizeof g_note, 0, a), b), c);
    ml->Toast(g_note);
    const ULONGLONG now = GetTickCount64();
    g_next = now + 1000;
    g_until = now + 4000;                                 // the last one stays its 2.5 s: about 6 s in all
}
// Q first calls a dirt bike that stands about on the map, without asking the host. So none is left standing: once a second the
// free ones go back the game's own way. One with somebody in it stays until they get off.
static void Clear(uintptr_t site) {
    if (Guest() || !On("q vehicle on")) return;
    const unsigned char* owner = *(const unsigned char* const*)(site + 0x15EC8);
    const uint64_t n = *(const uint64_t*)(site + 0x15768);
    if (!owner || n > 4096) return;
    int me = 0;
    ml->Session(&me);
    static struct { uintptr_t machine; ULONGLONG again; } tried[16];
    static unsigned next;
    const ULONGLONG now = GetTickCount64();
    for (uint64_t i = 0; i < n; i++) {
        const uintptr_t m = MachineAt(site, (int)i);
        if (!m || !IsBike(Game<RowFn>(kRowOf)(site, i))) continue;
        const int whose = owner[i] ? owner[i] - 1 : me;
        if (whose == me && On("host can spawn anything")) continue;
        bool wait = false;
        for (const auto& t : tried) wait |= t.machine == m && now < t.again;
        if (wait || Game<CheckFnNo>(kMayGo)(site, whose, (int)i)) continue;
        tried[next++ % 16] = { m, now + 30000 };          // the game may say no after all: not again at once
        Game<SendBackFn>(kSendBack)(site, whose, (int)i, 0);
        ml->Log(kMod, "a parked dirt bike went back to the yard");
        return;                                           // one a second: the list may have changed
    }
}
static void Tick(uintptr_t site) {
    if (ml->KeyPressed(kMod, "switch key") && !Guest()) {
        const bool on = !On("q vehicle on");
        ml->SetSetting(kMod, "q vehicle on", on ? "true" : "false");
        ml->Toast(on ? "No dirt bikes: on" : "No dirt bikes: off, Q is a dirt bike again");
    }
    const ULONGLONG now = GetTickCount64();
    if (now >= g_look) { g_look = now + 1000; Look(); if (g_ready) Clear(site); }
    if (!g_until) return;
    if (now >= g_until) { g_until = 0; return; }
    if (now >= g_next) { ml->Toast(g_note); g_next = now + 1000; }
}

// ---- the checks
// How long until the next Q. Somebody who asks for one after the other waits longer each time, from the fourth on; a quiet
// minute after the wait and it is as at first. Not the host.
static ULONGLONG Wait(int player) {
    ULONGLONG wait = (ULONGLONG)Num("q cooldown seconds", 5, 0, 600) * 1000;
    int me = 0;
    ml->Session(&me);
    const int more = g_last[player].quick - 2;
    if (more > 0 && player != me && wait < 120000 && On("longer waits")) { wait <<= more > 5 ? 5 : more; if (wait > 120000) wait = 120000; }
    return wait;
}
// every delivery beside a player, a guest's request included: the one that decides
static const char* Order(uintptr_t site, int player, const Text* row) {
    if (g_inBring) {
        // Presses in a row: the second one would take the vehicle away that the player is just getting into.
        if (player >= 0 && player < 8 && g_last[player].site == site) {
            const ULONGLONG wait = Wait(player), gone = GetTickCount64() - g_last[player].when;
            if (gone < wait) {
                static char t[64];
                const char s[4] = { (char)('0' + (wait - gone + 999) / 1000 / 100 % 10), (char)('0' + (wait - gone + 999) / 1000 / 10 % 10), (char)('0' + (wait - gone + 999) / 1000 % 10), 0 };
                Add(t, sizeof t, Add(t, sizeof t, Add(t, sizeof t, 0, "wait "), s[0] != '0' ? s : s[1] != '0' ? s + 1 : s + 2), " s, then press Q again");
                return t;
            }
        }
        const int old = On("one each") ? LastOf(site, player) : -1;
        if (old >= 0 && Game<CheckFnNo>(kMayGo)(site, player, old)) return kBusy;
        return g_order(site, player, g_now.id);
    }
    if (!Blocked(row, player)) return g_order(site, player, row);
    int me = 0;
    ml->Session(&me);
    if (player != me) {
        char who[41];
        NameOf(site, player, who, sizeof who);
        ml->Log(kMod, "%s (player %d) tried to spawn a dirt bike: refused", who, player);
        Keep(who, "Dirt bike");
        if (On("tell the host")) Note(who, " tried to spawn a dirt bike", "");
    }
    return kWhy;
}
static const char* Beside(uintptr_t site, int player, const Text* row) {
    if (g_inAsk && IsBike(row) && Swaps()) return g_beside(site, player, &g_want);
    return Blocked(row, player) ? kWhy : g_beside(site, player, row);
}
static const char* Menu(uintptr_t site, int player, const Text* row) {
    if (g_inMenu && IsBike(row) && Swaps()) return g_menu(site, player, &g_want);
    return Blocked(row, player) ? kWhy : g_menu(site, player, row);
}
// the host pressed Q: first "could I have one?", then, a moment later, the order
static const char* QMenu(uintptr_t site, const Text* row) { g_inMenu = true; const char* r = g_qMenu(site, row); g_inMenu = false; return r; }

// ---- the delivery: a call for a bike becomes an ordinary delivery of the chosen vehicle
static bool Seats(bool seat) { return seat && On("automatic entry"); }
static float Most(float a, float b) { return a > b ? a : b; }
static float Off(float a) { return a < 0 ? -a : a; }
static int g_for = -1, g_old = -1;                        // the player this delivery is for, and the one that goes back for it
// for Host Tools, which counts vehicles: the one that goes back is not there any more in a moment
extern "C" __declspec(dllexport) int PG_Replaces(int player) { return g_inBring && player == g_for ? g_old : -1; }
extern "C" __declspec(dllexport) int PG_Bringing(int player) { return g_inBring && player == g_for; }      // is it the Q key that asks
// the three steps of a bike's delivery, for a vehicle of any size
static int Make(uintptr_t site, const Text* row) { return g_make(site, g_inBring ? g_now.id : row); }
static Spot* Place(Spot* out, uintptr_t site, uintptr_t walker, int machine) {
    if (!g_inBring) return g_spot(out, site, walker, machine);
    *out = {};
    Size s = {};
    if (Game<SizeFn>(kSize)(site, (uint64_t)machine, 0, &s)) {
        alignas(32) double at[8] = {};
        Game<WhereFn>(kWhere)(at, walker);
        const float yaw = *(const float*)(walker + 0x1190), wide = Most(Off(s.minX), Off(s.maxX)), lng = Most(Off(s.minZ), Off(s.maxZ));
        // as near as it can be without touching the player: a long one by its length, a squarish one by its corners
        const float from = Most(wide * 1.6f < lng ? lng + 1.2f : wide + lng + 1.2f, (float)Num("q distance", 3, 1, 30));
        const float to = from + (float)Num("q search radius", 12, 2, 60);
        for (int way = 0; way < (On("match player direction") ? 1 : 2) && !out->ok; way++) {      // the player's way, else across it
            out->yaw = yaw + (float)way * 1.5707964f;
            out->ok = Game<SearchFn>(kSearch)(site, &s, (float)at[0], (float)at[2], out->yaw, 0.0f, from, to, &out->x, &out->z, 1);
        }
    }
    if (s.bodies) Game<FreeFn>(kFree)(s.bodies);
    return out;
}
static void Put(uintptr_t site, uint64_t machine, float x, float z, float yaw, void* none) {
    if (!g_inBring) { g_put(site, machine, x, z, yaw, none); return; }
    const float at[3] = { x, z, yaw };
    Game<PutDownFn>(kPutDown)(site, machine, g_for, at, 1);
}

static void Choose(uintptr_t site, int player) {          // what this player gets; the usual one when theirs is not in the game
    static char id[128], show[44];
    static Text own = { id, 0 };
    g_now = { &g_want, g_show, g_seat };
    typedef const char* (*Fn)(uintptr_t, int);
    const HMODULE m = GetModuleHandleW(L"host_tools.dll");
    const Fn f = m ? (Fn)(void*)GetProcAddress(m, "PG_QOf") : nullptr;
    const char* want = f ? f(site, player) : nullptr;
    if (!want || !*want || !strcmp(want, "dirtbike")) return;
    Span c = {};
    Game<CatalogFn>(kCatalog)(&c);
    if (!c.p || c.n > 4096) return;
    for (uint64_t i = 0; i < c.n; i++) {
        if (!IsVehicle(c.p[i]) || _stricmp(c.p[i].id, want) || strlen(c.p[i].id) >= sizeof id) continue;
        own.n = Add(id, sizeof id, 0, c.p[i].id);
        AddCut(show, sizeof show, 0, NameOfRow(c.p[i]), strlen(NameOfRow(c.p[i])), 40);
        g_now = { &own, show, (uint16_t)c.p[i].type == 0x100 };
        return;
    }
}
static int Bring(BringFn to, uintptr_t site, int player, const Text* row, void* why, int call) {
    if (!(call & 0xFF) || !IsBike(row) || !Swaps()) return to(site, player, row, why, call);
    const int old = On("one each") ? LastOf(site, player) : -1;
    Choose(site, player);
    g_inBring = true; g_for = player; g_old = old;
    const int number = to(site, player, row, why, call);
    g_inBring = false;
    if (number < 0) return number;
    if (old >= 0 && old != number) Game<SendBackFn>(kSendBack)(site, player, old, 0);
    if (player >= 0 && player < 8) {
        const ULONGLONG t = GetTickCount64();
        const bool soon = g_last[player].site == site && g_last[player].when && t - g_last[player].when < Wait(player) + 60000;
        g_last[player] = { site, MachineAt(site, number), number, t, soon ? g_last[player].quick + 1 : 0 };
    }
    int me = 0;
    ml->Session(&me);
    char who[41];
    NameOf(site, player, who, sizeof who);
    ml->Log(kMod, "Q: %s (player %d) got %s", who, player, g_now.show);
    if (player != me && On("tell the host")) Note(who, " pressed Q and got: ", g_now.show);
    return number;
}
// The host's own: the game would now seat them as on a bike. So it is told there is nothing more to do, and once it is
// done the host gets in as with the key at the door.
static int g_getIn = -1;
static int BringMe(uintptr_t site, int player, const Text* row, void* why, int call) {
    const bool swap = (call & 0xFF) && IsBike(row) && Swaps();
    const int r = Bring(g_bringMe, site, player, row, why, call);
    if (!swap || r < 0) return r;
    if (Seats(g_seat)) g_getIn = r;
    return -2;
}
static int QAsk(uintptr_t site, const Text* row, void* why, int call) {
    g_inAsk = true; g_getIn = -1;
    const int r = g_qAsk(site, row, why, call);
    g_inAsk = false;
    if (g_getIn >= 0 && MachineAt(site, g_getIn)) Game<GetInFn>(kGetIn)(site, (uint64_t)g_getIn);
    g_getIn = -1;
    return r;
}
static int BringGuest(uintptr_t site, int player, const Text* row, void* why, int call) { return Bring(g_bringGuest, site, player, row, why, call); }
static int CallGuest(uintptr_t site, int player, const Text* row, void* why, int call) { return Bring(g_callGuest, site, player, row, why, call); }
// The answer to everyone. Kind 6 is "called": that player's game gets in by itself. A trailer has no seat, so it is just brought,
// and so is everything when automatic entry is off.
static void* Reply(void* out, uintptr_t site, int kind, int player, int machine, const Text* row, Text* why) {
    if (!g_inBring) return g_reply(out, site, kind, player, machine, row, why);
    static const char kBike[] = "no clear ground near you for the dirt bike", kRoom[] = "no clear flat ground here, move and retry";
    static_assert(sizeof kRoom <= sizeof kBike, "it is written over the other");
    if (machine < 0 && why && why->n == sizeof kBike - 1 && !memcmp(why->p, kBike, sizeof kBike - 1)) { memcpy((char*)why->p, kRoom, sizeof kRoom); why->n = sizeof kRoom - 1; }
    return g_reply(out, site, machine >= 0 && !Seats(g_now.seat) ? 0 : kind, player, machine, g_now.id, why);
}

static bool Starts(uint32_t rva, const char* bytes, size_t n) { return !memcmp((const char*)ml->game + rva, bytes, n); }
BOOL WINAPI DllMain(HINSTANCE h, DWORD why, LPVOID) {
    if (why != DLL_PROCESS_ATTACH) return TRUE;
    DisableThreadLibraryCalls(h);
    if (!(ml = MLBind())) return TRUE;
    if (ml->version < 5 || !ml->game_id || strcmp(ml->game_id, kBuild)) { ml->Log(kMod, "OFF: made for game build %s only", kBuild); return TRUE; }
    const int a = ml->HookCall(kMod, 0x10BAEEE, kCheck, (void*)&Order, (void**)&g_order);
    const int b = ml->HookCall(kMod, 0xD52D3F, kCheck, (void*)&Beside, (void**)&g_beside);
    const int c = ml->HookCall(kMod, 0xD52C08, kCheck, (void*)&Menu, (void**)&g_menu);
    if (!a || !b || !c) { ml->Log(kMod, "OFF: the order check could not be hooked"); return TRUE; }
    DWORD n = GetModuleFileNameW(h, g_names, MAX_PATH);
    while (n && g_names[n - 1] != L'\\' && g_names[n - 1] != L'/') n--;
    g_names[n] = 0;
    lstrcatW(g_names, L"vehicle names.txt");
    // Q: all of it or none of it. Until the tick has read the choice, and without the tick, these only pass things on.
    const bool q = n && Starts(kSendBack, "\x41\x57\x41\x56\x41\x55\x41\x54\x55\x57\x56\x53\x48\x83\xEC\x58", 16) &&
        Starts(kMayGo, "\x53\x48\x83\xEC\x30\x89\xD3\x45\x89\xC1\x4C\x3B\x89\x68\x57\x01", 16) &&
        Starts(kCatalog, "\x41\x57\x41\x56\x41\x55\x41\x54\x55\x57\x56\x53\x48\x81\xEC\x68", 16) &&
        ml->HookCall(kMod, 0xD60E8A, kMenuCheck, (void*)&QMenu, (void**)&g_qMenu) && ml->HookCall(kMod, 0xDB19A2, kAsk, (void*)&QAsk, (void**)&g_qAsk) &&
        ml->HookCall(kMod, 0xD52DC5, kBring, (void*)&BringMe, (void**)&g_bringMe) && ml->HookCall(kMod, 0xC266FA, kBring, (void*)&BringGuest, (void**)&g_bringGuest) &&
        ml->HookCall(kMod, 0xC26772, kBring, (void*)&CallGuest, (void**)&g_callGuest) && ml->HookCall(kMod, 0x10BADBA, kReply, (void*)&Reply, (void**)&g_reply) &&
        Starts(kPutDown, "\x55\x57\x56\x53\x48\x81\xEC\xE8\x00\x00\x00\x48\x8D\x9C", 14) &&
        Starts(kSize, "\x41\x57\x41\x56\x41\x55\x41\x54\x55\x57\x56\x53\x48\x81", 14) &&
        Starts(kSearch, "\x41\x54\x55\x57\x56\x53\x48\x81\xEC\xB0\x00\x00\x00\xC5", 14) &&
        Starts(kWhere, "\x56\x53\x48\x83\xEC\x58\xC5\xF8\x11\x74\x24\x40\x48\x8B", 14) &&
        Starts(kFree, "\xE9\xAB\x58\xCD\xFF\x90\x90\x90\x90\x90\x90\x90\x90\x90", 14) &&
        Starts(kGetIn, "\x41\x56\x57\x56\x53\x48\x83\xEC\x38\x48\x8B\x81\x18\x5C", 14) &&
        ml->HookCall(kMod, 0x10BAF96, kMake, (void*)&Make, (void**)&g_make) && ml->HookCall(kMod, 0x10BAFC5, kSpot, (void*)&Place, (void**)&g_spot) &&
        ml->HookCall(kMod, 0x10BB015, kPut, (void*)&Put, (void**)&g_put) &&
        (g_ready = Starts(kRowOf, "\x57\x56\x53\x48\x83\xEC\x20\x4C\x8B\x81\x68\x57\x01", 13), ml->Subscribe(kMod, ML_TICK, (void*)&Tick));
    ml->Log(kMod, q ? "ON: no dirt bikes while you host, and Q brings the vehicle you chose" : "OFF: this game is not as expected");
    return TRUE;
}
