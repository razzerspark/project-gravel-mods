// The host's own card on the screen: where, how big and how see-through the host wants it. Drawn with the game's own Dear
// ImGui, as the loader documents it (docs/CODE_MODS.md, "Your own windows"). It only paints: no window, no mouse, no keys.
// Tick() fills in what it says, Frame() paints it; they may run on different threads, so each works on its own copy.
#pragma once
#define IMGUI_DEFINE_MATH_OPERATORS
#include "imgui.h"

namespace card {
struct Text {
    bool on, locked;                                      // to be shown; the lockdown is on
    float x, y, size, clear;                              // 0..1 of the way from left and top; 1 = normal; 0..1 see-through
    char line[3][112];                                    // what it says, empty ones are left out
    char bad[128];                                        // who was refused last
    ULONGLONG at;                                         // when it was filled in
};
static SRWLOCK g_lock = SRWLOCK_INIT;
static Text g_now;
static volatile ULONGLONG g_drawn;                        // when it was last painted

static void Put(const Text& t) { AcquireSRWLockExclusive(&g_lock); g_now = t; ReleaseSRWLockExclusive(&g_lock); }
static ImU32 Ink(int r, int g, int b, float a) { return IM_COL32(r, g, b, (int)(255 * a + 0.5f)); }

static bool Paint(const MLImGui& g, const Text& t) {
    ImFont* head = (ImFont*)(g.font_black ? g.font_black : g.font_bold), *body = (ImFont*)(g.font_bold ? g.font_bold : g.font_regular);
    const ImVec2 screen = ImGui::GetIO().DisplaySize;
    if (!head || !body || screen.x < 320 || screen.y < 240) return false;
    const float k = (g.scale > 0.2f && g.scale < 8 ? g.scale : 1) * t.size, most = screen.x * 0.6f;
    const auto wide = [&](ImFont* f, float px, const char* s) { return f->CalcTextSizeA(px, 1e9f, 0, s).x; };
    const float big = floorf(17 * k), px = floorf(17 * k), step = floorf(23 * k), in = floorf(14 * k), bar = floorf(5 * k) + 1;
    const char* title = t.locked ? "LOCKDOWN ON" : "YOUR GAME";
    float w = wide(head, big, title), h = in * 0.7f + step;
    for (const auto& l : t.line) if (l[0]) { const float a = wide(body, px, l); if (a > w) w = a; h += step; }
    if (t.bad[0]) { const float a = wide(body, px, t.bad); if (a > w) w = a; h += step; }
    if (w > most) w = most;
    w = floorf(w + in * 2 + bar); h = floorf(h + in * 0.4f);
    const float edge = floorf(16 * k), x = floorf(edge + (screen.x - w - edge * 2) * t.x), y = floorf(edge + (screen.y - h - edge * 2) * t.y);
    const float solid = 1 - t.clear, ink = solid < 0.55f ? 0.55f + solid * 0.45f : 1;      // the letters stay readable
    ImDrawList* d = ImGui::GetForegroundDrawList();
    const ImVec4 inside(x, y, x + w, y + h);              // for the letters alone: nothing is pushed that others could trip over
    d->AddRectFilled(ImVec2(x, y), ImVec2(x + w, y + h), Ink(16, 17, 20, solid));
    d->AddRectFilled(ImVec2(x, y), ImVec2(x + bar, y + h), t.locked ? Ink(232, 85, 62, ink) : Ink(255, 186, 0, ink));
    float at = y + floorf(in * 0.55f);
    const float left = x + bar + in;
    d->AddText(head, big, ImVec2(left, at), t.locked ? Ink(255, 120, 96, ink) : Ink(255, 186, 0, ink), title, nullptr, 0, &inside);
    at += step;
    for (const auto& l : t.line) if (l[0]) { d->AddText(body, px, ImVec2(left, at), Ink(255, 255, 255, ink), l, nullptr, 0, &inside); at += step; }
    if (t.bad[0]) d->AddText(body, px, ImVec2(left, at), Ink(255, 150, 80, ink), t.bad, nullptr, 0, &inside);
    return true;
}
static void Frame(uintptr_t) {
    AcquireSRWLockShared(&g_lock);
    const Text t = g_now;
    ReleaseSRWLockShared(&g_lock);
    const ULONGLONG now = GetTickCount64();
    if (!t.on || now - t.at > 2000) return;
    MLImGui g = {};
    if (!ml->ImGui(&g) || !g.context || !g.alloc || !g.free) return;
    ImGui::SetAllocatorFunctions(g.alloc, g.free, g.user);
    ImGui::SetCurrentContext((ImGuiContext*)g.context);
    if (Paint(g, t)) g_drawn = now;
}
}
