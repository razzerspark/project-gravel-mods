// Blocked Attempts Log: keeps who tried to spawn what, for the No Dirt Bikes and Vehicle Whitelist mods. By razzerspark.
// The log is mods\whitelist\blocked attempts log.txt, a line a try, the parts set apart by tabs.
#include "modloader.h"
#include <string.h>

static const char kMod[] = "blocked_attempts_log";
static const MLApi* ml;
static wchar_t g_dir[MAX_PATH + 40], g_log[MAX_PATH + 60], g_logOld[MAX_PATH + 60];

static size_t Add(char* out, size_t n, size_t at, const char* t) { while (*t && at + 1 < n) out[at++] = *t++; out[at] = 0; return at; }
static size_t AddCut(char* out, size_t n, size_t at, const char* t, size_t len, size_t most) {   // at most `most` bytes, whole letters only
    if (len > most) { len = most; while (len && ((unsigned char)t[len] & 0xC0) == 0x80) len--; }
    for (size_t i = 0; i < len && at + 1 < n; i++) out[at++] = (unsigned char)t[i] < 32 ? ' ' : t[i];
    out[at] = 0;
    return at;
}
static size_t Two(char* out, size_t n, size_t at, unsigned v) { const char t[3] = { (char)('0' + v / 10 % 10), (char)('0' + v % 10), 0 }; return Add(out, n, at, t); }
static void Write(const char* who, const char* what) {
    WIN32_FILE_ATTRIBUTE_DATA a = {};
    const bool there = GetFileAttributesExW(g_log, GetFileExInfoStandard, &a);
    const bool full = there && (a.nFileSizeHigh || a.nFileSizeLow > 2u * 1024 * 1024);
    if (full) MoveFileExW(g_log, g_logOld, MOVEFILE_REPLACE_EXISTING);
    CreateDirectoryW(g_dir, nullptr);
    HANDLE f = CreateFileW(g_log, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, nullptr, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (f == INVALID_HANDLE_VALUE) return;
    char t[512]; size_t at = 0; const size_t n = sizeof t;
    t[0] = 0;
    if (!there || full) at = Add(t, n, at, "\xEF\xBB\xBF" "BLOCKED ATTEMPTS: who tried to spawn a blocked vehicle\r\n\r\n");
    SYSTEMTIME d; GetLocalTime(&d);
    at = Two(t, n, at, d.wYear / 100); at = Two(t, n, at, d.wYear % 100); at = Add(t, n, at, "-"); at = Two(t, n, at, d.wMonth); at = Add(t, n, at, "-"); at = Two(t, n, at, d.wDay);
    at = Add(t, n, at, " "); at = Two(t, n, at, d.wHour); at = Add(t, n, at, ":"); at = Two(t, n, at, d.wMinute); at = Add(t, n, at, ":"); at = Two(t, n, at, d.wSecond);
    at = Add(t, n, at, "\t"); at = Add(t, n, at, who); at = Add(t, n, at, "\ttried to spawn\t"); at = Add(t, n, at, what); at = Add(t, n, at, "\r\n");
    DWORD w = 0;
    WriteFile(f, t, (DWORD)at, &w, nullptr);
    CloseHandle(f);
}

// ---- the last few, for the card on the screen
struct Try { char who[36], what[44]; };
static Try g_last[4];
static int g_count;                                       // since the game started
static ULONGLONG g_until;

// the other mods call this for each refused order
extern "C" __declspec(dllexport) void PG_Keep(const char* who, const char* what) {
    if (!ml || !who || !what) return;
    char on[8] = "";
    ml->Setting(kMod, "log on", on, sizeof on);
    if (on[0] == 'f' || on[0] == 'F' || on[0] == '0') return;
    for (int i = 3; i > 0; i--) g_last[i] = g_last[i - 1];
    AddCut(g_last[0].who, sizeof g_last[0].who, 0, who, strlen(who), 32);
    AddCut(g_last[0].what, sizeof g_last[0].what, 0, what, strlen(what), 40);
    g_count++;
    Write(g_last[0].who, g_last[0].what);                 // these are cleaned: a tab in a name cannot fake a column
}
static void Tick(uintptr_t) {
    const ULONGLONG now = GetTickCount64();
    if (ml->KeyPressed(kMod, "show key")) {
        if (!g_count) ml->Toast("Nobody has been blocked in this game");
        else g_until = now < g_until ? 0 : now + 8000;    // a second press puts it away
    }
    if (now >= g_until) return;
    char state[48], hint[400];
    size_t at = 0;
    state[0] = hint[0] = 0;
    char no[12]; int k = 11, n = g_count; no[k] = 0;
    do { no[--k] = (char)('0' + n % 10); n /= 10; } while (n && k);
    Add(state, sizeof state, Add(state, sizeof state, 0, no + k), g_count == 1 ? " try" : " tries");
    for (int i = 0; i < 4 && g_last[i].who[0]; i++) {
        if (i) at = Add(hint, sizeof hint, at, "\n");
        at = Add(hint, sizeof hint, at, g_last[i].who); at = Add(hint, sizeof hint, at, ": "); at = Add(hint, sizeof hint, at, g_last[i].what);
    }
    MLCard c = {};
    c.title = "Blocked attempts"; c.state = state; c.hint = hint;
    ml->Card(&c);
}
BOOL WINAPI DllMain(HINSTANCE h, DWORD why, LPVOID) {
    if (why != DLL_PROCESS_ATTACH) return TRUE;
    DisableThreadLibraryCalls(h);
    const MLApi* m = MLBind();
    if (!m) return TRUE;
    wchar_t p[MAX_PATH];
    DWORD n = GetModuleFileNameW(h, p, MAX_PATH);
    if (!n || n >= MAX_PATH) return TRUE;
    for (int up = 0; up < 2; up++) { while (n && p[n - 1] != L'\\' && p[n - 1] != L'/') n--; if (!n) return TRUE; p[--n] = 0; }
    lstrcpyW(g_dir, p); lstrcatW(g_dir, L"\\whitelist");
    lstrcpyW(g_log, g_dir); lstrcatW(g_log, L"\\blocked attempts log.txt");
    lstrcpyW(g_logOld, g_dir); lstrcatW(g_logOld, L"\\blocked attempts log (older).txt");
    ml = m;
    ml->Subscribe(kMod, ML_TICK, (void*)&Tick);
    ml->Log(kMod, "ON: blocked attempts are written down");
    return TRUE;
}
