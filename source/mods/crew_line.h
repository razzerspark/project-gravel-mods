// Crew Sync, the part that thinks: what the host's PC tells the guests' PCs, and what a guest may ask for. By razzerspark.
// It knows neither Steam nor Windows, so that tests can run two or eight of them against each other (source/tests/crew).
//
// A star: every guest talks to the host only. The host's app decides who may look and what they see; this only carries it.
// The app and this mod talk through text files in the mod's folder:
//   me.txt         from the app: what it wants. "share on", "join 1", one "guest" line for each player, answers and questions
//   out_*          from the host's app: the site (text), the dots (text) and the map (picture), just as every guest may see them
//   now.txt        from this mod: how the line stands, who is on it, what was asked and answered
//   in_*           what came from the host. Gone as soon as the line is
//   paid.txt       on a guest's PC: the numbers of the payments that were taken, so that none is ever taken twice
//
// Pay: the host's app says "pay this guest"; the guest's PC is told, adds it to that player's own money and says so. The host's own money stays
// as it is, unless the host chose extreme role play: then this takes it from the host first, and gives it back if the guest says no or was
// never told. The host can have a wage too: a payment to account 0 stays on this PC.
// A guest takes only what they said yes to: no more than the host's terms say, and not more often. Both sides say in their first word
// whether they can do this at all (kCanPay), as older ones would hang up on a word they do not know.
// Everything that comes from the other side is taken for hostile: length, mark, version, order and size are looked at first.
#pragma once
#include <stdint.h>
#include <string.h>
#include <map>
#include <string>
#include <vector>
#include <deque>

namespace crew {
typedef uint64_t Steam;
struct Net {                                              // one side's end of the wire
    struct Event { int line; Steam who; int state; bool safe; };      // state: 1 somebody knocks, 3 connected, 4 gone. safe: over Steam's relay, no address shown
    virtual ~Net() {}
    virtual bool Listen() = 0;                            // the host's ear
    virtual void Deaf() = 0;
    virtual int Dial(Steam host) = 0;                     // 0: it did not work
    virtual bool Accept(int line) = 0;
    virtual void Close(int line, int why) = 0;
    virtual bool Send(int line, const void* data, uint32_t n) = 0;      // false: full just now, try again later
    virtual bool Take(int line, std::string& one) = 0;    // the next message, false: none
    virtual bool Next(Event& e) = 0;
};
struct Shelf {                                            // the mod's folder
    virtual ~Shelf() {}
    virtual bool Read(const char* name, std::string& all, uint64_t& stamp, size_t most) = 0;      // false: not there, or no newer than "stamp"
    virtual bool Write(const char* name, const std::string& all) = 0;
    virtual void Drop(const char* name) = 0;
};
struct Till {                                             // this player's own money in the game. The game's thread does it, a moment later
    virtual ~Till() {}
    virtual void Move(uint64_t no, int64_t much) = 0;     // less than 0 takes, and only when there is enough
    virtual int Moved(uint64_t no) = 0;                   // 0 not yet, 1 done, 2 not enough money, 3 it cannot be done. Asked until it is not 0
};
struct World {                                            // what the game says, looked up on its own thread
    int role = 0;                                         // 0 alone, 1 host, 2 guest
    Steam host = 0;                                       // on a guest's PC
    std::vector<Steam> guests;                            // on the host's PC
    bool placed = false; double x = 0, z = 0; int me = 0;  // where this player is, and which number the game gave them
    bool rich = false; double money = 0;                  // this player's money, when the place of it is known
    std::string name;                                     // what this player is called on Steam, for the payslip
};
enum { kVersion = 1, kHead = 8, kDocs = 3, kPart = 8 * 1024, kMostAsk = 4000, kMostGuests = 7, kMostPay = 100000000 };
enum { kHello = 1, kState = 2, kPartOf = 3, kAsk = 4, kAnswer = 5, kTerms = 6, kWish = 7, kPay = 8, kPaid = 9 };
enum { kCanPay = 1, kSoonest = 45000 };                   // in a byte that older ones leave at 0 and do not look at; and no two payments within 45 seconds
enum { kWhyOld = 1001, kWhyOff = 1002, kWhyOpen = 1003, kWhyBad = 1004, kWhyBye = 1005 };
static const char* const kOut[kDocs] = { "out_site.txt", "out_dots.txt", "out_map.jpg" };
static const char* const kIn[kDocs] = { "in_site.txt", "in_dots.txt", "in_map.jpg" };
static const uint32_t kMost[kDocs] = { 256 * 1024, 32 * 1024, 2 * 1024 * 1024 };

inline void Put32(std::string& s, uint32_t v) { for (int i = 0; i < 4; i++) s += (char)(v >> (8 * i)); }
inline uint32_t Get32(const std::string& s, size_t at) { uint32_t v = 0; for (int i = 0; i < 4; i++) v |= (uint32_t)(uint8_t)s[at + i] << (8 * i); return v; }
inline void Put64(std::string& s, uint64_t v) { Put32(s, (uint32_t)v); Put32(s, (uint32_t)(v >> 32)); }
inline uint64_t Get64(const std::string& s, size_t at) { return Get32(s, at) | (uint64_t)Get32(s, at + 4) << 32; }
inline std::string Head(int kind) { std::string s = "PGCS"; s += (char)kVersion; s += (char)kind; s += '\0'; s += '\0'; return s; }
inline std::string Number(uint64_t v) { char d[24]; int k = 23; d[k] = 0; do d[--k] = (char)('0' + v % 10); while (v /= 10); return d + k; }
inline bool Digits(const std::string& s, uint64_t& v) { if (s.empty() || s.size() > 19) return false; v = 0; for (char c : s) { if (c < '0' || c > '9') return false; v = v * 10 + (uint64_t)(c - '0'); } return true; }
inline std::vector<std::string> Split(const std::string& s, char by) { std::vector<std::string> l(1); for (char c : s) if (c == by) l.emplace_back(); else l.back() += c; return l; }
// one line of text: whole UTF-8, no control characters, no marks that turn the direction of writing
inline bool Clean(const std::string& s, size_t most, bool tabs) {
    if (s.size() > most) return false;
    for (size_t i = 0; i < s.size();) {
        const uint8_t c = (uint8_t)s[i]; int more = c < 0x80 ? 0 : c >= 0xC2 && c < 0xE0 ? 1 : c >= 0xE0 && c < 0xF0 ? 2 : c >= 0xF0 && c < 0xF5 ? 3 : -1;
        if (more < 0 || i + (size_t)more >= s.size() || (c < 0x20 && !(tabs && c == '\t')) || c == 0x7F) return false;
        uint32_t v = more == 0 ? c : c & (0x3F >> more);
        for (int k = 1; k <= more; k++) { const uint8_t d = (uint8_t)s[i + (size_t)k]; if ((d & 0xC0) != 0x80) return false; v = v << 6 | (d & 0x3F); }
        if ((more == 2 && v < 0x800) || (more == 3 && (v < 0x10000 || v > 0x10FFFF)) || (v >= 0xD800 && v < 0xE000) || (v >= 0x80 && v < 0xA0) || (v >= 0x202A && v <= 0x202E) || (v >= 0x2066 && v <= 0x2069) || v == 0x2028 || v == 0x2029) return false;
        i += (size_t)more + 1;
    }
    return true;
}

class Crew {
    struct Right { int state = 0; bool edit = false; };   // 0 no, 1 wait, 2 yes
    struct Doc { std::string all; uint64_t stamp = 0; uint32_t rev = 0; };
    struct Answer { Steam who; uint32_t no; bool ok; std::string text; };
    struct Guest {
        bool pays = false, wish = false; std::string terms;
        Steam who = 0; bool on = false, hello = false; int told = -1; uint64_t since = 0;
        uint32_t rev[kDocs] = {}, at[kDocs] = {}; std::deque<uint64_t> asks; uint32_t answered = 0, asked = 0;
    };
    struct Asked { Steam who; uint32_t no; std::string text; };
    enum Step_ { kNew, kTaking, kSending, kGiving, kSelf, kOver };
    struct Pay { Steam who = 0; uint32_t much = 0; std::string job; Step_ step = kNew; const char* end = ""; bool real = false; bool sent = false; int line = 0; uint64_t since = 0; };      // on the host's PC
    struct Got { uint32_t much = 0; std::string job; bool in = false, bad = false; };      // on a guest's PC
    Net& net; Shelf& shelf; Till& till;
    // what the app wants
    uint64_t meStamp = 0, meAt = 0; bool share = false, join = false; std::map<Steam, Right> rights; std::vector<Answer> answers; std::map<uint32_t, std::string> questions; std::map<Steam, std::string> terms; std::map<uint64_t, Pay> wanted; bool wage = false;
    // host
    bool listening = false; std::map<int, Guest> lines; Doc docs[kDocs]; std::deque<Asked> asked; int turn = 0; uint64_t listenAt = 0;
    std::map<uint64_t, Pay> pays;                         // every payment of this game, by its number
    // guest
    bool hostPays = false; int toldWage = -1; std::string offer; uint32_t offerMuch = 0; std::map<uint64_t, Got> got_; std::deque<std::string> book; bool bookRead = false; uint64_t gotAt = 0; std::map<uint64_t, uint64_t> tillNo; uint64_t lastTill = 0;
    int line = 0; bool up = false, greeted = false, edit = false; std::string link = "off"; Steam dialled = 0; uint64_t dialAt = 0, dialSince = 0; int tries = 0;
    struct { uint32_t rev = 0, total = 0; std::string all; bool open = false; } inbox[kDocs]; bool got[kDocs] = {}; uint32_t sentAsk = 0; std::deque<Answer> heard;
    std::string wrote; uint64_t wroteAt = 0; bool wrotten = false;
    // each game stands for itself: what was wanted in the last one does not count in the next
    int role = -1; uint64_t hostSince = 0; Steam promised = 0;

    // what the host offers: how much, how often, how long until then (seconds), paused or not, the job, the host's name
    static bool Terms(const std::string& t, uint32_t& much) {
        auto f = Split(t, '\t'); uint64_t a, b, c; if (t.size() > 200 || !Clean(t, 200, true) || f.size() != 6 || !Digits(f[0], a) || a > kMostPay || !Digits(f[1], b) || b < 60 || b > 86400 || !Digits(f[2], c) || c > 86400 || (f[3] != "0" && f[3] != "1") || f[4].size() > 40 || f[5].size() > 80) return false;
        much = (uint32_t)a; return true;
    }
    // the app writes it anew every few seconds. When it is closed, nothing is shared or asked for any more
    void ReadMe(uint64_t now) {
        std::string all; if (!shelf.Read("me.txt", all, meStamp, 256 * 1024)) { if (now - meAt > 20000) share = join = wage = false; return; }
        auto rows = Split(all, '\n'); bool whole = false; for (auto& r : rows) { if (!r.empty() && r.back() == '\r') r.pop_back(); if (r == "end") whole = true; }
        if (!whole || rows[0] != "crew\t1") { if (!whole) meStamp = 0; return; }      // half a file: look again
        meAt = now; share = join = wage = false; terms.clear(); wanted.clear(); rights.clear(); answers.clear(); questions.clear();
        for (auto& r : rows) {
            auto f = Split(r, '\t'); uint64_t who, no;
            if (f[0] == "share" && f.size() == 2) share = f[1] == "on";
            else if (f[0] == "join" && f.size() == 2) join = f[1] == "1";
            else if (f[0] == "wage" && f.size() == 2) wage = f[1] == "1";
            else if (f[0] == "terms" && f.size() == 8 && Digits(f[1], who) && who) { std::string t = r.substr(f[0].size() + f[1].size() + 2); uint32_t much; if (Terms(t, much)) terms[who] = t; }
            else if (f[0] == "pay" && f.size() == 6 && Digits(f[1], who) && Digits(f[2], no) && no && (f[5] == "0" || f[5] == "1")) { uint64_t much; if (Digits(f[3], much) && much > 0 && much <= kMostPay && Clean(f[4], 40, false)) { Pay q; q.who = who; q.much = (uint32_t)much; q.job = f[4]; q.real = f[5] == "1"; wanted[no] = q; } }
            else if (f[0] == "guest" && f.size() == 4 && Digits(f[1], who) && who) { Right t; t.state = f[2] == "yes" ? 2 : f[2] == "wait" ? 1 : 0; t.edit = t.state == 2 && f[3] == "1"; rights[who] = t; }
            else if (f[0] == "answer" && f.size() == 5 && Digits(f[1], who) && Digits(f[2], no) && Clean(f[4], 200, false)) answers.push_back({ who, (uint32_t)no, f[3] == "ok", f[4] });
            else if (f[0] == "ask" && f.size() >= 3 && Digits(f[1], no) && no) { std::string t = r.substr(f[0].size() + f[1].size() + 2); if (Clean(t, kMostAsk, true)) questions[(uint32_t)no] = t; }
        }
    }
    void Forget() { for (int d = 0; d < kDocs; d++) { inbox[d].open = false; inbox[d].all.clear(); if (got[d]) shelf.Drop(kIn[d]); got[d] = false; } edit = hostPays = false; toldWage = -1; offer.clear(); offerMuch = 0; }
    void HangUp(int why) { if (line) net.Close(line, why); line = 0; up = greeted = false; Forget(); }
    void Lose(uint64_t now) { line = 0; up = greeted = false; Forget(); tries++; dialAt = now + (uint64_t)(tries < 2 ? 4000 : tries < 5 ? 10000 : 20000); }

    // ---- the host
    void StopSharing(int why) { for (auto& l : lines) net.Close(l.first, why); lines.clear(); if (listening) net.Deaf(); listening = false; asked.clear(); }
    Right Of(Steam who) { auto i = rights.find(who); return i == rights.end() ? Right() : i->second; }
    void HearGuest(int id, Guest& a, const std::string& m, uint64_t now) {
        const int kind = m[5];
        if (kind == kHello && m.size() == kHead) { a.hello = true; a.told = -1; a.pays = m[6] == kCanPay; a.wish = false; a.terms.clear(); return; }
        if (kind == kWish && m.size() == kHead + 1) { a.wish = m[kHead] == 1; return; }
        if (kind == kPaid && m.size() == kHead + 9) {
            auto i = pays.find(Get64(m, kHead)); if (i == pays.end() || i->second.who != a.who || i->second.step != kSending || !i->second.sent) return;      // not theirs, or over already
            if (m[kHead + 8] == 1) { i->second.step = kOver; i->second.end = "paid"; } else Give(i->first, i->second); return;
        }
        if (kind == kAsk && m.size() > kHead + 4) {
            const uint32_t no = Get32(m, kHead); const std::string t = m.substr(kHead + 4); if (no <= a.asked) return;      // said before
            while (!a.asks.empty() && now - a.asks.front() > 10000) a.asks.pop_front();
            const Right r = Of(a.who); std::string say = !r.edit ? "The host has locked the zones." : !Clean(t, kMostAsk, true) ? "The host could not read that." : a.asks.size() >= 12 ? "Too fast. Wait a moment." : "";
            a.asked = no; if (!say.empty()) { Reply(id, no, false, say); return; }
            a.asks.push_back(now); asked.push_back({ a.who, no, t }); if (asked.size() > 60) asked.pop_front(); return;
        }
        net.Close(id, kWhyBad); lines.erase(id);          // nothing else is ever said by our own mod
    }
    void Reply(int id, uint32_t no, bool ok, const std::string& text) { std::string s = Head(kAnswer); Put32(s, no); s += (char)(ok ? 1 : 0); s += text; net.Send(id, s.data(), (uint32_t)s.size()); }
    // ---- pay, on the host's PC
    void Give(uint64_t no, Pay& p) { if (!p.real) { p.step = kOver; p.end = "back"; return; } p.step = kGiving; Order(no, (int64_t)p.much); }      // back to the host, if it came from there
    void Order(uint64_t no, int64_t much) { tillNo[no] = ++lastTill; till.Move(lastTill, much); }      // a number of its own for each: one payment can go out and come back
    int Ordered(uint64_t no) { auto i = tillNo.find(no); return i == tillNo.end() ? 3 : till.Moved(i->second); }
    void Payday(uint64_t now) {
        for (auto& q : wanted) if (!pays.count(q.first)) { Pay p = q.second; p.since = now; pays[q.first] = p; }
        while (pays.size() > 400) { auto i = pays.begin(); while (i != pays.end() && (i->second.step != kOver || wanted.count(i->first))) ++i; if (i == pays.end()) break; tillNo.erase(i->first); pays.erase(i); }
        for (auto& q : pays) {
            Pay& p = q.second; if (p.step == kOver) continue; int id = 0; Guest* a = 0; for (auto& l : lines) if (l.second.who == p.who && l.second.on && l.second.told >= 4 && l.second.pays) { id = l.first; a = &l.second; }
            if (!p.who) { if (p.step == kNew) { p.step = kSelf; Order(q.first, (int64_t)p.much); } const int m = Ordered(q.first); if (m) { p.step = kOver; p.end = m == 1 ? "paid" : "trouble"; } continue; }      // the host's own wage
            if (p.step == kNew) { if (!a || !a->wish) { p.step = kOver; p.end = "off"; continue; } if (p.real) { p.step = kTaking; Order(q.first, -(int64_t)p.much); } else { p.step = kSending; p.since = now; } }
            if (p.step == kTaking) { const int m = Ordered(q.first); if (!m) continue; if (m != 1) { p.step = kOver; p.end = m == 2 ? "poor" : "trouble"; continue; } p.step = kSending; p.since = now; }
            if (p.step == kSending) {
                if (a && p.line != id) { std::string s = Head(kPay); Put64(s, q.first); Put32(s, p.much); s += p.job; if (net.Send(id, s.data(), (uint32_t)s.size())) { p.sent = true; p.line = id; } }      // again on each new line: the guest knows the number
                if (!p.sent && now - p.since > 30000) Give(q.first, p);      // they were gone before they were told
            }
            if (p.step == kGiving) { const int m = Ordered(q.first); if (m) { p.step = kOver; p.end = m == 1 ? "back" : "lost"; } }
        }
    }
    void Host(const World& w, uint64_t now) {
        if (line || up) HangUp(kWhyBye);
        link = "off";
        // a new world: only what the app has written since it could see that world. Until then it may still speak of the old one
        if (!share || meAt < hostSince) { if (listening) StopSharing(kWhyOff); for (auto& q : docs) q = Doc(); if (meAt >= hostSince) Payday(now); return; }      // what was taken and never sent still goes back
        if (!listening && now >= listenAt) { listening = net.Listen(); if (!listening) listenAt = now + 10000; }
        for (int d = 0; d < kDocs; d++) { std::string all; if (shelf.Read(kOut[d], all, docs[d].stamp, kMost[d]) && all != docs[d].all) { docs[d].all.swap(all); docs[d].rev++; } }
        auto here = [&](Steam s) { for (Steam g : w.guests) if (g == s) return true; return false; };
        Net::Event e;
        while (net.Next(e)) {
            if (e.state == 1) {                           // only who sits in this game right now, and each of them once
                if (!here(e.who) || lines.size() >= kMostGuests) { net.Close(e.line, kWhyOff); continue; }
                for (auto i = lines.begin(); i != lines.end();) if (i->second.who == e.who) { net.Close(i->first, kWhyBye); i = lines.erase(i); } else ++i;
                if (net.Accept(e.line)) { Guest g; g.who = e.who; g.since = now; lines[e.line] = g; } else net.Close(e.line, kWhyOff);
            } else { auto i = lines.find(e.line); if (i == lines.end()) continue;
                if (e.state == 3) { if (e.safe) i->second.on = true; else { net.Close(e.line, kWhyOpen); lines.erase(i); } }
                else { net.Close(e.line, kWhyBye); lines.erase(i); } }
        }
        std::vector<int> ids; for (auto& l : lines) ids.push_back(l.first);
        for (int id : ids) {
            Guest& a = lines[id]; if (!here(a.who) || (!a.hello && now - a.since > 25000)) { net.Close(id, kWhyBye); lines.erase(id); continue; }
            if (!a.on) continue;
            std::string m; bool gone = false;
            for (int k = 0; k < 24 && !gone && net.Take(id, m); k++) {
                if (m.size() < kHead || memcmp(m.data(), "PGCS", 4)) { net.Close(id, kWhyBad); lines.erase(id); gone = true; }
                else if (m[4] != kVersion) { net.Close(id, kWhyOld); lines.erase(id); gone = true; }
                else { HearGuest(id, a, m, now); gone = !lines.count(id); }
            }
            if (gone || !a.hello) continue;
            const Right r = Of(a.who); const int tell = r.state * 2 + (r.edit ? 1 : 0);
            if (a.told != tell) { std::string s = Head(kState); s[6] = kCanPay; s += (char)r.state; s += (char)(r.edit ? 1 : 0); if (net.Send(id, s.data(), (uint32_t)s.size())) { if (a.told < 4 && tell >= 4) for (int d = 0; d < kDocs; d++) a.rev[d] = a.at[d] = 0; a.told = tell; } }
            if (a.told >= 4 && a.pays) { auto o = terms.find(a.who); const std::string t = o == terms.end() ? "-" : o->second; if (t != a.terms) { const std::string s = Head(kTerms) + t; if (net.Send(id, s.data(), (uint32_t)s.size())) a.terms = t; } }
            for (auto& q : answers) if (q.who == a.who && q.no > a.answered && q.no <= a.asked) { Reply(id, q.no, q.ok, q.text); a.answered = q.no; }
            if (a.told >= 4) for (int d = 0; d < 2; d++) for (int k = 0; k < 40 && Feed(id, a, d); k++) { }
        }
        Payday(now);
        // the picture is big: one small piece at a time, to one guest after the other, so that the game's own traffic is not pushed aside
        for (int k = 0; k < (int)ids.size(); k++) { const int id = ids[(size_t)((turn + k) % (int)ids.size())]; auto i = lines.find(id); if (i != lines.end() && i->second.on && i->second.told >= 4 && Feed(id, i->second, 2)) { turn = (turn + k + 1) % (int)ids.size(); break; } }
        while (!asked.empty()) { bool done = false; for (auto& q : answers) if (q.who == asked.front().who && q.no >= asked.front().no) done = true; if (!done) break; asked.pop_front(); }
    }
    bool Feed(int id, Guest& a, int d) {                  // the next piece of one paper. false: nothing left, or the line is full
        const Doc& q = docs[d]; if (!q.rev || (a.rev[d] == q.rev && a.at[d] > q.all.size())) return false;
        if (a.rev[d] != q.rev) { a.rev[d] = q.rev; a.at[d] = 0; }
        const uint32_t n = (uint32_t)(q.all.size() - a.at[d] < (size_t)kPart ? q.all.size() - a.at[d] : (size_t)kPart);
        std::string s = Head(kPartOf); s += (char)d; s.append(3, '\0'); Put32(s, q.rev); Put32(s, (uint32_t)q.all.size()); Put32(s, a.at[d]); s.append(q.all, a.at[d], n);
        if (!net.Send(id, s.data(), (uint32_t)s.size())) return false;
        a.at[d] += n; if (a.at[d] >= q.all.size()) a.at[d] = (uint32_t)q.all.size() + 1;
        return true;
    }

    // ---- a guest
    void SayPaid(uint64_t no, bool ok) { std::string s = Head(kPaid); Put64(s, no); s += (char)(ok ? 1 : 0); if (line) net.Send(line, s.data(), (uint32_t)s.size()); }
    std::string Row(uint64_t no) { return Number(dialled) + "\t" + Number(no); }
    bool Booked(const std::string& r) { if (!bookRead) { std::string all; uint64_t st = 0; if (shelf.Read("paid.txt", all, st, 64 * 1024)) for (auto& x : Split(all, '\n')) if (!x.empty()) book.push_back(x); bookRead = true; } for (auto& x : book) if (x == r) return true; return false; }
    bool Book(const std::string& r) { book.push_back(r); while (book.size() > 600) book.pop_front(); std::string all; for (auto& x : book) all += x + "\n"; if (shelf.Write("paid.txt", all)) return true; book.pop_back(); return false; }
    void TakePay(uint64_t no, uint32_t much, const std::string& job, uint64_t now) {
        auto i = got_.find(no); if (i != got_.end()) { if (i->second.in || i->second.bad) SayPaid(no, i->second.in); return; }      // said again on a new line
        const std::string r = Row(no); if (Booked(r)) { SayPaid(no, true); return; }      // taken before this game was started again
        if (!wage || !toldWage || !much || much > offerMuch || (gotAt && now - gotAt < kSoonest) || !Clean(job, 40, false) || !Book(r)) { SayPaid(no, false); return; }      // written down first, and only then taken
        Got g; g.much = much; g.job = job; got_[no] = g; gotAt = now; tillNo[no] = ++lastTill; till.Move(lastTill, (int64_t)much);
    }
    void Banked() {
        for (auto& g : got_) if (!g.second.in && !g.second.bad) { auto t = tillNo.find(g.first); const int m = t == tillNo.end() ? 3 : till.Moved(t->second); if (!m) continue; g.second.in = m == 1; g.second.bad = m != 1; if (m != 1) { const std::string r = Row(g.first); for (auto b = book.begin(); b != book.end(); ++b) if (*b == r) { book.erase(b); break; } } SayPaid(g.first, g.second.in); }
        while (got_.size() > 200) got_.erase(got_.begin());
    }
    void HearHost(const std::string& m, uint64_t now) {
        const int kind = m[5];
        if (kind == kState && m.size() == kHead + 2) {
            const int s = m[kHead]; edit = s == 2 && m[kHead + 1] == 1; const bool can = m[6] == kCanPay; link = s == 2 ? "synced" : s == 1 ? "waiting" : "refused"; if (s != 2) Forget(); else hostPays = can; return;
        }
        if (kind == kTerms && m.size() > kHead) { const std::string t = m.substr(kHead); if (!Terms(t, offerMuch)) { offer.clear(); offerMuch = 0; } else offer = t; return; }
        if (kind == kPay && m.size() >= kHead + 12) { TakePay(Get64(m, kHead), Get32(m, kHead + 8), m.substr(kHead + 12), now); return; }
        if (kind == kAnswer && m.size() >= kHead + 5) { const std::string t = m.substr(kHead + 5); heard.push_back({ 0, Get32(m, kHead), m[kHead + 4] == 1, Clean(t, 200, false) ? t : "" }); if (heard.size() > 20) heard.pop_front(); return; }
        if (kind == kPartOf && m.size() >= kHead + 16 && link == "synced") {
            const int d = (uint8_t)m[kHead]; const uint32_t rev = Get32(m, kHead + 4), total = Get32(m, kHead + 8), at = Get32(m, kHead + 12), n = (uint32_t)(m.size() - kHead - 16);
            if (d < kDocs && total <= kMost[d] && n <= kPart && at <= total && n <= total - at) {
                auto& b = inbox[d]; if (at == 0) { b.open = true; b.rev = rev; b.total = total; b.all.clear(); }
                if (!b.open || b.rev != rev || b.total != total || b.all.size() != at) { b.open = false; return; }
                b.all.append(m, kHead + 16, n);
                if (b.all.size() == total) { b.open = false; if (shelf.Write(kIn[d], b.all)) got[d] = true; b.all.clear(); }
                return;
            }
        }
        if (kind == kPartOf && m.size() >= kHead + 16 && link != "synced") return;      // was on its way when the host said stop
        HangUp(kWhyBad); link = "old"; dialAt = ~0ull;
    }
    void Guest_(const World& w, uint64_t now) {
        if (listening || !lines.empty()) StopSharing(kWhyBye);
        if (!join) { if (line) HangUp(kWhyBye); link = "off"; tries = 0; dialAt = 0; heard.clear(); sentAsk = 0; promised = 0; return; }
        // the click on SYNC was meant for one host. Another one needs a new click
        if (promised && w.host && promised != w.host) { if (line) HangUp(kWhyBye); Forget(); heard.clear(); got_.clear(); link = "moved"; return; }
        if (!w.host) { if (line) HangUp(kWhyBye); link = "nohost"; return; }
        promised = w.host;
        if (dialled != w.host) { if (line) HangUp(kWhyBye); dialled = w.host; tries = 0; dialAt = 0; }
        Net::Event e;
        while (net.Next(e)) {
            if (e.line != line || !line) { if (e.state != 4) net.Close(e.line, kWhyBad); continue; }
            if (e.state == 3) { if (e.safe) up = true; else { HangUp(kWhyOpen); link = "norelay"; dialAt = ~0ull; return; } }
            else if (e.state == 4) { net.Close(line, kWhyBye); const int why = (int)e.who; Lose(now); if (why == kWhyOld) { link = "old"; dialAt = ~0ull; } else if (why == kWhyOpen) { link = "norelay"; dialAt = ~0ull; } else link = "closed"; }
        }
        if (!line) { if (now >= dialAt) { line = net.Dial(w.host); dialSince = now; if (!line) Lose(now); if (link != "closed") link = "searching"; } return; }
        if (!up) { if (now - dialSince > 25000) { net.Close(line, kWhyBye); Lose(now); link = "closed"; } return; }
        if (!greeted) { std::string s = Head(kHello); s[6] = kCanPay; greeted = net.Send(line, s.data(), (uint32_t)s.size()); if (link != "synced") link = "waiting"; }
        std::string m; for (int k = 0; k < 64 && line && net.Take(line, m); k++) {
            tries = 0; if (m.size() < kHead || memcmp(m.data(), "PGCS", 4) || m[4] != kVersion) { HangUp(kWhyBad); link = "old"; dialAt = ~0ull; return; }
            HearHost(m, now);
        }
        Banked();
        if (line && hostPays && link == "synced" && toldWage != (wage ? 1 : 0)) { std::string s = Head(kWish); s += (char)(wage ? 1 : 0); if (net.Send(line, s.data(), (uint32_t)s.size())) toldWage = wage ? 1 : 0; }
        if (line && edit) for (auto& q : questions) if (q.first > sentAsk) { std::string s = Head(kAsk); Put32(s, q.first); s += q.second; if (!net.Send(line, s.data(), (uint32_t)s.size())) break; sentAsk = q.first; }
    }
    void Tell(const World& w, uint64_t now) {
        std::string t = "crew\t1\nstate\t"; t += w.role == 1 ? "host" : w.role == 2 ? "guest" : "alone"; t += "\nlink\t" + (w.role == 1 ? std::string(listening ? "on" : share ? "trouble" : "off") : w.role == 2 ? link : std::string("off")) + "\n";
        if (w.role == 2) { t += edit ? "edit\t1\n" : "edit\t0\n"; for (auto& a : heard) t += "answer\t" + Number(a.no) + (a.ok ? "\tok\t" : "\tno\t") + a.text + "\n"; }
        if (w.role == 1) { for (auto& l : lines) if (l.second.on && l.second.hello) t += "guest\t" + Number(l.second.who) + "\n"; for (auto& a : asked) t += "asked\t" + Number(a.who) + "\t" + Number(a.no) + "\t" + a.text + "\n"; }
        t += "pays\t1\n"; if (!w.name.empty() && Clean(w.name, 80, false)) t += "name\t" + w.name + "\n";
        if (w.rich) t += std::string("purse\t") + (w.money < 0 ? "-" : "") + Number((uint64_t)(w.money < 0 ? -w.money : w.money)) + "\n";
        if (w.role == 1) { for (auto& l : lines) if (l.second.on && l.second.told >= 4) t += "wage\t" + Number(l.second.who) + (l.second.pays ? "\t1\t" : "\t0\t") + (l.second.wish ? "1\n" : "0\n"); for (auto& q : pays) if (wanted.count(q.first)) t += "pay\t" + Number(q.first) + "\t" + (q.second.step == kOver ? q.second.end : "wait") + "\n"; }
        if (w.role == 2 && link == "synced") { t += hostPays ? "canpay\t1\n" : "canpay\t0\n"; if (!offer.empty()) t += "terms\t" + offer + "\n"; }
        if (w.role == 2) for (auto& g : got_) if (g.second.in) t += "got\t" + Number(g.first) + "\t" + Number(g.second.much) + "\t" + g.second.job + "\n";
        if (w.placed) { auto one = [](double v) { std::string s = v < 0 ? "-" : ""; return s + Number((uint64_t)((v < 0 ? -v : v) + .5)); }; t += "me\t" + Number((uint64_t)(w.me < 0 ? 0 : w.me)) + "\t" + one(w.x) + "\t" + one(w.z) + "\n"; }
        t += "end\n"; if (wrotten && t == wrote && now - wroteAt < 1000) return;
        if (shelf.Write("now.txt", t)) { wrote = t; wroteAt = now; wrotten = true; }
    }
public:
    Crew(Net& n, Shelf& s, Till& m) : net(n), shelf(s), till(m) { for (auto k : kIn) shelf.Drop(k); shelf.Drop("me.txt"); }      // the app writes it anew within seconds
    void Step(const World& w, uint64_t now) {             // ten times a second, always from the same thread
        if (w.role != role) { if (w.role == 1 && role >= 0) hostSince = now + 3000; role = w.role; pays.clear(); wanted.clear(); got_.clear(); tillNo.clear(); gotAt = 0; }
        ReadMe(now);
        if (w.role == 1) Host(w, now); else if (w.role == 2) Guest_(w, now);
        else { if (listening || !lines.empty()) StopSharing(kWhyBye); if (line) HangUp(kWhyBye); link = "off"; dialled = 0; heard.clear(); sentAsk = 0; Net::Event e; while (net.Next(e)) if (e.state != 4) net.Close(e.line, kWhyBye); }
        Tell(w, now);
    }
};
}
