// Vehicle Whitelist: in a game you host, only the vehicles on your list can be spawned. By razzerspark.
// The list is mods\whitelist\whitelist.txt, a folder next to the mod's own. It is read again whenever it is saved.
// It hooks the game's order check, (site, player, row) -> why not, or null, at the calls made for a delivery beside a
// player, a guest's request included. A refused vehicle is never made, and guests need nothing installed.
#include "modloader.h"
#include <string.h>

static const char kMod[] = "vehicle_whitelist";
static const char kBuild[] = "8bc760ee0dcf";
static const char kWhy[] = "this vehicle is not on the host's whitelist";
static const uint32_t kCheck = 0xD52AD0;                  // the game's order check
static const uint32_t kCatalog = 0x5837E0;                // the station's catalog: its own rows, then the mods'
static const unsigned char kCatalogIs[] = { 0x41,0x57,0x41,0x56,0x41,0x55,0x41,0x54,0x55,0x57,0x56,0x53,0x48,0x81,0xEC,0x68 };
static const uint32_t kStock = 34;                        // how many rows are the game's own
struct Text { const char* p; uint64_t n; };               // how the game passes a name
struct Row { const char *id, *name, *low; uint64_t type; };
struct Span { const Row* p; uint64_t n; };
typedef const char* (*CheckFn)(uintptr_t site, int player, const Text* row);
typedef void* (*CatalogFn)(Span* out);

static const MLApi* ml;
static CheckFn g_order, g_beside, g_menu;

// ---- small text helpers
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
    return !_stricmp(v, "true") || !_stricmp(v, "on") || !_stricmp(v, "yes") || !strcmp(v, "1");
}
static bool Guest() { int me = 0; return ml->Session(&me) && me != 0; }   // in someone else's game: their rules

// ---- the vehicles the game knows, and which of them the list allows
struct Vehicle { uint64_t id, name; bool allowed; char show[44]; };
static const uint32_t kMost = 2048;
static Vehicle g_v[kMost];
static uint32_t g_n;
static bool g_ready;                                      // a list was read: until then nothing is refused
static wchar_t g_list[MAX_PATH + 40], g_all[MAX_PATH + 40], g_dir[MAX_PATH + 40], g_first[MAX_PATH + 40];
static char g_text[256 * 1024];

static bool IsVehicle(const Row& r) {                     // machines and trailers; not buckets, bodies, pipes, the station
    const uint16_t t = (uint16_t)r.type;
    return (t == 0x100 || t == 0x102) && r.id && *r.id;
}
static const Vehicle* Find(const Text* row) {
    if (!row || !row->p || !row->n || row->n > 256) return nullptr;
    const uint64_t h = Hash(row->p, (size_t)row->n);
    for (uint32_t i = 0; i < g_n; i++) if (g_v[i].id == h) return &g_v[i];
    return nullptr;
}
static void Take(const Span& c) {
    g_n = 0;
    for (uint64_t i = 0; i < c.n && g_n < kMost; i++) {
        if (!IsVehicle(c.p[i])) continue;
        const char* name = c.p[i].name && *c.p[i].name ? c.p[i].name : c.p[i].id;
        Vehicle& v = g_v[g_n++];
        v.id = Hash(c.p[i].id, strlen(c.p[i].id)); v.name = Hash(name, strlen(name)); v.allowed = false;
        AddCut(v.show, sizeof v.show, 0, name, strlen(name), 40);
    }
}
static uint64_t g_block[32];                              // what a first list starts with switched off
static int g_blocks;
static bool StartsOff(const char* id) { const uint64_t h = Hash(id, strlen(id)); for (int i = 0; i < g_blocks; i++) if (g_block[i] == h) return true; return false; }
// "excavator                        # Excavator" for every vehicle: the game's own, then the mods'
static size_t Lines(const Span& c, size_t at) {
    for (int mods = 0; mods < 2; mods++) {
        bool head = false;
        for (uint64_t i = mods ? kStock : 0; i < (mods ? c.n : (c.n < kStock ? c.n : kStock)); i++) {
            if (!IsVehicle(c.p[i])) continue;
            if (at + 400 > sizeof g_text) return at;
            if (!head) { at = Add(g_text, sizeof g_text, at, mods ? "\r\n# ---- From mods ----\r\n" : "\r\n# ---- The game's own ----\r\n"); head = true; }
            const size_t from = at;
            if (StartsOff(c.p[i].id)) at = Add(g_text, sizeof g_text, at, "#");
            at = AddCut(g_text, sizeof g_text, at, c.p[i].id, strlen(c.p[i].id), 120);
            do g_text[at++] = ' '; while (at - from < 32);
            g_text[at] = 0;
            at = Add(g_text, sizeof g_text, at, "# ");
            const char* name = c.p[i].name && *c.p[i].name ? c.p[i].name : c.p[i].id;
            at = AddCut(g_text, sizeof g_text, at, name, strlen(name), 100);
            at = Add(g_text, sizeof g_text, at, "\r\n");
        }
    }
    return at;
}
static bool Put(const wchar_t* path, size_t n, DWORD how) {
    HANDLE f = CreateFileW(path, GENERIC_WRITE, FILE_SHARE_READ, nullptr, how, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (f == INVALID_HANDLE_VALUE) return false;
    DWORD w = 0;
    const bool ok = WriteFile(f, g_text, (DWORD)n, &w, nullptr) && w == n;
    CloseHandle(f);
    return ok;
}
static void WriteAll(const Span& c) {
    size_t at = Add(g_text, sizeof g_text, 0,
        "# EVERY VEHICLE YOUR GAME HAS RIGHT NOW. This file is only for looking up names: the mod writes it again by itself.\r\n"
        "# Copy the lines you want into whitelist.txt.\r\n");
    Put(g_all, Lines(c, at), CREATE_ALWAYS);
}
// "block at first.txt": ids the installer left, one a line, when this mod took over from No Dirt Bikes
static void ReadFirst() {
    g_blocks = 0;
    HANDLE f = CreateFileW(g_first, GENERIC_READ, FILE_SHARE_READ, nullptr, OPEN_EXISTING, 0, nullptr);
    if (f == INVALID_HANDLE_VALUE) return;
    char t[1024]; DWORD n = 0;
    if (!ReadFile(f, t, sizeof t, &n, nullptr)) n = 0;
    CloseHandle(f);
    for (DWORD i = 0, from = 0; i <= n; i++)
        if (i == n || (unsigned char)t[i] <= 32) { if (i > from && g_blocks < 32) g_block[g_blocks++] = Hash(t + from, i - from); from = i + 1; }
}
static bool WriteFirst(const Span& c) {                   // never over a list that is there
    ReadFirst();
    size_t at = Add(g_text, sizeof g_text, 0,
        "# VEHICLE WHITELIST for Dirt Town\r\n"
        "# Only the vehicles on this list can be spawned in a game you host.\r\n"
        "#\r\n"
        "# TO BLOCK A VEHICLE: put a # in front of its line, then save.\r\n"
        "# TO ALLOW IT AGAIN: take that # away, then save.\r\n"
        "#\r\n"
        "# It counts a second or two after you save, even while you are hosting.\r\n"
        "# A vehicle that is not in here at all is blocked too. If you add a vehicle mod later,\r\n"
        "# copy its line from \"all vehicles.txt\" into this file.\r\n");
    const size_t n = Lines(c, at);
    g_blocks = 0;
    return Put(g_list, n, CREATE_NEW);
}
// one line of the list: the name in front of the '#', the game's id or the name in the shop
static void Allow(const char* t, size_t n, int& unknown) {
    for (size_t i = 0; i < n; i++) if (t[i] == '#') { n = i; break; }
    while (n && (unsigned char)*t <= 32) { t++; n--; }
    while (n && (unsigned char)t[n - 1] <= 32) n--;
    if (!n) return;
    const uint64_t h = Hash(t, n);
    bool hit = false;
    for (uint32_t i = 0; i < g_n; i++) if (g_v[i].id == h || g_v[i].name == h) { g_v[i].allowed = true; hit = true; }
    if (hit) return;
    if (++unknown > 10) return;
    char s[64];
    AddCut(s, sizeof s, 0, t, n, 60);
    ml->Log(kMod, "whitelist.txt: \"%s\" is no vehicle this game has right now (a typing mistake, or its mod is off)", s);
}
static bool ReadList() {
    HANDLE f = CreateFileW(g_list, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, nullptr, OPEN_EXISTING, 0, nullptr);
    if (f == INVALID_HANDLE_VALUE) return false;
    DWORD n = 0;
    const bool ok = ReadFile(f, g_text, (DWORD)sizeof g_text - 1, &n, nullptr) != 0;
    CloseHandle(f);
    if (!ok) return false;
    const unsigned char* b = (const unsigned char*)g_text;
    if (n >= 2 && b[0] == 0xFF && b[1] == 0xFE) {         // saved as "Unicode" by an editor: ids are plain letters
        DWORD k = 0;
        for (DWORD i = 2; i + 1 < n; i += 2) g_text[k++] = b[i + 1] ? '?' : g_text[i];
        n = k;
    } else if (n >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { g_text[0] = g_text[1] = g_text[2] = ' '; }
    for (uint32_t i = 0; i < g_n; i++) g_v[i].allowed = false;
    int unknown = 0;
    for (DWORD i = 0, from = 0; i <= n; i++)
        if (i == n || g_text[i] == '\n' || g_text[i] == '\r') { Allow(g_text + from, i - from, unknown); from = i + 1; }
    int yes = 0;
    for (uint32_t i = 0; i < g_n; i++) yes += g_v[i].allowed;
    ml->Log(kMod, "whitelist read: %d of %d vehicles can be spawned", yes, (int)g_n);
    g_ready = true;
    return true;
}

// The Blocked Attempts Log mod, when it is installed: it writes down who tried what.
static void Keep(const char* who, const char* what) {
    typedef void (*KeepFn)(const char*, const char*);
    const HMODULE m = GetModuleHandleW(L"blocked_attempts_log.dll");
    const KeepFn f = m ? (KeepFn)(void*)GetProcAddress(m, "PG_Keep") : nullptr;
    if (f) f(who, what);
}

// ---- the host's note. The loader shows one for 2.5 s, so it is handed in again until its time is up.
static char g_note[96];
static ULONGLONG g_until, g_next, g_look;
static uint64_t g_seen, g_stamp;

static void Look() {                                      // once a second: other vehicles, or a list that was saved?
    if (Guest()) { g_seen = 0; return; }                  // a guest's game holds the host's vehicles, not ours
    Span c = {};
    ((CatalogFn)((uintptr_t)ml->game + kCatalog))(&c);
    if (!c.p || !c.n || c.n > 4096) return;
    const uint64_t seen = Hash((const char*)c.p, (size_t)c.n * sizeof(Row)) | 1;
    const bool other = seen != g_seen;
    if (other) { g_seen = seen; Take(c); WriteAll(c); }
    WIN32_FILE_ATTRIBUTE_DATA a = {};
    if (!GetFileAttributesExW(g_list, GetFileExInfoStandard, &a)) {
        CreateDirectoryW(g_dir, nullptr);
        if (other) WriteAll(c);
        if (!WriteFirst(c)) { if (other) ml->Log(kMod, "the whitelist could not be made: nothing is blocked"); g_ready = false; return; }
        ml->Log(kMod, "made a new whitelist with every vehicle in it: mods\\whitelist\\whitelist.txt");
        if (!GetFileAttributesExW(g_list, GetFileExInfoStandard, &a)) return;
    }
    const uint64_t stamp = (((uint64_t)a.ftLastWriteTime.dwHighDateTime << 32) | a.ftLastWriteTime.dwLowDateTime) ^ ((uint64_t)a.nFileSizeLow << 40);
    if (!other && stamp == g_stamp) return;
    if (ReadList()) g_stamp = stamp;                      // an editor still has it: again in a second
    else g_stamp = 0;
}
static void Keys() {
    if (ml->KeyPressed(kMod, "switch key") && !Guest()) {
        const bool on = !On("whitelist on");
        ml->SetSetting(kMod, "whitelist on", on ? "true" : "false");
        ml->Toast(on ? "Whitelist on" : "Whitelist off: everything can be spawned");
    }
    if (ml->KeyPressed(kMod, "reload key") && !Guest()) { g_seen = g_stamp = 0; g_look = 0; Look(); ml->Toast("Vehicle list read again"); }
}
static void Tick(uintptr_t) {
    Keys();
    const ULONGLONG now = GetTickCount64();
    if (now >= g_look) { g_look = now + 1000; Look(); }
    if (!g_until) return;
    if (now >= g_until) { g_until = 0; return; }
    if (now >= g_next) { ml->Toast(g_note); g_next = now + 1000; }
}

// ---- the site's roster, the list behind the game's own "... joined" note: { data, count } of { player, name }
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

// the vehicle when it is refused for this player, else null
static const Vehicle* Refused(int player, const Text* row) {
    if (!g_ready) return nullptr;
    const Vehicle* v = Find(row);
    if (!v || v->allowed || !On("whitelist on")) return nullptr;
    int me = 0;
    if (ml->Session(&me) && me != 0) return nullptr;
    if (player == me && On("host can spawn anything")) return nullptr;
    return v;
}
// every delivery beside a player, a guest's request included: the one that decides
static const char* Order(uintptr_t site, int player, const Text* row) {
    const Vehicle* v = Refused(player, row);
    if (!v) return g_order(site, player, row);
    int me = 0;
    ml->Session(&me);
    if (player != me) {
        char who[41];
        NameOf(site, player, who, sizeof who);
        ml->Log(kMod, "%s (player %d) tried to spawn [%s]: refused", who, player, v->show);
        Keep(who, v->show);
        if (On("tell the host")) {
            Add(g_note, sizeof g_note, Add(g_note, sizeof g_note, Add(g_note, sizeof g_note, 0, who), " tried to spawn: "), v->show);
            ml->Toast(g_note);
            const ULONGLONG now = GetTickCount64();
            g_next = now + 1000;
            g_until = now + 4000;                         // the last one stays its 2.5 s: about 6 s in all
        }
    }
    return kWhy;
}
// the host's own order, and what the host's menu shows
static const char* Beside(uintptr_t site, int player, const Text* row) { return Refused(player, row) ? kWhy : g_beside(site, player, row); }
static const char* Menu(uintptr_t site, int player, const Text* row) { return Refused(player, row) ? kWhy : g_menu(site, player, row); }

// mods\<this mod>\x.dll -> mods\whitelist\...
static bool Paths(HINSTANCE h) {
    wchar_t p[MAX_PATH];
    DWORD n = GetModuleFileNameW(h, p, MAX_PATH);
    if (!n || n >= MAX_PATH) return false;
    for (int up = 0; up < 2; up++) { while (n && p[n - 1] != L'\\' && p[n - 1] != L'/') n--; if (!n) return false; p[--n] = 0; }
    lstrcpyW(g_dir, p); lstrcatW(g_dir, L"\\whitelist");
    lstrcpyW(g_list, g_dir); lstrcatW(g_list, L"\\whitelist.txt");
    lstrcpyW(g_all, g_dir); lstrcatW(g_all, L"\\all vehicles.txt");
    lstrcpyW(g_first, g_dir); lstrcatW(g_first, L"\\block at first.txt");
    return true;
}
BOOL WINAPI DllMain(HINSTANCE h, DWORD why, LPVOID) {
    if (why != DLL_PROCESS_ATTACH) return TRUE;
    DisableThreadLibraryCalls(h);
    if (!(ml = MLBind())) return TRUE;
    if (ml->version < 5 || !ml->game_id || strcmp(ml->game_id, kBuild)) { ml->Log(kMod, "OFF: made for game build %s only", kBuild); return TRUE; }
    if (!Paths(h) || memcmp((const char*)ml->game + kCatalog, kCatalogIs, sizeof kCatalogIs)) { ml->Log(kMod, "OFF: the vehicle catalog is not where it should be"); return TRUE; }
    if (!ml->Subscribe(kMod, ML_TICK, (void*)&Tick)) { ml->Log(kMod, "OFF: the loader has no tick for this game"); return TRUE; }
    const int a = ml->HookCall(kMod, 0x10BAEEE, kCheck, (void*)&Order, (void**)&g_order);
    const int b = ml->HookCall(kMod, 0xD52D3F, kCheck, (void*)&Beside, (void**)&g_beside);
    const int c = ml->HookCall(kMod, 0xD52C08, kCheck, (void*)&Menu, (void**)&g_menu);
    ml->Log(kMod, a ? "ON: only vehicles on the whitelist can be spawned while you host (menu %s)" : "OFF: the order check could not be hooked%s",
            a ? (b && c ? "too" : "not marked") : "");
    return TRUE;
}
