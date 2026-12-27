// Site Paint · razzerspark. Windows x64, Community Loader API 5.
#define NOMINMAX
#include "game.h"
#include <cstddef>
#include "modloader.h"
#include "paint.hpp"
#include <memory>
#include <chrono>
using namespace sp;
#ifndef GAMECALL
#define GAMECALL                  // the test runs this file on another system, where the game's way of calling has to be named
#endif
static const MLApi* ml;
static HINSTANCE self;
static const char mod[]="site_paint";
static uintptr_t site;
static unique_ptr<Engine> engine;
static string reason;
static bool failedForGood; // five times is enough: no trying in every step
static void logLine(string s){if(reason!=s){ml->Log(mod,"%s",s.c_str());reason=s;}}
static bool valid(){
 if(!ml||ml->version<5||!ml->game||!ml->game_id||strcmp(ml->game_id,build))return false;
 auto base=(const unsigned char*)ml->game;
 return matches(ml->game_id,base+kLayPaint,base+kClearPaint);
}
static bool enabled(const char* key){
 char s[16]={};ml->Setting(mod,key,s,sizeof s);return !_stricmp(s,"true")||!strcmp(s,"1");
}
static void saveFile(fs::path path,string data){ // a new file first, then swapped in: never half a file
 auto temp=path;temp+=".new";
 ofstream out(temp,ios::binary);out<<data;out.close();check(bool(out));
 check(MoveFileExW(temp.c_str(),path.c_str(),MOVEFILE_REPLACE_EXISTING));
}
static void lay(const Step& step){
 void* empty=nullptr;struct Context{uintptr_t site;void** pointer;} context{site,&empty};
 using Lay=void(GAMECALL*)(void*,const Step*);
 ((Lay)((uintptr_t)ml->game+kLayPaint))(&context,&step);
}
static bool clearAll(){
 using Clear=bool(GAMECALL*)(uintptr_t);
 return ((Clear)((uintptr_t)ml->game+kClearPaint))(site);
}
// Which stretch of play this is. The game counts its own steps at site+0x174BC. Another site, a count that goes back or leaps
// ahead, or a different player in charge: that is a new stretch, with a new number and an empty list, so nothing that was chosen or
// painted before is ever used on another site. While the game is paused no step comes, and the engine lets go after one second.
static uint64_t runNo;
static uintptr_t runSite;
static int runStep;
static void forget(const fs::path& dir){ // lists of earlier stretches: they belong to a site that may be a different one now
 error_code e;vector<fs::path> old;
 for(fs::directory_iterator i(dir,e),end;!e&&i!=end;i.increment(e)){auto n=i->path().filename().wstring();if(n.rfind(L"history-",0)==0)old.push_back(i->path());}
 for(auto& p:old)fs::remove(p,e);
}
static bool newRun(uintptr_t current){
 const int step=*(const int*)(current+kSteps),gone=step-runStep;
 const bool fresh=!runNo||current!=runSite||gone<0||gone>600;
 runSite=current;runStep=step;
 if(fresh){
  uint64_t now=(uint64_t)chrono::duration_cast<chrono::milliseconds>(chrono::system_clock::now().time_since_epoch()).count();
  runNo=now>runNo?now:runNo+1;
 }
 return fresh;
}
static bool pose(Frame& f){
 auto list=*(const uintptr_t* const*)(site+kMachines);
 auto i=*(const uint64_t*)(site+kWalkers);
 f.foot=false;if(!list||i>=*(const uint64_t*)(site+kMachineCount)||!list[i])return false;
 uintptr_t figure=list[i];
 if(ml->Controlled(site)!=figure)return true;
 f.foot=true;
 auto table=*(const uintptr_t* const*)figure;
 if(!table||!table[0xF0/8])return false;
 alignas(32) double p[8]={};
 using Where=void*(GAMECALL*)(double*,uintptr_t);
 ((Where)table[0xF0/8])(p,figure);
 f.p={p[0],p[2],*(const float*)(figure+0x1190)};
 return isfinite(p[1])&&isfinite(*(const float*)(site+kGroundCell))&&*(const float*)(site+kGroundCell)>0;
}
static void Tick(uintptr_t current)try{
 static bool guest=false,failed=false;
 if(failed||failedForGood)return;
 if(!valid()){failed=true;logLine("OFF: game changed");return;}
 int me=-1;
 if(ml->Session(&me)&&me!=0){
  if(!guest)logLine("Host only");
  if(ml->KeyPressed(mod,"paint key")|ml->KeyPressed(mod,"next stamp"))ml->Toast("Site Paint: only the host can paint");
  guest=true;engine.reset();runNo=0;return;
 }
 guest=false;Frame f;f.host=true;
 if(!current){engine.reset();runNo=0;return;}
 site=current;
 const bool fresh=newRun(current);
 if(fresh)engine.reset();
 if(!engine){
  wchar_t path[32768];DWORD n=GetModuleFileNameW(self,path,32768);check(n&&n<32768);
  Port io{lay,clearAll,[](string t){ml->Toast(t.c_str());},logLine,saveFile};
  const fs::path dir=fs::path(path).parent_path();
  if(fresh)forget(dir);
  engine=make_unique<Engine>(dir,io);
 }
 f.site=f.run=to_string(runNo);f.paused=false;mirror=enabled("swap left and right");
 f.ms=GetTickCount64();
 f.time=to_string(chrono::duration_cast<chrono::milliseconds>(chrono::system_clock::now().time_since_epoch()).count());
 f.allowUndo=enabled("undo last");f.allowWords=enabled("own words");
 f.next=ml->KeyPressed(mod,"next stamp");f.press=ml->KeyPressed(mod,"paint key");
 if(!pose(f))f.p.x=NAN; // no figure to stand on the site with
 else if(!f.foot)f.p={}; // at the wheel: the engine says so
 engine->tick(f);
 static string previous;static uint64_t written=0;
 char key[40]={};ml->KeyName(mod,"paint key",key,sizeof key);
 const bool ready=!engine->blocked&&f.foot&&engine->jobs.empty();
 string state="run\t"+f.run+"\n"+f.site+"\t"+key+"\t"+to_string(f.allowWords)+"\t"+to_string(f.allowUndo)+"\t"+engine->name+"\t"+engine->revision+"\nend\n";
 if(!ready)state="run\t0\nend\n";
 if(previous!=state||f.ms-written>=1000){written=f.ms;saveFile(engine->dir/"state.txt",state);previous=state;}
}catch(...){
 static int times=0;engine.reset();runNo=0;logLine("Site Paint could not use its files");
 if(++times>=5){failedForGood=true;ml->Toast("Site Paint is switched off until the next start: it cannot save its files");}
}
BOOL WINAPI DllMain(HINSTANCE h,DWORD why,LPVOID){
 if(why!=DLL_PROCESS_ATTACH)return TRUE;
 self=h;DisableThreadLibraryCalls(h);ml=MLBind();
 if(!ml)return TRUE;
 const bool ok=valid()&&ml->Subscribe(mod,ML_TICK,(void*)&Tick);
 logLine(ok?"ON: the host can paint signs on the ground":"OFF: this game is not as expected");
 return TRUE;
}
