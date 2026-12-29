// Crew Sync without the game: one host and its guests on a pretend wire that can be full, slow or hostile.
// g++ -std=c++17 -I source/mods source/tests/crew/crew_test.cpp -o /tmp/crew && /tmp/crew
#include "crew_line.h"
#include <cstdio>
#include <cstdlib>
#include <memory>
using namespace crew; using std::string;
static int good, bad; static void Ok(const char* what, bool yes) { if (yes) good++; else { bad++; printf("FAILED: %s\n", what); } }
struct Wire { int next = 1; struct End { struct Side* a; int ia; struct Side* b; int ib; }; std::vector<End> all; };
struct Side : Net, Shelf {
    Wire& w; Steam me; static std::map<Steam, Side*> who; bool ear = false, safe = true, canHear = true; int room = 1 << 30; std::deque<Event> ev; struct L { Side* to; int there; std::deque<string> in; bool open = false; }; std::map<int, L> l; int closed = 0, why = 0;
    std::map<string, std::pair<string, uint64_t>> f; uint64_t clock = 1; int writes = 0;
    Side(Wire& x, Steam s) : w(x), me(s) { who[s] = this; }
    bool Listen() override { ear = canHear; return ear; } void Deaf() override { ear = false; }
    int Dial(Steam h) override { Side* o = who[h]; int a = w.next++; if (!o || !o->ear) { l[a] = L{ 0, 0, {}, false }; ev.push_back({ a, 0, 4, false }); return a; } int b = w.next++; l[a] = L{ o, b, {}, false }; o->l[b] = L{ this, a, {}, false }; o->ev.push_back({ b, me, 1, false }); return a; }
    bool Accept(int id) override { auto& x = l[id]; if (!x.to) return false; x.open = x.to->l[x.there].open = true; ev.push_back({ id, x.to->me, 3, safe }); x.to->ev.push_back({ x.there, me, 3, x.to->safe }); return true; }
    void Close(int id, int y) override { closed++; why = y; auto i = l.find(id); if (i == l.end()) return; Side* o = i->second.to; int t = i->second.there; l.erase(i); if (o && o->l.count(t)) { o->l[t].to = 0; o->ev.push_back({ t, (Steam)y, 4, false }); } }
    bool Send(int id, const void* d, uint32_t n) override { auto i = l.find(id); if (i == l.end() || !i->second.to) return true; if (room < (int)n) return false; room -= (int)n; i->second.to->l[i->second.there].in.push_back(string((const char*)d, n)); return true; }
    bool Take(int id, string& o) override { auto i = l.find(id); if (i == l.end() || i->second.in.empty()) return false; o = i->second.in.front(); i->second.in.pop_front(); return true; }
    bool Next(Event& e) override { if (ev.empty()) return false; e = ev.front(); ev.pop_front(); return true; }
    void Set(const char* n, const string& s) { f[n] = { s, ++clock }; }
    bool Read(const char* n, string& a, uint64_t& st, size_t most) override { auto i = f.find(n); if (i == f.end() || i->second.second == st || i->second.first.size() > most) return false; a = i->second.first; st = i->second.second; return true; }
    bool Write(const char* n, const string& s) override { writes++; Set(n, s); return true; } void Drop(const char* n) override { f.erase(n); }
    string Now() { return f["now.txt"].first; } bool Has(const string& s) { return Now().find(s) != string::npos; }
};
std::map<Steam, Side*> Side::who;
struct Play {
    Wire w; Side h{ w, 100 }; std::vector<std::unique_ptr<Side>> g; std::unique_ptr<Crew> H; std::vector<std::unique_ptr<Crew>> G; World wh; std::vector<World> wg; uint64_t t = 1000;
    Play(int n = 1) { H.reset(new Crew(h, h)); wh.role = 1; for (int i = 0; i < n; i++) { g.emplace_back(new Side(w, 201 + i)); G.emplace_back(new Crew(*g[i], *g[i])); World x; x.role = 2; x.host = 100; wg.push_back(x); wh.guests.push_back(201 + i); } }
    bool alive = true; void Run(int n) { while (n--) { t += 100; if (alive && t % 5000 == 0) { auto beat = [](Side& s) { auto i = s.f.find("me.txt"); if (i != s.f.end()) i->second.second = ++s.clock; }; beat(h); for (auto& x : g) beat(*x); } H->Step(wh, t); for (size_t i = 0; i < G.size(); i++) G[i]->Step(wg[i], t); } }
    void Host(const string& rest) { h.Set("me.txt", "crew\t1\nshare\ton\n" + rest + "end\n"); }
    void Join(int i, const string& rest = "") { g[i]->Set("me.txt", "crew\t1\njoin\t1\n" + rest + "end\n"); }
};
int main() {
    { Play p; p.Join(0); p.Run(5); Ok("a host who does not share is not found", p.g[0]->Has("link\tclosed")); Ok("and the host hears nothing", !p.h.ear);
      p.Host(""); p.h.Set("out_site.txt", "secret"); p.Run(80); Ok("shared, but this one was not let in", p.g[0]->Has("link\trefused")); Ok("nothing was sent", !p.g[0]->f.count("in_site.txt")); Ok("the host sees who knocks", p.h.Has("guest\t201"));
      p.Host("guest\t201\twait\t0\n"); p.Run(3); Ok("waiting", p.g[0]->Has("link\twaiting")); Ok("still nothing", !p.g[0]->f.count("in_site.txt"));
      p.Host("guest\t201\tyes\t0\n"); p.Run(3); Ok("synced", p.g[0]->Has("link\tsynced") && p.g[0]->Has("edit\t0")); Ok("the site is there", p.g[0]->f["in_site.txt"].first == "secret");
      p.h.Set("out_site.txt", "newer"); p.Run(2); Ok("a change arrives", p.g[0]->f["in_site.txt"].first == "newer");
      p.h.Set("out_site.txt", ""); p.Run(2); Ok("an empty one too", p.g[0]->f["in_site.txt"].first == "");
      string map(300000, 'x'); for (size_t i = 0; i < map.size(); i++) map[i] = (char)(i * 7 + i / 255); p.h.Set("out_map.jpg", map); p.Run(3); Ok("a picture takes its time", !p.g[0]->f.count("in_map.jpg")); p.Run(45); Ok("a picture arrives whole", p.g[0]->f["in_map.jpg"].first == map);
      p.Host("guest\t201\tno\t0\n"); p.Run(3); Ok("the host stops it: all gone", p.g[0]->Has("link\trefused") && !p.g[0]->f.count("in_site.txt") && !p.g[0]->f.count("in_map.jpg"));
      p.Host("guest\t201\tyes\t0\n"); p.Run(60); Ok("and allows it again: all back", p.g[0]->f["in_map.jpg"].first == map);
      p.g[0]->Set("me.txt", "crew\t1\njoin\t0\nend\n"); p.Run(3); Ok("unsync: gone here, and the host sees it", p.g[0]->Has("link\toff") && !p.g[0]->f.count("in_site.txt") && !p.h.Has("guest\t201"));
      p.Join(0); p.Run(60); Ok("sync again", p.g[0]->f["in_map.jpg"].first == map); p.wh.guests.clear(); p.Run(2); Ok("left the game: line closed", p.g[0]->l.empty() || !p.h.Has("guest\t201")); }
    { Play p; p.Host("guest\t201\tyes\t0\n"); p.Join(0, "ask\t1\tadd\tA\n"); p.Run(6); Ok("no right to edit: not even sent", !p.h.Has("asked"));
      p.Host("guest\t201\tyes\t1\n"); p.Run(4); Ok("with it: the host's app is asked", p.h.Has("asked\t201\t1\tadd\tA")); Ok("once", p.h.Now().find("asked", p.h.Now().find("asked") + 3) == string::npos);
      p.Host("guest\t201\tyes\t1\nanswer\t201\t1\tok\tDone\n"); p.Run(3); Ok("answered", p.g[0]->Has("answer\t1\tok\tDone") && !p.h.Has("asked"));
      string many; for (int i = 1; i <= 30; i++) many += "ask\t" + std::to_string(i) + "\tx\n"; p.Join(0, many); p.Run(6); Ok("too many at once are held back", p.g[0]->Has("Too fast")); }
    { Play p(7); string r; for (int i = 0; i < 7; i++) { r += "guest\t" + std::to_string(201 + i) + "\tyes\t0\n"; p.Join(i); } p.Host(r); p.h.Set("out_site.txt", string(200000, 's')); p.h.Set("out_dots.txt", "d"); p.h.Set("out_map.jpg", string(100000, 'm')); p.Run(150); bool all = true; for (auto& g : p.g) all = all && g->f["in_site.txt"].first.size() == 200000 && g->f["in_map.jpg"].first.size() == 100000; Ok("seven guests get all of it", all); for (auto& g : p.g) for (Steam s = 201; s < 208; s++) if (g->Has(std::to_string(s))) all = false; Ok("no guest learns another's account", all); }
    { Play p; p.Host("guest\t201\tyes\t0\n"); p.h.Set("out_map.jpg", string(200000, 'm')); p.Join(0); p.h.room = 30000; p.Run(30); Ok("a full line waits", !p.g[0]->f.count("in_map.jpg")); p.h.room = 1 << 30; p.Run(40); Ok("and goes on where it was", p.g[0]->f["in_map.jpg"].first.size() == 200000); }
    { Play p; p.Host("guest\t201\tyes\t0\n"); p.g[0]->safe = false; p.Join(0); p.Run(5); Ok("no relay: closed at once, and it stays off", p.g[0]->Has("link\tnorelay") && p.g[0]->l.empty()); int c = p.w.next; p.Run(400); Ok("not tried again", p.w.next == c); }
    { Play p; p.Host("guest\t201\tyes\t0\n"); p.h.safe = false; p.Join(0); p.Run(5); Ok("the host sees no relay: closed", !p.h.Has("guest\t201") && !p.g[0]->Has("link\tsynced")); }
    { Play p; p.Host("guest\t999\tyes\t1\n"); Side s(p.w, 999); World x; x.role = 2; x.host = 100; Crew c(s, s); s.Set("me.txt", "crew\t1\njoin\t1\nend\n"); for (int i = 0; i < 20; i++) { p.Run(1); c.Step(x, p.t); } Ok("somebody who is not in the game gets nowhere", !s.Has("synced") && !p.h.Has("999")); }
    srand(4); for (int round = 0; round < 3000; round++) {   // both sides are fed rubbish
        Play p; p.Host("guest\t201\tyes\t1\n"); p.Join(0); p.h.Set("out_site.txt", "abc"); p.Run(4); auto& to = rand() % 2 ? p.h : *p.g[0]; if (to.l.empty()) continue; auto& in = to.l.begin()->second.in;
        for (int k = 0; k < 3; k++) { string m = rand() % 3 ? Head(rand() % 7) : ""; int n = rand() % 60; while (n--) m += (char)(rand() % 3 ? rand() : 0); if (rand() % 4 == 0 && m.size() > 5) m[4] = 2; in.push_back(m); } p.Run(3); good++; }
    { Play p; p.Host("guest\t201\tyes\t0\n"); p.Join(0); p.Run(4); string s = Head(kPartOf); s += (char)0; s.append(3, '\0'); Put32(s, 9); Put32(s, 0x7fffffff); Put32(s, 0); s += "x"; p.g[0]->l.begin()->second.in.push_back(s); p.Run(1); Ok("a host that sends too much is dropped", p.g[0]->Has("link\told") && p.g[0]->l.empty()); }
    { Play p; p.Host("guest\t201\tyes\t0\n"); p.Join(0); p.Run(4); p.wg[0].role = 0; p.Run(2); Ok("the game was left", p.g[0]->Has("state\talone") && !p.g[0]->f.count("in_site.txt")); p.wh.role = 0; p.Run(2); Ok("the host went home", !p.h.ear); }
    { Play p; p.h.Set("me.txt", "crew\t1\nshare\ton\n"); p.Run(2); Ok("half a file is not believed", !p.h.ear); p.Host(""); p.Run(1); Ok("the whole one is", p.h.ear); }
    { Play p; p.Host("guest\t201\tyes\t0\n"); p.h.Set("out_site.txt", "abc"); p.Join(0); p.Run(6); Ok("on", p.g[0]->Has("synced")); p.alive = false; p.Run(230); Ok("the apps were closed: nothing is shared any more", !p.h.ear && !p.g[0]->f.count("in_site.txt")); }
    { Play p; p.h.canHear = false; p.Host(""); p.Run(3); Ok("Steam says no: said so", p.h.Has("link\ttrouble")); }
    { Play p; p.wg[0].placed = true; p.wg[0].me = 1; p.wg[0].x = -12.6; p.wg[0].z = 7.2; p.Run(1); Ok("where I am", p.g[0]->Has("me\t1\t-13\t7")); }
    // from one game to the next: nothing goes along
    { Play p; Side h2(p.w, 300); Crew H2(h2, h2); World w2; w2.role = 1; w2.guests.push_back(201); h2.Set("me.txt", "crew\t1\nshare\ton\nguest\t201\tyes\t1\nend\n"); h2.Set("out_site.txt", "other"); auto both = [&](int n) { while (n--) { if (p.t % 5000 == 0) h2.f["me.txt"].second = ++h2.clock; p.Run(1); H2.Step(w2, p.t); } };
      p.Host("guest\t201\tyes\t1\n"); p.h.Set("out_site.txt", "first"); p.Join(0, "ask\t7\tadd\tA\n"); both(8); Ok("synced with the first host", p.g[0]->f["in_site.txt"].first == "first");
      p.wg[0].host = 300; both(100); Ok("straight into another game: not synced there by itself", !p.g[0]->Has("synced") && !h2.Has("guest\t201") && !h2.Has("asked")); Ok("nothing of the first host is left", !p.g[0]->f.count("in_site.txt")); Ok("the app is told", p.g[0]->Has("link\tmoved"));
      p.g[0]->Set("me.txt", "crew\t1\nend\n"); both(3); p.Join(0); both(8); Ok("after a new click it works", p.g[0]->f["in_site.txt"].first == "other");
      p.wg[0].role = 0; p.wg[0].host = 0; both(2); p.wg[0].role = 2; p.wg[0].host = 100; both(100); Ok("through the menu, faster than the app looks: the same", !p.g[0]->Has("synced") && p.g[0]->Has("link\tmoved")); }
    { Play p; p.Host("guest\t201\tyes\t0\n"); p.h.Set("out_site.txt", "old world"); p.Join(0); p.Run(6); p.alive = false; p.wh.role = 0; p.Run(5); p.g[0]->f.erase("in_site.txt"); p.wh.role = 1; p.Run(30); Ok("the host's next world: the old map is not shown there", !p.g[0]->f.count("in_site.txt") && !p.h.ear);
      p.h.Set("out_site.txt", "new world"); p.Host("guest\t201\tyes\t0\n"); p.Join(0); p.Run(5); p.Host("guest\t201\tyes\t0\n"); p.Join(0); p.Run(150); Ok("once the app has seen the new one, it is", p.g[0]->f["in_site.txt"].first == "new world"); }
    { Wire w; Side s(w, 100); s.Set("me.txt", "crew\t1\nshare\ton\nguest\t201\tyes\t1\nend\n"); Crew c(s, s); World x; x.role = 1; c.Step(x, 1000); c.Step(x, 1100); Ok("what the app wrote before the last game counts no more", !s.ear); }
    Ok("plain text", Clean("Tip Area ÄÖ 日本 😀", 200, false)); Ok("no line breaks", !Clean("a\nb", 9, true)); Ok("no direction marks", !Clean("a\xE2\x80\xAE" "b", 9, true)); Ok("no broken letters", !Clean("a\xC3", 9, true) && !Clean("\xC0\x80", 9, true) && !Clean("\xED\xA0\x80", 9, true)); Ok("not too long", !Clean("abcd", 3, true));
    printf("%d good, %d bad\n", good, bad); return bad ? 1 : 0;
}
