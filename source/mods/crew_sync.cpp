// Crew Sync: the host's zones, rules and map on the screens of the guests who asked for them, when the host allows it. By razzerspark.
// This file is the way to Steam and to the game; what is said, and to whom, is in crew_line.h. The mod manager decides what is shared.
//
// The game's own traffic is not touched. The mod opens a line of its own inside Steam, and only over Steam's relays: no player is shown
// the internet address of another. That is asked for when the line is made and looked up again when it stands; if either is not so, it is closed.
// How a guest's PC knows the host: the one call with which the game itself connects to the host (kDial). It is passed on unchanged.
// Works for whoever has it, host or guest. Whoever has not notices nothing.
// Pay (3.7): every player's money lies in their own game, so the host's PC takes it out here and the guest's PC puts it in there. Where it lies is
// looked up in the game itself, by the line that it logs when something is sold. That way of finding it is from the Dirt Town Mod Loader
// (veilednet and others, MIT licence, see licenses). If it is not found, or does not look like money, nothing is ever touched.
#include "game.h"
#include "modloader.h"
#include "crew_line.h"
#include "money_place.h"
#include <initializer_list>
#include <string>
using std::string;

static const char kMod[] = "crew_sync";
static const MLApi* ml;
static HMODULE self;
static CRITICAL_SECTION lock;                             // over all that the game's threads and ours share: "seen", "came"
static crew::World seen; static ULONGLONG seenAt;
static uint64_t dialled; static bool wasGuest;
static std::wstring dir;
static volatile LONG moneyAt;                             // where the money lies on a site, 0: not found
struct Order { uint64_t no; int64_t much; uintptr_t site; int role; int done; };
static std::deque<Order> orders; static uintptr_t siteNow; static int roleNow;      // under the lock too

// ---- Steam, as its own open headers write it down (checked against them in source/tests/crew)
#pragma pack(push, 1)
struct Identity { int type; int size; union { uint64_t steam; uint32_t room[32]; }; };
#pragma pack(pop)
#pragma pack(push, 8)
struct Option { int what; int kind; union { int32_t number; void* pointer; int64_t room; }; };
struct Info { Identity who; int64_t user; uint32_t ear; uint8_t address[18]; uint16_t pad; uint32_t pop, relay; int state; int reason; char debug[128]; char text[128]; int flags; uint32_t room[63]; };
struct Changed { uint32_t line; Info info; int before; };
struct Message { void* data; int size; uint32_t line; Identity who; int64_t user, at, number; void (*freeData)(Message*); void (*release)(Message*); };
#pragma pack(pop)
static const int kPort = 7391;                            // a name inside Steam, no port of this PC
static void* sockets; static void* utils;
static uint32_t (*pListen)(void*, int, int, const Option*); static bool (*pDeaf)(void*, uint32_t);
static uint32_t (*pDial)(void*, const Identity&, int, int, const Option*); static int (*pAccept)(void*, uint32_t); static bool (*pClose)(void*, uint32_t, int, const char*, bool);
static int (*pSend)(void*, uint32_t, const void*, uint32_t, int, int64_t*); static int (*pTake)(void*, uint32_t, Message**, int); static bool (*pInfo)(void*, uint32_t, Info*);
static int (*pValue)(void*, int, int, intptr_t, int*, void*, size_t*);
struct Came { uint32_t line, ear; uint64_t who; int state, reason, flags; bool address; };
static std::deque<Came> came;

static Came Look(uint32_t line, const Info& i) {
    Came c = { line, i.ear, i.who.type == 16 && i.who.size == 8 ? i.who.steam : 0, i.state, i.reason, i.flags, false };
    for (uint8_t b : i.address) if (b) c.address = true;  // not kept, not shown, not written down anywhere
    return c;
}
static void OnChange(Changed* c) { EnterCriticalSection(&lock); if (came.size() < 200) came.push_back(Look(c->line, c->info)); LeaveCriticalSection(&lock); }      // on any thread: only noted here
template <class F> static bool Find(HMODULE steam, F& f, const char* name) { f = (F)(void*)GetProcAddress(steam, name); return f; }
static bool FindSteam() {
    if (sockets && utils) return true;
    HMODULE s = GetModuleHandleW(L"steam_api64.dll"); void* (*a)(); void* (*b)(); if (!s) return false;
    #define PART(f, name) Find(s, f, "SteamAPI_ISteamNetworkingSockets_" name)
    if (!Find(s, a, "SteamAPI_SteamNetworkingSockets_SteamAPI_v012") || !Find(s, b, "SteamAPI_SteamNetworkingUtils_SteamAPI_v004") || !Find(s, pValue, "SteamAPI_ISteamNetworkingUtils_GetConfigValue") || !PART(pListen, "CreateListenSocketP2P")
        || !PART(pDeaf, "CloseListenSocket") || !PART(pDial, "ConnectP2P") || !PART(pAccept, "AcceptConnection") || !PART(pClose, "CloseConnection") || !PART(pSend, "SendMessageToConnection") || !PART(pTake, "ReceiveMessagesOnConnection") || !PART(pInfo, "GetConnectionInfo")) return false;
    sockets = a(); utils = b(); return sockets && utils;
}
struct Steam_ : crew::Net {
    uint32_t ear = 0; std::deque<Event> kept; std::map<uint32_t, int> stood; ULONGLONG said = 0;
    static void Options(Option* o) { memset(o, 0, 2 * sizeof *o); o[0].what = 104; o[0].kind = 1; o[0].number = 0; o[1].what = 201; o[1].kind = 5; o[1].pointer = (void*)&OnChange; }      // no direct way, only relays; and tell us, not the game
    static bool NoAddress(int scope, uint32_t of) { int kind = 0, v = -1; size_t n = sizeof v; return pValue(utils, 104, scope, (intptr_t)of, &kind, &v, &n) > 0 && kind == 1 && v == 0; }
    void Say(const char* what, int n) { const ULONGLONG t = GetTickCount64(); if (t - said > 5000) { said = t; ml->Log(kMod, "%s (%d)", what, n); } }
    bool Listen() override {
        if (!FindSteam()) { Say("Steam is not as expected", 0); return false; } Option o[2]; Options(o); ear = pListen(sockets, kPort, 2, o);
        if (ear && !NoAddress(3, ear)) { Say("Steam would not promise to keep addresses hidden, so nothing is shared", 3); pDeaf(sockets, ear); ear = 0; }
        return ear != 0;
    }
    void Deaf() override { if (ear) pDeaf(sockets, ear); ear = 0; }
    int Dial(crew::Steam host) override {
        if (!FindSteam()) { Say("Steam is not as expected", 0); return 0; } Option o[2]; Options(o); Identity i; memset(&i, 0, sizeof i); i.type = 16; i.size = 8; i.steam = host;
        const uint32_t line = pDial(sockets, i, kPort, 2, o); if (line && !NoAddress(4, line)) { Say("Steam would not promise to keep addresses hidden, so the line stays closed", 4); pClose(sockets, line, crew::kWhyOpen, 0, false); return 0; }
        return (int)line;
    }
    bool Accept(int line) override { return NoAddress(4, (uint32_t)line) && pAccept(sockets, (uint32_t)line) == 1; }
    void Close(int line, int why) override { stood.erase((uint32_t)line); pClose(sockets, (uint32_t)line, why, 0, false); }
    bool Send(int line, const void* d, uint32_t n) override { return pSend(sockets, (uint32_t)line, d, n, 8, 0) == 1; }      // 8: whole, and in order
    bool Take(int line, string& one) override {
        Message* m = 0; if (pTake(sockets, (uint32_t)line, &m, 1) != 1 || !m) return false;
        if (m->size > 0 && m->size <= 64 * 1024 && m->data) one.assign((const char*)m->data, (size_t)m->size); else one.clear();
        m->release(m); return true;
    }
    bool Next(Event& e) override {
        for (;;) {
            if (!kept.empty()) { e = kept.front(); kept.pop_front(); return true; }
            Came c; EnterCriticalSection(&lock); const bool any = !came.empty(); if (any) { c = came.front(); came.pop_front(); } LeaveCriticalSection(&lock); if (!any) return false;
            if (c.state == 1 && c.ear) { if (c.ear != ear || !c.who || (c.flags & 1)) pClose(sockets, c.line, crew::kWhyOff, 0, false); else kept.push_back({ (int)c.line, c.who, 1, false }); }      // 1: Steam does not vouch for who that is
            else if (c.state == 3) { const bool safe = (c.flags & 16) && !c.address && NoAddress(4, c.line); if (!safe) Say("The line does not run over Steam's relay, so it was closed", c.flags); kept.push_back({ (int)c.line, c.who, 3, safe }); }
            else if (c.state == 4 || c.state == 5) kept.push_back({ (int)c.line, (crew::Steam)(unsigned)c.reason, 4, false });
        }
    }
};
struct Purse : crew::Till {
    void Move(uint64_t no, int64_t much) override { EnterCriticalSection(&lock); orders.push_back({ no, much, siteNow, roleNow, siteNow && moneyAt ? 0 : 3 }); while (orders.size() > 500 && orders.front().done) orders.pop_front(); LeaveCriticalSection(&lock); }
    int Moved(uint64_t no) override { int r = 3; EnterCriticalSection(&lock); for (auto& o : orders) if (o.no == no) r = o.done; LeaveCriticalSection(&lock); return r; }
};
static uint32_t FindMoney(const uint8_t* g) {
    const IMAGE_NT_HEADERS64* h = (const IMAGE_NT_HEADERS64*)(g + ((const IMAGE_DOS_HEADER*)g)->e_lfanew); const IMAGE_SECTION_HEADER* c = IMAGE_FIRST_SECTION(h); const uint32_t whole = h->OptionalHeader.SizeOfImage; Stretch l[32]; int n = 0;
    for (int i = 0; i < h->FileHeader.NumberOfSections && n < 32; i++) {
        const uint32_t at = c[i].VirtualAddress, size = c[i].Misc.VirtualSize, how = c[i].Characteristics;
        if ((how & IMAGE_SCN_MEM_READ) && !(how & IMAGE_SCN_MEM_WRITE) && size <= whole && at <= whole - size) l[n++] = { at, size, (how & IMAGE_SCN_MEM_EXECUTE) != 0 };
    }
    return MoneyPlace(g, l, n);
}
static bool Money(uintptr_t site, double& v) {            // on the game's thread only
    const LONG at = moneyAt; if (!site || !at) return false; const double* p = (const double*)(site + (uintptr_t)at);
    static uintptr_t fine; if (fine != (uintptr_t)p) { MEMORY_BASIC_INFORMATION m; if (!VirtualQuery(p, &m, sizeof m) || m.State != MEM_COMMIT || !(m.Protect & (PAGE_READWRITE | PAGE_EXECUTE_READWRITE)) || (m.Protect & PAGE_GUARD)) return false; fine = (uintptr_t)p; }
    v = *p; return v == v && v > -1e12 && v < 1e12;
}
static void Pay(uintptr_t site, int role) {               // what was ordered, done on the game's thread, where the game itself changes it
    for (auto& o : orders) {
        double v; if (o.done) continue;
        if (o.site != site || o.role != role || !Money(site, v)) { o.done = 3; continue; }      // meant for another world
        if (o.much < 0 && v < (double)-o.much) { o.done = 2; continue; }
        *(volatile double*)(site + (uintptr_t)moneyAt) = v + (double)o.much; o.done = 1; ml->Log(kMod, "pay: %s%lld", o.much > 0 ? "+" : "", (long long)o.much);
    }
}
struct Folder : crew::Shelf {
    static uint64_t Stamp(const WIN32_FILE_ATTRIBUTE_DATA& a) { return ((uint64_t)a.ftLastWriteTime.dwHighDateTime << 32 | a.ftLastWriteTime.dwLowDateTime) ^ ((uint64_t)a.nFileSizeLow << 44); }
    static std::wstring Path(const char* n) { std::wstring p = dir; while (*n) p += (wchar_t)*n++; return p; }
    bool Read(const char* name, string& all, uint64_t& stamp, size_t most) override {
        const std::wstring p = Path(name); WIN32_FILE_ATTRIBUTE_DATA a; if (!GetFileAttributesExW(p.c_str(), GetFileExInfoStandard, &a) || Stamp(a) == stamp || a.nFileSizeHigh || a.nFileSizeLow > most) return false;
        HANDLE f = CreateFileW(p.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, 0, OPEN_EXISTING, 0, 0); if (f == INVALID_HANDLE_VALUE) return false;
        all.assign(a.nFileSizeLow, '\0'); DWORD n = 0; const bool ok = !a.nFileSizeLow || (ReadFile(f, &all[0], a.nFileSizeLow, &n, 0) && n == a.nFileSizeLow); CloseHandle(f); if (ok) stamp = Stamp(a); return ok;
    }
    bool Write(const char* name, const string& all) override {
        const std::wstring p = Path(name), q = p + L".new"; HANDLE f = CreateFileW(q.c_str(), GENERIC_WRITE, 0, 0, CREATE_ALWAYS, 0, 0); if (f == INVALID_HANDLE_VALUE) return false;
        DWORD n = 0; const bool ok = WriteFile(f, all.data(), (DWORD)all.size(), &n, 0) && n == all.size(); CloseHandle(f); return ok && MoveFileExW(q.c_str(), p.c_str(), MOVEFILE_REPLACE_EXISTING);
    }
    void Drop(const char* name) override { DeleteFileW(Path(name).c_str()); }
};
// what the player's friends see on Steam as well. Nothing is asked of the internet for it
static string SteamName() {
    HMODULE s = GetModuleHandleW(L"steam_api64.dll"); void* (*friends)() = 0; const char* (*name)(void*) = 0; if (!s || !Find(s, name, "SteamAPI_ISteamFriends_GetPersonaName")) return "";
    for (const char* v : { "SteamAPI_SteamFriends_v018", "SteamAPI_SteamFriends_v017" }) if (Find(s, friends, v)) { void* f = friends(); const char* n = f ? name(f) : 0; return n && strlen(n) <= 80 ? n : ""; }
    return "";
}
static DWORD WINAPI Work(void*) {                         // files and Steam on a thread of our own: the game never waits for them
    const LONG at = (LONG)FindMoney(ml->game); InterlockedExchange(&moneyAt, at); if (at) ml->Log(kMod, "money: found at +0x%lX", at); else ml->Log(kMod, "money: not found, so nobody can be paid. All else works");
    Folder shelf; Steam_ net; Purse till; crew::Crew c(net, shelf, till); int wrong = 0; string name; ULONGLONG asked = 0;
    for (;;) {
        Sleep(100); EnterCriticalSection(&lock); crew::World w = seen; const ULONGLONG at = seenAt; LeaveCriticalSection(&lock);
        const ULONGLONG now = GetTickCount64(); if (now - at > 20000) w = crew::World(); else if (w.role == 1 && (!asked || now - asked > 60000)) { asked = now; name = SteamName(); }
        w.name = name;      // the game stands still or is on its way out: nobody is told anything
        try { c.Step(w, now); wrong = 0; } catch (...) { if (++wrong > 20) { ml->Log(kMod, "OFF: too many mistakes in a row"); return 0; } }
    }
}

// ---- the game
typedef bool (*DialFn)(void* link, uint64_t steam);
static DialFn g_dial;
static bool OnDial(void* link, uint64_t steam) { const bool ok = g_dial(link, steam); EnterCriticalSection(&lock); dialled = ok && steam >> 32 == 0x01100001 ? steam : 0; LeaveCriticalSection(&lock); return ok; }
static void Tick(uintptr_t site) {
    static ULONGLONG last; const ULONGLONG now = GetTickCount64(); if (now - last < 250) return; last = now;
    int me = -1; const bool in = site && ml->Session(&me); const int role = !in ? 0 : me == 0 ? 1 : 2;
    EnterCriticalSection(&lock); siteNow = site; roleNow = role; Pay(site, role); LeaveCriticalSection(&lock); double p[3] = {};
    crew::World w; w.role = role; w.rich = Money(site, w.money); w.placed = site && ml->PlayerPos(site, p) && p[0] > -1e7 && p[0] < 1e7 && p[2] > -1e7 && p[2] < 1e7; w.x = p[0]; w.z = p[2]; w.me = in ? me : 0;
    if (w.role == 1) for (int i = 1; i < 8; i++) { const uint64_t s = *(const uint64_t*)(site + kSteamIds + 8 * (uintptr_t)i); if (s >> 32 == 0x01100001) w.guests.push_back(s); }
    EnterCriticalSection(&lock);
    if (w.role == 2) { wasGuest = true; w.host = dialled; } else if (wasGuest) { wasGuest = false; dialled = 0; }
    seen = w; seenAt = now; LeaveCriticalSection(&lock);
}
BOOL WINAPI DllMain(HINSTANCE h, DWORD why, LPVOID) {
    if (why != DLL_PROCESS_ATTACH) return TRUE;
    self = h; DisableThreadLibraryCalls(h); ml = MLBind(); if (!ml) return TRUE;
    const uint8_t* g = ml->game; const bool ok = ml->version >= 5 && ml->game_id && !strcmp(ml->game_id, kGameBuild) && !memcmp(g + kDial, "\x41\x56\x57\x56\x53\x48\x81\xEC\x08\x01\x00\x00\x48\x89\xCF\x48\x89\xD6\xE8\x69", 20);
    if (!ok) { ml->Log(kMod, "OFF: this game is not as expected"); return TRUE; }
    wchar_t path[1024]; const DWORD n = GetModuleFileNameW(h, path, 1024); if (!n || n >= 1024) { ml->Log(kMod, "OFF: no folder"); return TRUE; }
    dir = path; dir.resize(dir.find_last_of(L'\\') + 1); InitializeCriticalSection(&lock);
    if (!ml->HookCall(kMod, (uint32_t)kAtDialHost, (uint32_t)kDial, (void*)&OnDial, (void**)&g_dial)) { ml->Log(kMod, "OFF: the way to the host was not found"); return TRUE; }
    if (!ml->Subscribe(kMod, ML_TICK, (void*)&Tick)) { ml->Log(kMod, "OFF: the loader did not let it in"); return TRUE; }
    HANDLE t = CreateThread(0, 0, &Work, 0, 0, 0); if (t) CloseHandle(t); ml->Log(kMod, t ? "ON: waits for the mod manager" : "OFF: no thread"); return TRUE;
}
