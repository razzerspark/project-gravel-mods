// Site Paint · razzerspark. Portable tick logic. No game calls outside the adapter.
#pragma once
#include <algorithm>
#include <array>
#include <cmath>
#include <cstring>
#include <cstdint>
#include <fstream>
#include <sstream>
#include <iomanip>
#include <vector>
#include <map>
#include <filesystem>
#include <stdexcept>
#include <functional>
#include <set>
namespace sp {
using namespace std;
namespace fs=std::filesystem;
inline bool mirror=false; // The setting "swap left and right", in case a left arrow comes out as a right one.
constexpr char build[]="8bc760ee0dcf";
constexpr unsigned char layBytes[]={0x41,0x57,0x41,0x56,0x55,0x57,0x56,0x53,0x48,0x81,0xec,0x68,1,0,0};
constexpr unsigned char clearBytes[]={0x55,0x57,0x56,0x53,0x48,0x83,0xec,0x28,0x0f,0xb6,0x81,0xba,0x63,1,0};
inline bool matches(const char* id,const void* a,const void* b){
 return id && !strcmp(id,build)&&a&&b&&!memcmp(a,layBytes,15)&&!memcmp(b,clearBytes,15);
}
inline void check(bool ok){if(!ok)throw runtime_error("Invalid Site Paint data");}
struct Line {double x,y,u,v,r;int rgb=-1;}; // rgb: a colour of its own, for pictures
using Shape=vector<Line>;
using RGB=array<unsigned char,3>;
struct alignas(8) Step {
 unsigned char bytes[136]{};
 template<class T> void put(int i,T v){memcpy(bytes+i,&v,sizeof v);}
 template<class T> T get(int i)const{T v;memcpy(&v,bytes+i,sizeof v);return v;}
 Step(Line l,RGB rgb){
  double d=hypot(l.u-l.x,l.v-l.y);
  check(d<=16 && l.r>0 && l.r<=1);
  float amount=float(1+2.5*d/l.r);
  check(isfinite(amount)&&float(l.r)>0);
  put(8,l.x);put(16,l.y);put(24,l.u);put(32,l.v);
  put(56,bytes+72);put(124,float(l.r));put(128,amount);put(132,rgb);
 }
 Step(const Step&)=delete;
};
static_assert(sizeof(Step)==0x88 && sizeof(void*)==8);
inline vector<string> fields(string s,char delim='\t'){
 vector<string> v;size_t i;
 while((i=s.find(delim))!=string::npos){v.push_back(s.substr(0,i));s.erase(0,i+1);}
 v.push_back(s);return v;
}
inline double num(string s){
 istringstream in(s);double v;check((in>>noskipws>>v)&&in.eof()&&isfinite(v));return v;
}
inline int integer(string s,int lo,int hi){
 double v=num(s);check(v>=lo&&v<=hi&&floor(v)==v);return int(v);
}
inline bool digits(string s){return !s.empty()&&s.size()<=20&&s.find_first_not_of("0123456789")==string::npos;}
inline vector<string> readFile(fs::path path){
 ifstream f(path,ios::binary);check(bool(f));string s,line;vector<string> rows;
 while(getline(f,line)){if(!line.empty()&&line.back()=='\r')line.pop_back();rows.push_back(line);}
 check(f.eof()&&!f.bad()&&rows.size()>=2&&rows.back()=="end");rows.pop_back();return rows;
}
constexpr size_t mostLines=1500; // of one picture. The game itself sends paint to the guests in parcels of 16 lines
inline bool picture(const string& name){return name.size()==17&&name[0]=='#'&&name.find_first_not_of("0123456789abcdef",1)==string::npos;}
struct Book {
 fs::path dir;mutable map<string,pair<string,Shape>> pictures; // kept while the game runs, so that undo works when the file is gone
 // pic-<16 hex digits>.txt, made by the mod manager: "PIC1 <tab> name", then "x,y,u,v,r,RRGGBB" for each line, "end" last
 const pair<string,Shape>& pic(string name)const{
  auto it=pictures.find(name);if(it!=pictures.end())return it->second;
  check(picture(name));auto rows=readFile(dir/("pic-"+name.substr(1)+".txt"));
  auto head=fields(rows[0]);check(head.size()==2&&head[0]=="PIC1"&&head[1].size()<=40&&rows.size()>1&&rows.size()-1<=mostLines);
  Shape p;p.reserve(rows.size()-1);
  for(size_t i=1;i<rows.size();i++){
   auto a=fields(rows[i],',');check(a.size()==6&&a[5].size()==6&&a[5].find_first_not_of("0123456789ABCDEF")==string::npos);
   Line l{num(a[0]),num(a[1]),num(a[2]),num(a[3]),num(a[4]),(int)stoul(a[5],nullptr,16)};
   check(abs(l.x)<=2.5&&abs(l.u)<=2.5&&l.y>=0&&l.v>=0&&l.y<=5&&l.v<=5&&l.r>=.01&&l.r<=.6);p.push_back(l);
  }
  return pictures.emplace(name,make_pair(head[1],p)).first->second;
 }
 string shown(string name)const{return name[0]=='#'?pic(name).first:name;} // what the host is told
 vector<RGB> colours;map<char,Shape> glyph;map<string,pair<int,Shape>> shapes;vector<string> names;
 explicit Book(fs::path path){
  dir=path.parent_path();
  auto rows=readFile(path);check(rows[0]=="SP1");
  for(size_t i=1;i<rows.size();i++){
   auto f=fields(rows[i]);check(f.size()>1&&!f[1].empty());
   if(f[0]=="rgb"){
    check(f.size()==2&&f[1].size()==6&&f[1].find_first_not_of("0123456789ABCDEF")==string::npos);
    unsigned n=stoul(f[1],nullptr,16);colours.push_back({uint8_t(n>>16),uint8_t(n>>8),uint8_t(n)});continue;
   }
   bool g=f[0]=="glyph";check(g||f[0]=="stamp");Shape p;
   for(size_t j=g?2:3;j<f.size();j++){
    auto a=fields(f[j],',');check(a.size()==(g?4:5));
    Line l{num(a[0]),num(a[1]),num(a[2]),num(a[3]),g?1:num(a[4])};
    for(double v:{l.x,l.y,l.u,l.v})check(v>=(g?0:-2)&&v<=8);
    if(!g)check(abs(l.x)<=2&&abs(l.u)<=2&&l.y>=0&&l.v>=0&&l.r>=.01&&l.r<=.6);
    p.push_back(l);
   }
   check(!p.empty()&&p.size()<=60);
   if(g){check(f[1].size()==1&&glyph.emplace(f[1][0],p).second);}
   else {check(shapes.emplace(f[1],make_pair(integer(f[2],0,4),p)).second);names.push_back(f[1]);}
  }
  check(names.size()==37&&colours.size()==5&&glyph.size()==40);
 }
 Shape shape(string name)const{
  if(name.substr(0,1)=="#")return pic(name).second;
  if(name.substr(0,1)!="@")return shapes.at(name).second;
  auto lines=fields(name.substr(1),'|');check(lines.size()<=2);Shape p;
  double y=lines.size()==2?2.4:0;
  for(auto t:lines){
   check(!t.empty()&&t.size()<=10&&t.front()!=' '&&t.back()!=' ');
   double n=1.55*t.size()-.55,w=min(.92,3.52/n),x=-w*n/2;
   for(char c:t){
    if(c!=' ')for(auto l:glyph.at(c))p.push_back({x+l.x*w/8,y+l.y*.24,x+l.u*w/8,y+l.v*.24,w*.17});
    x+=1.55*w;
   }
   y=0;
  }
  check(!p.empty()&&p.size()<=60);return p;
 }
};
struct Pose{double x=0,z=0,yaw=0;};
struct Mark{Pose at;string name;int size,colour;string time;};
inline double scale(int size){return array<double,3>{.72,1,1.45}.at(size);}
inline RGB colourOf(const Line& l,RGB other){return l.rgb<0?other:RGB{uint8_t(l.rgb>>16),uint8_t(l.rgb>>8),uint8_t(l.rgb)};}
inline Shape world(const Book& b,const Mark& m){
 Shape p=b.shape(m.name);double s=sin(m.at.yaw),c=cos(m.at.yaw),k=scale(m.size);
 auto point=[&](double& x,double& z){
  double a=x*k*(mirror?-1:1),d=z*k;
  x=m.at.x+d*s-a*c;z=m.at.z+d*c+a*s;
  check(isfinite(x)&&isfinite(z)&&abs(x)+.001>abs(x)&&abs(z)+.001>abs(z));
 };
 for(auto& l:p){point(l.x,l.y);point(l.u,l.v);l.r*=k;Step test(l,b.colours.at(m.colour));}
 return p;
}
inline double distance(Pose a,Pose b){return hypot(a.x-b.x,a.z-b.z);}
inline bool turned(Pose a,Pose b){return abs(remainder(a.yaw-b.yaw,6.283185307179586))>0.174532925199433;}
inline Pose ahead(Pose p,double d){return {p.x+d*sin(p.yaw),p.z+d*cos(p.yaw),p.yaw};}
struct Frame {
 Pose p;string site,run,time;uint64_t ms=0;
 bool host=false,foot=false,paused=true,next=false,press=false,allowUndo=false,allowWords=false;
};
struct Port {
 function<void(const Step&)> lay;
 function<bool()> clear;
 function<void(string)> note,log;
 function<void(fs::path,string)> save;
};
struct Engine {
 Book b;Port io;fs::path dir,file;
 string site,run,lastError,name,revision="0";vector<Mark> history,jobs;
 int size=1,colour=-1,repeat=0;bool armed=false,running=false,blocked=false;
 Pose anchor,origin;uint64_t since=0,last=0;double nextAt=0;
 size_t job=0,index=0;Shape strokes;uint64_t asked=0;
 Engine(fs::path d,Port port):b(d/"stamps.txt"),io(port),dir(d),name(b.names.front()){}
 void stop(string why){
  armed=running=false;
  if(!jobs.empty())blocked=true; // A partly painted stamp cannot be silently replayed.
  if(why!=lastError){io.log(why);lastError=why;}
 }
 string serial(const vector<Mark>& v){
  ostringstream o;o<<setprecision(17)<<"run\t"<<run<<"\nsite\t"<<site<<"\n";
  for(auto& m:v)o<<m.time<<'\t'<<m.at.x<<'\t'<<m.at.z<<'\t'<<m.at.yaw<<'\t'<<m.name<<'\t'<<m.size<<'\t'<<m.colour<<'\n';
  return o.str()+"end\n";
 }
 void open(const Frame& f){
  site=f.site;run=f.run;file=dir/("history-"+site+".txt");history.clear();jobs.clear();revision="0";
  armed=running=false;blocked=true;
  check(!fs::exists(pending()));
  if(fs::exists(file)){
   auto rows=readFile(file);check(rows.size()>=2&&rows[0].substr(0,4)=="run\t"&&digits(rows[0].substr(4))&&rows[1]=="site\t"+site);
   for(size_t i=2;i<rows.size();++i){
    auto a=fields(rows[i]);check(a.size()==7&&digits(a[0]));
    Mark m{{num(a[1]),num(a[2]),num(a[3])},a[4],integer(a[5],0,2),integer(a[6],0,4),a[0]};
    world(b,m);history.push_back(m);
   }
  }
  io.save(file,serial(history));blocked=false;
 }
 fs::path pending()const{auto p=file;p+=".pending";return p;}
 void finish(){
  io.save(file,serial(history));check(fs::remove(pending()));jobs.clear();strokes.clear();
 }
 void begin(vector<Mark> list,bool undo){
  ifstream current(file,ios::binary);
  string old((istreambuf_iterator<char>(current)),{});
  check(old==serial(history)&&!fs::exists(pending()));
  for(auto& m:list)world(b,m);
  io.save(pending(),serial(list));blocked=true;
  if(undo&&!io.clear()){check(fs::remove(pending()));blocked=false;stop("The game did not remove the paint");io.note("The game did not remove the paint");return;}
  jobs=move(list);job=index=0;strokes.clear();
  if(undo)history=jobs;else history.push_back(jobs.front());
  if(jobs.empty())finish();
  blocked=false;
 }
 void pump(){
  for(int n=0;n<8&&!jobs.empty();++n){
   auto& m=jobs[job];if(!index)strokes=world(b,m);
   Step step(strokes[index],colourOf(strokes[index],b.colours.at(m.colour)));io.lay(step);
   if(++index==strokes.size()){index=0;if(++job==jobs.size())finish();}
  }
 }
 // A choice that is not in order (too old, half a file, words that are off) is left alone, once. It must not end the painting.
 string refused;
 bool command(const Frame& f){
  if(f.ms-asked<250)return false; // four times a second is soon enough, and the disk is left in peace
  asked=f.ms;auto path=dir/"pick.txt";if(!fs::exists(path))return false;
  ifstream in(path,ios::binary);string all((istreambuf_iterator<char>(in)),{});in.close();
  if(all==refused)return false;
  vector<Mark> kept;bool undo=false;
  try{if(!chosen(f,path,undo,kept))return false;}
  catch(...){refused=all;armed=running=false;io.log("A choice from the mod manager was left alone");return false;}
  if(undo)begin(move(kept),true);
  return true;
 }
 bool chosen(const Frame& f,fs::path path,bool& undo,vector<Mark>& kept){
  auto rows=readFile(path);check(rows.size()==2);
  if(rows[0]!="run\t"+run)return false;
  auto a=fields(rows[1]);check(a.size()>=3&&digits(a[1])&&a[2]==site);
  if(a[1]==revision)return false;
  check(stoull(a[1])>stoull(revision));revision=a[1];armed=running=false;
  if(a[0]=="undo"){
   auto now=stoull(f.time),sent=stoull(a[1])/10000;
   check(sent<=now&&now-sent<=6000);
   check(a.size()==6&&a[5]=="REMOVE ALL INCLUDING HAND PAINT"&&f.allowUndo&&!history.empty()
    &&a[3]==to_string(history.size())&&a[4]==history.back().time);
   if(!f.allowWords)for(const auto& m:history)check(m.name[0]!='@');
   for(const auto& m:history)b.shape(m.name); // all of them can still be painted
   kept=history;kept.pop_back();undo=true;return true;
  }
  check(a.size()==7&&a[0]=="pick"&&!a[3].empty()&&(a[3][0]!='@'||f.allowWords));
  b.shape(a[3]);int k=integer(a[4],0,2),c=integer(a[5],-1,4),r=integer(a[6],0,30);
  check(r%10==0&&(!r||find(b.names.begin(),b.names.begin()+8,a[3])!=b.names.begin()+8));
  name=a[3];size=k;colour=c;repeat=r;io.note(b.shown(name));return true;
 }
 void place(Pose at,const Frame& f){
  for(auto& m:history)if(distance(m.at,at)<.5){stop("Already painted here");io.note("Already painted here");return;}
  int c=colour<0?(name[0]=='@'||name[0]=='#'?0:b.shapes.at(name).first):colour;
  begin({Mark{at,name,size,c,f.time}},false);
 }
 void tick(Frame f)try{
  if(!f.host){stop("Host only");site.clear();return;}
  if(!digits(f.site)||!digits(f.run)||!digits(f.time)){stop("No site");site.clear();return;}
  if(f.site!=site||f.run!=run){stop("Site changed");open(f);name=b.names[0];size=1;colour=-1;repeat=0;last=f.ms;return;}
  if(blocked||f.paused){if(jobs.empty())stop("Paused");return;}
  if(!jobs.empty()){last=f.ms;if(f.press||f.next)running=false;pump();return;} // what was begun is finished, wherever the host is by now
  if(!isfinite(f.p.x)||!isfinite(f.p.z)||!isfinite(f.p.yaw)){stop("Bad pose or clock");return;}
  if(!f.foot){stop("Get out to paint");if(f.press)io.note("Get out to paint");return;}
  if(f.ms<last){stop("Bad pose or clock");return;}
  if(f.ms-last>1000){stop("Tick gap");last=f.ms;return;}
  last=f.ms;
  if(name[0]=='@'&&!f.allowWords){stop("Own words off");name=b.names[0];return;}
  if(command(f))return;
  if(f.next){running=armed=false;auto it=find(b.names.begin(),b.names.end(),name);
   name=(it==b.names.end()||++it==b.names.end())?b.names.front():*it;repeat=0;io.note(name);return;}
  if(running){
   double x=f.p.x-origin.x,z=f.p.z-origin.z,s=sin(origin.yaw),c=cos(origin.yaw);
   double along=x*s+z*c;
   if(f.press||turned(f.p,origin)||abs(x*c-z*s)>.75||along>nextAt+1){running=false;io.note("Repeat stopped");return;}
   if(along>=nextAt){place(ahead(origin,nextAt+3),f);nextAt+=repeat;pump();}
   return;
  }
  lastError.clear();
  if(armed&&(f.ms-since>6000||distance(f.p,anchor)>.5||turned(f.p,anchor)))armed=false;
  if(!f.press)return;
  if(!armed){armed=true;anchor=f.p;since=f.ms;io.note(b.shown(name)+", 3 m ahead. Press again to paint"+(repeat?" every "+to_string(repeat)+" m":""));return;}
  armed=false;origin=anchor;running=repeat!=0;nextAt=repeat;place(ahead(anchor,3),f);pump();
 }catch(...){stop("OFF: invalid or incomplete paint data");blocked=true;}
};
}
