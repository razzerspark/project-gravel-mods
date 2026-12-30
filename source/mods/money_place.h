// Where this player's money lies on a site, found in the game's own code instead of a number that somebody wrote down. By razzerspark.
// When something is sold, the game adds the price to the player's money (a double at [site + number]) and then logs "sell: ...player ... sold".
// So: the text, the first place that uses it, and the first double that is stored just before. This way of finding it is from the
// Dirt Town Mod Loader (veilednet and others, MIT licence, see licenses/Dirt-Town-Community-Loader.txt).
// No Windows and no game in here, so that source/tests/crew can try it on made-up code.
#pragma once
#include <stdint.h>
#include <string.h>

struct Stretch { uint32_t at, size; bool code; };         // a part of the exe in memory: code, or data that only is read
static uint32_t MoneyPlace(const uint8_t* g, const Stretch* l, int n) {
    static const char kSold[] = "sell: %splayer %d sold"; const uint32_t len = sizeof kSold - 1;
    for (int i = 0; i < n; i++) {
        if (l[i].code) continue;
        for (uint32_t s = l[i].at + 1; s + len <= l[i].at + l[i].size; s++) {
            if (g[s] != 's' || g[s - 1] || memcmp(g + s, kSold, len)) continue;
            for (int c = 0; c < n; c++) {
                if (!l[c].code) continue;
                for (uint32_t k = l[c].at; k + 7 <= l[c].at + l[c].size; k++) {      // lea register, [that text]
                    int32_t d; if ((g[k] != 0x48 && g[k] != 0x4C) || g[k + 1] != 0x8D || (g[k + 2] & 0xC7) != 5) continue;
                    memcpy(&d, g + k + 3, 4); if (k + 7 + (uint32_t)d != s) continue;
                    for (uint32_t j = k > l[c].at + 0x80 ? k - 0x80 : l[c].at; j + 8 <= k; j++) {      // vmovsd [register + number], xmm
                        uint32_t m; if (g[j] != 0xC5 || g[j + 1] != 0xFB || g[j + 2] != 0x11 || (g[j + 3] & 0xC0) != 0x80 || (g[j + 3] & 7) == 4) continue;
                        memcpy(&m, g + j + 4, 4); if (m > 0x1000 && m < 0x100000) return m % 8 ? 0 : m;
                    }
                    return 0;
                }
            }
        }
    }
    return 0;
}
