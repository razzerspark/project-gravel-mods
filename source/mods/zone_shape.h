// Zones with corners. zones.txt has "shape <tab> what guests may spawn there: 0 nothing, 1 light vehicles, 2 anything <tab> x,z x,z x,z (tenths of
// a metre) <tab> name" for each. Older Host Tools pass over such a line, and circles are read as they always were. Nothing here needs the game.
#pragma once
#include <math.h>

namespace shape {
static const int kCorners = 60, kRoom = 64 * kCorners;    // for each zone, and for all of them together
struct Point { float x, z; };
struct Points { Point at[kRoom]; int used; };
static const char* Whole(const char* p, const char* end, double& to) {      // null: no number there
    const bool minus = p < end && *p == '-';
    if (minus) p++;
    if (p >= end || *p < '0' || *p > '9') return nullptr;
    double v = 0;
    int n = 0;
    while (p < end && *p >= '0' && *p <= '9' && n++ < 9) v = v * 10 + (*p++ - '0');
    if (p < end && *p >= '0' && *p <= '9') return nullptr;
    to = (minus ? -v : v) / 10;
    return p;
}
// The corners between p and end go to the back of "all". How many there are, or 0 when any of them is not right: then none is taken
static int Read(const char* p, const char* end, Points& all) {
    int n = 0;
    while (p < end) {
        double x, z;
        if (n >= kCorners || all.used + n >= kRoom || !(p = Whole(p, end, x)) || p >= end || *p != ',' || !(p = Whole(p + 1, end, z)) || (p < end && *p != ' ')) return 0;
        all.at[all.used + n++] = { (float)x, (float)z };
        if (p < end) p++;
    }
    if (n < 3) return 0;
    all.used += n;
    return n;
}
// Is that inside, or no more than "slack" metres past the edge?
static bool In(const Point* l, int n, double x, double z, double slack) {
    bool on = false;
    for (int i = 0, j = n - 1; i < n; j = i++) {
        const double ax = l[j].x, az = l[j].z, bx = l[i].x, bz = l[i].z;
        if ((bz > z) != (az > z) && x < (ax - bx) * (z - bz) / (az - bz) + bx) on = !on;
    }
    if (on || slack <= 0) return on;
    for (int i = 0, j = n - 1; i < n; j = i++) {
        const double ax = l[j].x, az = l[j].z, bx = l[i].x - ax, bz = l[i].z - az, len = bx * bx + bz * bz;
        double t = len < 1e-9 ? 0 : ((x - ax) * bx + (z - az) * bz) / len;
        t = t < 0 ? 0 : t > 1 ? 1 : t;
        const double u = ax + t * bx - x, v = az + t * bz - z;
        if (u * u + v * v <= slack * slack) return true;
    }
    return false;
}
// As big as a circle of this radius, to tell which of two zones is the smaller one
static double Radius(const Point* l, int n) {
    double sum = 0;
    for (int i = 0, j = n - 1; i < n; j = i++) sum += (double)l[j].x * l[i].z - (double)l[i].x * l[j].z;
    return sqrt(fabs(sum) / 2 / 3.14159265358979);
}
}
