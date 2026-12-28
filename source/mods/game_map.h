// The site map on the host's own screen: the picture, zones and drawings that the mod manager drew into map.bin, with everybody on it.
// Painted as a fine net of coloured points with the game's own Dear ImGui, so nothing is given to the graphics card but colours.
// Like the card it only paints: no window, no mouse, no keys. Read() and Look() run in the tick, Frame() in the frame.
//   map.bin: "PGMAP01\n", start of the game (8 bytes), width, height (4 each), x and z of the first point, metres from one to the next
//   (8 each), then width * height colours of 2 bytes (5 red, 6 green, 5 blue) and "PGEND\n\n\n"
#pragma once

namespace gamemap {
static const int kMost = 1024, kNet = 128;
#pragma pack(push, 1)
struct Head { char sign[8]; uint64_t run; int32_t w, h; double x, z, step; };
#pragma pack(pop)
struct Dot { float x, z; bool man; };
static SRWLOCK g_lock = SRWLOCK_INIT;
static uint16_t g_px[kMost * kMost];
static Head g_head;                                       // w = 0: no map
static Dot g_dot[160];
static int g_dots;
static struct { bool on; float x, y, size, clear, metres; ULONGLONG at; } g_how;

// 1: read, 0: it is gone or belongs to another start of the game, -1: only half of it is there, so look again
static int Read(const wchar_t* path, uint64_t run) {
    HANDLE f = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, nullptr, OPEN_EXISTING, 0, nullptr);
    if (f == INVALID_HANDLE_VALUE) { AcquireSRWLockExclusive(&g_lock); g_head.w = 0; ReleaseSRWLockExclusive(&g_lock); return 0; }
    Head n = {};
    DWORD got = 0;
    int out = -1;
    if (ReadFile(f, &n, sizeof n, &got, nullptr) && got == sizeof n && !memcmp(n.sign, "PGMAP01\n", 8) && n.w > 1 && n.h > 1 && n.w <= kMost && n.h <= kMost && n.step > 0.01 && n.step < 1000) {
        const DWORD bytes = (DWORD)n.w * (DWORD)n.h * 2;
        char end[8] = {};
        AcquireSRWLockExclusive(&g_lock);
        g_head.w = 0;
        if (n.run != run) out = 0;
        else if (ReadFile(f, g_px, bytes, &got, nullptr) && got == bytes && ReadFile(f, end, 8, &got, nullptr) && got == 8 && !memcmp(end, "PGEND\n\n\n", 8)) { g_head = n; out = 1; }
        ReleaseSRWLockExclusive(&g_lock);
    }
    CloseHandle(f);
    return out;
}
static void Hide() { if (!g_how.on) return; AcquireSRWLockExclusive(&g_lock); g_how.on = false; ReleaseSRWLockExclusive(&g_lock); }

// the colour between four points of the map, as ImGui wants it
static ImU32 Colour(double u, double v, float dim, int alpha) {
    if (!(u >= 0 && v >= 0 && u < g_head.w - 1 && v < g_head.h - 1)) return IM_COL32(16, 17, 20, alpha);
    const int x = (int)u, y = (int)v, fx = (int)((u - x) * 256), fy = (int)((v - y) * 256);
    const uint16_t* p = g_px + (size_t)y * (size_t)g_head.w + x;
    const int a = p[0], b = p[1], c = p[g_head.w], d = p[g_head.w + 1];
    const auto mix = [&](int shift, int mask, int full) {
        const int top = (a >> shift & mask) * (256 - fx) + (b >> shift & mask) * fx, low = (c >> shift & mask) * (256 - fx) + (d >> shift & mask) * fx;
        return (int)((float)(top * (256 - fy) + low * fy) / (65536.0f * (float)full) * 255.0f * dim);
    };
    return IM_COL32(mix(11, 31, 31), mix(5, 63, 63), mix(0, 31, 31), alpha);
}
static void Paint(const MLImGui& g, const double* me) {
    const ImVec2 screen = ImGui::GetIO().DisplaySize;
    if (screen.x < 320 || screen.y < 240) return;
    const float k = g.scale > 0.2f && g.scale < 8 ? g.scale : 1;
    float side = floorf(300 * k * g_how.size);
    const float room = (screen.y < screen.x ? screen.y : screen.x) * 0.9f;
    if (side > room) side = floorf(room);
    const float edge = floorf(16 * k), x = floorf(edge + (screen.x - side - edge * 2) * g_how.x), y = floorf(edge + (screen.y - side - edge * 2) * g_how.y);
    const int alpha = (int)(255 * (1 - g_how.clear));
    ImDrawList* d = ImGui::GetForegroundDrawList();
    const double wide = g_how.metres, x0 = me[0] - wide / 2, z0 = me[2] - wide / 2, by = wide / kNet;
    const float line = floorf(2 * k) + 1;
    d->AddRectFilled(ImVec2(x - line, y - line), ImVec2(x + side + line, y + side + line), IM_COL32(16, 17, 20, alpha));
    if (g_head.w) {
        d->PrimReserve(kNet * kNet * 6, (kNet + 1) * (kNet + 1));
        const ImVec2 white = ImGui::GetFontTexUvWhitePixel();
        const unsigned int first = d->_VtxCurrentIdx;
        for (int j = 0; j <= kNet; j++) for (int i = 0; i <= kNet; i++)
            d->PrimWriteVtx(ImVec2(x + side * (float)i / (float)kNet, y + side * (float)j / (float)kNet), white, Colour((x0 + by * i - g_head.x) / g_head.step, (z0 + by * j - g_head.z) / g_head.step, 1, alpha));
        for (int j = 0; j < kNet; j++) for (int i = 0; i < kNet; i++) {
            const unsigned int a = first + (unsigned int)(j * (kNet + 1) + i), b = a + 1, c = a + kNet + 1, e = c + 1;
            d->PrimWriteIdx((ImDrawIdx)a); d->PrimWriteIdx((ImDrawIdx)b); d->PrimWriteIdx((ImDrawIdx)e); d->PrimWriteIdx((ImDrawIdx)a); d->PrimWriteIdx((ImDrawIdx)e); d->PrimWriteIdx((ImDrawIdx)c);
        }
    }
    const float r = floorf(4 * k) + 1;
    for (int i = 0; i < g_dots; i++) {
        const float px = x + (float)((g_dot[i].x - x0) / wide) * side, py = y + (float)((g_dot[i].z - z0) / wide) * side;
        if (!(px > x + r && py > y + r && px < x + side - r && py < y + side - r)) continue;
        if (g_dot[i].man) { d->AddCircleFilled(ImVec2(px, py), r + 1.5f, IM_COL32(16, 17, 20, 255)); d->AddCircleFilled(ImVec2(px, py), r, IM_COL32(255, 255, 255, 255)); }
        else { d->AddRectFilled(ImVec2(px - r, py - r), ImVec2(px + r, py + r), IM_COL32(255, 255, 255, 230)); d->AddRectFilled(ImVec2(px - r + 1.5f, py - r + 1.5f), ImVec2(px + r - 1.5f, py + r - 1.5f), IM_COL32(16, 17, 20, 255)); }
    }
    const ImVec2 middle(x + side / 2, y + side / 2);
    d->AddCircleFilled(middle, r + 3, IM_COL32(16, 17, 20, 255)); d->AddCircleFilled(middle, r + 1, IM_COL32(255, 186, 0, 255));
    d->AddRect(ImVec2(x - line / 2, y - line / 2), ImVec2(x + side + line / 2, y + side + line / 2), IM_COL32(255, 186, 0, 255), 0, 0, line);
    ImFont* body = (ImFont*)(g.font_bold ? g.font_bold : g.font_regular);
    if (!body) return;
    const float px = floorf(15 * k);
    char far_[16];
    int m = (int)(wide / 4 + 0.5), n = 0, t = 1;
    while (t * 10 <= m) t *= 10;
    m = m / t * t;                                        // a round number for the measure
    for (int q = t; q; q /= 10) far_[n++] = (char)('0' + m / q % 10);
    far_[n++] = ' '; far_[n++] = 'm'; far_[n] = 0;
    const float in = floorf(8 * k), bar = (float)(m / wide) * side, low = y + side - in;
    d->AddRectFilled(ImVec2(x + in, low - 2 * k - 1), ImVec2(x + in + bar, low), IM_COL32(255, 255, 255, 255));
    const ImVec2 at(x + in, low - px - 5 * k);
    d->AddText(body, px, ImVec2(at.x + 1, at.y + 1), IM_COL32(0, 0, 0, 255), far_);
    d->AddText(body, px, at, IM_COL32(255, 255, 255, 255), far_);
}
static void Frame(uintptr_t site) {
    AcquireSRWLockShared(&g_lock);
    const bool on = g_how.on && GetTickCount64() - g_how.at < 2000;
    MLImGui g = {};
    double me[3] = {};
    if (on && site && ml->PlayerPos(site, me) && ml->ImGui(&g) && g.context && g.alloc && g.free) {
        ImGui::SetAllocatorFunctions(g.alloc, g.free, g.user);
        ImGui::SetCurrentContext((ImGuiContext*)g.context);
        Paint(g, me);
    }
    ReleaseSRWLockShared(&g_lock);
}
}
