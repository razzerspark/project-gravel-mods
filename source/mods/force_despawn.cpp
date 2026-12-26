// Force Despawn: in a game you host you send any empty vehicle back to the yard without asking whose it is. By razzerspark.
// In the game's own list "send back" asks the owner first. For the host it now goes through at once, by the same way that an
// owner's yes takes. A key does it for the vehicle beside you: once to see which, again to do it. Guests still have to ask.
#include "modloader.h"
#include <string.h>

static const char kMod[] = "force_despawn";
static const char kBuild[] = "8bc760ee0dcf";
static const uint32_t kSendBack = 0x10BE590;              // the host sends one back for a player: (site, player, number, agreed)
static const uint32_t kMayGo = 0x109D710;                 // may it go: (site, player, number) -> why not, or null
static const uint32_t kRowOf = 0xD521B0;                  // the catalog id of a machine on the site: (site, number)
static const uint32_t kCatalog = 0x5837E0;                // the station's catalog: its own rows, then the mods'
struct Text { const char* p; uint64_t n; };
struct Row { const char *id, *name, *low; uint64_t type; };
struct Span { const Row* p; uint64_t n; };
struct Person { int player; int pad; Text name; char rest[0x10]; };
static_assert(sizeof(Person) == 0x28 && sizeof(Row) == 0x20, "the game's layouts");
typedef bool (*SendBackFn)(uintptr_t site, int player, int machine, int agreed);
typedef const char* (*MayGoFn)(uintptr_t site, int player, int machine);
typedef const Text* (*RowFn)(uintptr_t site, uint64_t machine);
typedef void* (*CatalogFn)(Span* out);
typedef void* (*WhereFn)(double* out, uintptr_t machine);

static const MLApi* ml;
static SendBackFn g_send;
template <class F> static F Game(uint32_t rva) { return (F)((uintptr_t)ml->game + rva); }
static bool On(const char* name) {
    char v[16] = "";
    ml->Setting(kMod, name, v, sizeof v);
    return _stricmp(v, "false") && _stricmp(v, "off") && _stricmp(v, "no") && strcmp(v, "0");
}
static bool Guest() { int me = 0; return ml->Session(&me) && me != 0; }
static size_t Add(char* out, size_t n, size_t at, const char* t) { while (*t && at + 1 < n) out[at++] = *t++; out[at] = 0; return at; }
static size_t AddCut(char* out, size_t n, size_t at, const char* t, size_t len, size_t most) {   // at most `most` bytes, whole letters only
    if (len > most) { len = most; while (len && ((unsigned char)t[len] & 0xC0) == 0x80) len--; }
    for (size_t i = 0; i < len && at + 1 < n; i++) out[at++] = (unsigned char)t[i] < 32 ? ' ' : t[i];
    out[at] = 0;
    return at;
}

static uintptr_t MachineAt(uintptr_t site, int number) {
    const uintptr_t* list = *(const uintptr_t* const*)(site + 0x15760);
    return list && number >= 0 && (uint64_t)number < *(const uint64_t*)(site + 0x15768) ? list[number] : 0;
}
static int OwnerOf(uintptr_t site, int number) {          // -1: nobody's
    const unsigned char* owner = *(const unsigned char* const*)(site + 0x15EC8);
    return owner && number >= 0 ? (int)owner[number] - 1 : -1;
}
static void NameOf(uintptr_t site, int player, char* out, size_t n) {
    if (player < 0) { Add(out, n, 0, "nobody"); return; }
    const char no[2] = { (char)(player <= 9 ? '0' + player : '?'), 0 };
    Add(out, n, Add(out, n, 0, "Player "), no);
    const Person* p = *(const Person* const*)(site + 0x16328);
    const uint64_t count = *(const uint64_t*)(site + 0x16330);
    if (!p || count > 64) return;
    for (uint64_t i = 0; i < count; i++)
        if (p[i].player == player && p[i].name.p && p[i].name.n && p[i].name.n <= 256) { AddCut(out, n, 0, p[i].name.p, (size_t)p[i].name.n, 32); return; }
}
static bool ShopName(uintptr_t site, int number, char* out, size_t n) {   // false: not a thing from the shop
    const Text* id = Game<RowFn>(kRowOf)(site, (uint64_t)number);
    Span c = {};
    Game<CatalogFn>(kCatalog)(&c);
    if (!id || !id->p || !c.p || c.n > 4096) return false;
    for (uint64_t i = 0; i < c.n; i++) {
        const char* t = c.p[i].id;
        if (!t || strlen(t) != id->n || memcmp(t, id->p, (size_t)id->n)) continue;
        const char* s = c.p[i].name && *c.p[i].name ? c.p[i].name : t;
        AddCut(out, n, 0, s, strlen(s), 40);
        return true;
    }
    return false;
}
static void Done(uintptr_t site, int number, const char* what, const char* whose) { (void)site; (void)number; ml->Log(kMod, "removed %s of %s", what, whose); }

// the host's own "send back" in the game's list, for a machine that is not theirs: agreed at once
static bool FromList(uintptr_t site, int player, int number, int agreed) {
    int me = 0;
    ml->Session(&me);
    if (agreed || Guest() || player != me || !On("force despawn on") || !MachineAt(site, number)) return g_send(site, player, number, agreed);
    char what[44] = "a machine", whose[41];
    ShopName(site, number, what, sizeof what);
    NameOf(site, OwnerOf(site, number), whose, sizeof whose);
    const bool gone = g_send(site, player, number, 1);
    if (gone) Done(site, number, what, whose);
    return gone;
}

// ---- the key: the nearest one within 12 m
static struct { uintptr_t site, machine; int number; ULONGLONG until; char what[44], whose[41]; } g_pick;
static void Press(uintptr_t site) {
    const ULONGLONG now = GetTickCount64();
    int me = 0;
    ml->Session(&me);
    if (now < g_pick.until && g_pick.site == site && MachineAt(site, g_pick.number) == g_pick.machine) {
        g_pick.until = 0;
        if (const char* why = Game<MayGoFn>(kMayGo)(site, me, g_pick.number)) { char t[120]; Add(t, sizeof t, Add(t, sizeof t, 0, "Not removed: "), why); ml->Toast(t); return; }
        if (Game<SendBackFn>(kSendBack)(site, me, g_pick.number, 1)) {
            char t[120]; Add(t, sizeof t, Add(t, sizeof t, 0, "Removed: "), g_pick.what); ml->Toast(t);
            Done(site, g_pick.number, g_pick.what, g_pick.whose);
        }
        return;
    }
    g_pick.until = 0;
    double at[3] = {};
    const uint64_t n = *(const uint64_t*)(site + 0x15768);
    if (!ml->PlayerPos(site, at) || n > 4096) return;
    const int seat = *(const int*)(site + 0x15B60) == 2 ? *(const int*)(site + 0x15B5C) : -1;
    double best = 12.0 * 12.0;
    int which = -1;
    for (int i = 0; i < (int)n; i++) {
        const uintptr_t m = MachineAt(site, i);
        if (!m || i == seat) continue;
        alignas(32) double p[8] = {};
        const uintptr_t* table = *(const uintptr_t* const*)m;
        ((WhereFn)table[0xF0 / 8])(p, m);
        const double x = p[0] - at[0], y = p[1] - at[1], z = p[2] - at[2], d = x * x + y * y + z * z;
        char t[44];
        if (d < best && ShopName(site, i, t, sizeof t)) { best = d; which = i; memcpy(g_pick.what, t, sizeof t); }
    }
    if (which < 0) { ml->Toast("Force despawn: no vehicle beside you"); return; }
    if (const char* why = Game<MayGoFn>(kMayGo)(site, me, which)) { char t[120]; size_t k = Add(t, sizeof t, 0, g_pick.what); k = Add(t, sizeof t, k, ": "); Add(t, sizeof t, k, why); ml->Toast(t); return; }
    NameOf(site, OwnerOf(site, which), g_pick.whose, sizeof g_pick.whose);
    g_pick.site = site; g_pick.machine = MachineAt(site, which); g_pick.number = which; g_pick.until = now + 6000;
}
static void Tick(uintptr_t site) {
    if (ml->KeyPressed(kMod, "despawn key")) {
        if (Guest() || !On("force despawn on")) return;
        Press(site);
    }
    if (GetTickCount64() >= g_pick.until || g_pick.site != site) return;
    char owner[60], key[24] = "";
    Add(owner, sizeof owner, Add(owner, sizeof owner, 0, "Belongs to: "), g_pick.whose);
    ml->KeyName(kMod, "despawn key", key, sizeof key);
    MLCard c = {};
    c.title = "Force despawn"; c.state = g_pick.what; c.hint = owner; c.keys = 1; c.key[0] = key; c.what[0] = "Again to remove it";
    ml->Card(&c);
}

static bool Starts(uint32_t rva, const char* bytes, size_t n) { return !memcmp((const char*)ml->game + rva, bytes, n); }
BOOL WINAPI DllMain(HINSTANCE h, DWORD why, LPVOID) {
    if (why != DLL_PROCESS_ATTACH) return TRUE;
    DisableThreadLibraryCalls(h);
    if (!(ml = MLBind())) return TRUE;
    if (ml->version < 5 || !ml->game_id || strcmp(ml->game_id, kBuild)) { ml->Log(kMod, "OFF: made for game build %s only", kBuild); return TRUE; }
    const bool ok = Starts(kSendBack, "\x41\x57\x41\x56\x41\x55\x41\x54\x55\x57\x56\x53\x48\x83\xEC\x58", 16) &&
        Starts(kMayGo, "\x53\x48\x83\xEC\x30\x89\xD3\x45\x89\xC1\x4C\x3B\x89\x68\x57\x01", 16) &&
        Starts(kRowOf, "\x57\x56\x53\x48\x83\xEC\x20\x4C\x8B\x81\x68\x57\x01", 13) &&
        Starts(kCatalog, "\x41\x57\x41\x56\x41\x55\x41\x54\x55\x57\x56\x53\x48\x81\xEC\x68", 16) &&
        ml->HookCall(kMod, 0x10BF8CA, kSendBack, (void*)&FromList, (void**)&g_send) && ml->Subscribe(kMod, ML_TICK, (void*)&Tick);
    ml->Log(kMod, ok ? "ON: the host sends any empty vehicle back without asking" : "OFF: this game is not as expected");
    return TRUE;
}
