// No Dirt Bikes: the host's game refuses dirt bike orders, its own and every guest's.
// It hooks the game's order check, (site, player, row) -> why not, or null, at the calls made for a delivery beside
// a player. No vehicle is ever made, so there is nothing to clean up and nothing for guests to install.
#include "modloader.h"
#include <string.h>

static const char kMod[] = "no_dirt_bikes";
static const char kBuild[] = "8bc760ee0dcf";
static const char kWhy[] = "dirt bikes are turned off by the host";
static const uint32_t kCheck = 0xD52AD0;                  // the game's order check
struct Text { const char* p; uint64_t n; };               // how the game passes a name
typedef const char* (*CheckFn)(uintptr_t site, int player, const Text* row);

static const MLApi* ml;
static CheckFn g_order, g_beside, g_menu;

static bool On(const char* name) {                        // a true / false setting, read live
    char v[16] = "";
    ml->Setting(kMod, name, v, sizeof v);
    return _stricmp(v, "false") && _stricmp(v, "off") && _stricmp(v, "no") && strcmp(v, "0");
}
static bool Blocked(const Text* row, int player) {
    if (!row || !row->p || row->n != 8 || memcmp(row->p, "dirtbike", 8)) return false;
    int me = 0;
    if (ml->Session(&me) && me != 0) return false;        // a guest in someone else's game: their rules
    return On("block dirt bikes") && !(player == me && On("host can spawn anything"));
}

// The site's roster, the list behind the game's own "... joined" note: { data, count } of { player, name }.
struct Person { int player; int pad; Text name; char rest[0x10]; };
static size_t Add(char* out, size_t n, size_t at, const char* t) { while (*t && at + 1 < n) out[at++] = *t++; out[at] = 0; return at; }
// The Blocked Attempts Log mod, when it is installed: it writes down who tried what.
static void Keep(const char* who, const char* what) {
    typedef void (*KeepFn)(const char*, const char*);
    const HMODULE m = GetModuleHandleW(L"blocked_attempts_log.dll");
    const KeepFn f = m ? (KeepFn)(void*)GetProcAddress(m, "PG_Keep") : nullptr;
    if (f) f(who, what);
}
static_assert(sizeof(Person) == 0x28, "a roster entry");
static void NameOf(uintptr_t site, int player, char* out, size_t n) {
    const char no[2] = { (char)(player >= 0 && player <= 9 ? '0' + player : '?'), 0 };
    Add(out, n, Add(out, n, 0, "Player "), no);
    const Person* p = *(const Person* const*)(site + 0x16328);
    const uint64_t count = *(const uint64_t*)(site + 0x16330);
    if (!p || count > 64) return;
    for (uint64_t i = 0; i < count; i++) {
        if (p[i].player != player || !p[i].name.p || !p[i].name.n || p[i].name.n > 256) continue;
        size_t k = (size_t)p[i].name.n;
        if (k > n - 1) { k = n - 1; while (k && ((unsigned char)p[i].name.p[k] & 0xC0) == 0x80) k--; }   // whole letters only
        memcpy(out, p[i].name.p, k);
        out[k] = 0;
        return;
    }
}

// The host's note. The loader shows one for 2.5 s, so it is handed in again until its time is up.
static char g_note[96];
static ULONGLONG g_until, g_next;
static void Tick(uintptr_t) {
    if (!g_until) return;
    const ULONGLONG now = GetTickCount64();
    if (now >= g_until) { g_until = 0; return; }
    if (now >= g_next) { ml->Toast(g_note); g_next = now + 1000; }
}

// every delivery beside a player, a guest's request included: the one that decides
static const char* Order(uintptr_t site, int player, const Text* row) {
    if (!Blocked(row, player)) return g_order(site, player, row);
    int me = 0;
    ml->Session(&me);
    if (player != me) {
        char who[41];
        NameOf(site, player, who, sizeof who);
        ml->Log(kMod, "%s (player %d) tried to spawn a dirt bike: refused", who, player);
        Keep(who, "Dirt bike");
        if (On("tell the host")) {
            Add(g_note, sizeof g_note, Add(g_note, sizeof g_note, 0, who), " tried to spawn a dirt bike");
            ml->Toast(g_note);
            const ULONGLONG now = GetTickCount64();
            g_next = now + 1000;
            g_until = now + 4000;                         // the last one stays its 2.5 s: about 6 s in all
        }
    }
    return kWhy;
}
// the host's own order, and what the host's menu shows
static const char* Beside(uintptr_t site, int player, const Text* row) { return Blocked(row, player) ? kWhy : g_beside(site, player, row); }
static const char* Menu(uintptr_t site, int player, const Text* row) { return Blocked(row, player) ? kWhy : g_menu(site, player, row); }

BOOL WINAPI DllMain(HINSTANCE h, DWORD why, LPVOID) {
    if (why != DLL_PROCESS_ATTACH) return TRUE;
    DisableThreadLibraryCalls(h);
    if (!(ml = MLBind())) return TRUE;
    if (ml->version < 5 || !ml->game_id || strcmp(ml->game_id, kBuild)) {
        ml->Log(kMod, "OFF: made for game build %s only", kBuild);
        return TRUE;
    }
    const int a = ml->HookCall(kMod, 0x10BAEEE, kCheck, (void*)&Order, (void**)&g_order);
    const int b = ml->HookCall(kMod, 0xD52D3F, kCheck, (void*)&Beside, (void**)&g_beside);
    const int c = ml->HookCall(kMod, 0xD52C08, kCheck, (void*)&Menu, (void**)&g_menu);
    if (a && !ml->Subscribe(kMod, ML_TICK, (void*)&Tick)) ml->Log(kMod, "no tick: notes to the host may not show");
    ml->Log(kMod, a ? "ON: dirt bike orders are refused while you host (menu %s)" : "OFF: the order check could not be hooked%s",
            a ? (b && c ? "too" : "not marked") : "");
    return TRUE;
}
