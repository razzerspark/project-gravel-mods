// Every place in dirttown.exe that our mods use, for ONE version of the game. After a game update this is the file to change, and as a rule the
// only one. docs/GAME-UPDATE.md says how, and "build.bat game" does most of the looking for you.
// Never guess a number here: a wrong one crashes the game of the person who hosts.
#pragma once
#include <stdint.h>

static const char kGameBuild[] __attribute__((unused)) = "8bc760ee0dcf";      // the name that the game gives this version. The loader's log shows it
#define GAME [[maybe_unused]] static const uint32_t

// ---- what the game can do: functions
GAME kCheck = 0xD52AD0;             // may this be ordered: (site, player, row) -> why not, or null
GAME kMenuCheck = 0xD52B80;         // the same as the menu and Q ask it: (site, row)
GAME kAsk = 0xD52C60;               // this player's order beside them: (site, row, why, call)
GAME kBring = 0x10BAC40;            // the host's delivery: (site, player, row, why, call) -> its number, -1
GAME kReply = 0x109E700;            // the host's answer to everyone
GAME kAnswer = 0x10A31D0;           // the host's answer to one player: (site, kind, player, number, row, why)
GAME kSendBack = 0x10BE590;         // send one back: (site, player, number, agreed) -> did it go
GAME kMayGo = 0x109D710;            // may it go: (site, player, number) -> why not, or null
GAME kMayMove = 0xF58A50;           // may it be put somewhere else: (site, number) -> why not, or null
GAME kInUse = 0x109C1E0;            // is somebody in it or getting in: (site, number)
GAME kRowOf = 0xD521B0;             // the catalog id of a machine on the site: (site, number)
GAME kCatalog = 0x5837E0;           // the station's catalog: its own rows, then the mods'
GAME kMake = 0x10B36F0;             // builds one: (site, row) -> its number
GAME kSpot = 0xD5CBC0;              // a bike's place beside a player: (out, site, walker, number)
GAME kPut = 0xFA6860;               // stands it there: (site, number, x, z, yaw, null)
GAME kPutDown = 0xD5E420;           // puts any vehicle down, as at the station: (site, number, player, { x, z, yaw }, 1)
GAME kStation = 0xFA6910;           // beside the forward station that is nearest to a walker: (site, number, walker) -> why not
GAME kSize = 0xD4E440;              // the ground a vehicle takes up when it stands: (site, number, 0, out Size)
GAME kSearch = 0xD4FBF0;            // room for that near a point: flat, dry, nothing in the way
GAME kWhere = 0x1BE01D0;            // where a walker stands: (out four doubles, walker)
GAME kGetIn = 0xDB1C90;             // this player gets in, as with the key at the door: (site, number)
GAME kPose = 0x4B4180;              // how a body lies: (out, physics, body)
GAME kFree = 0x1CFA970;             // gives memory back to the game
GAME kLayPaint = 0xD7B6B0;          // lays paint for one step: (context, step)
GAME kClearPaint = 0xD2B330;        // takes the paint off: (site)
GAME kKick = 0xC15C30;             // the host sends a player out of the game: (session, site, player, ban) -> did it happen
GAME kFriends = 0xBF63F0;          // may friends join: (session, a byte). A small thing that the game asks in every picture, so it tells us where the session is
GAME kIsDigger = 0xD0E8E0;          // these six: is this machine one of that kind: (site, machine) -> the machine, or null
GAME kIsDozer = 0xD11920;
GAME kIsLoader = 0xD0CF70;
GAME kIsHauler = 0xD0E4A0;
GAME kIsHook = 0xD13FF0;
GAME kIsRoller = 0xD114E0;

// ---- where the game calls them: the places that the loader lets us step in
GAME kAtOrder = 0x10BAEEE;          // kCheck: the host looks at an order
GAME kAtOrderBeside = 0xD52D3F;     // kCheck: in kAsk
GAME kAtMenu = 0xD52C08;            // kCheck: in kMenuCheck
GAME kAtQMenu = 0xD60E8A;           // kMenuCheck: Q is pressed
GAME kAtQAsk = 0xDB19A2;            // kAsk: Q is pressed
GAME kAtBringMe = 0xD52DC5;         // kBring: for the host
GAME kAtBringGuest = 0xC266FA;      // kBring: for a guest, from the menu
GAME kAtCallGuest = 0xC26772;       // kBring: for a guest, with Q
GAME kAtReply = 0x10BADBA;          // kReply: in kBring
GAME kAtMake = 0x10BAF96;           // kMake: in kBring
GAME kAtSpot = 0x10BAFC5;           // kSpot: in kBring
GAME kAtPut = 0x10BB015;            // kPut: in kBring
GAME kAtMayGo = 0x10BE705;          // kMayGo: in kSendBack
GAME kAtListSendBack = 0x10BF8CA;   // kSendBack: from the game's own list
GAME kAtFriends = 0x974362;         // kFriends: in every picture, on the thread that the game itself kicks on
GAME kDial = 0xC5ECD0;              // connects to another player: (link, Steam account) -> did it start
GAME kAtDialHost = 0xC01EB4;        // kDial: a guest connects to the host. The other call of it goes to a guest: never take that one

// ---- data: what lies where on a site (add it to the site's address)
GAME kPhysics = 0x4A40;             // the physics of the site
GAME kGroundCell = 0x3A24;          // how wide a square of the ground is, a float
GAME kWalkers = 0x15690;            // the number of the first player's own figure in the list of machines, a uint64
GAME kMachines = 0x15760;           // the list of machines
GAME kMachineCount = 0x15768;       // how many, a uint64
GAME kMySeat = 0x15B5C;             // the machine that this player sits in
GAME kMyState = 0x15B60;            // 2 = in the seat
GAME kMyNumber = 0x15C14;           // this player's number, 0 = the host
GAME kMovedBy = 0x15C18;            // for each machine: the player whose game moves it, an int
GAME kSeated = 0x15D68;             // for each machine: somebody else sits in it, a byte
GAME kOwners = 0x15EC8;             // for each machine: its owner's number + 1, 0 = nobody, a byte
GAME kSteamIds = 0x15F10;           // the Steam account of each player, a uint64
GAME kRoster = 0x16328;             // who is on the site: the list
GAME kRosterCount = 0x16330;        // how many, a uint64
GAME kLoads = 0x167A0;              // the load of each bed, floats
GAME kSteps = 0x174BC;              // the steps that the site has run, an int

// ---- data in the exe itself
GAME kFormatTable = 0x1F3F870;      // the functions of a vehicle that is made in the game's mod format
#undef GAME
