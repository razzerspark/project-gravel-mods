using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ProjectGravel;

static class MoreChecks {
    static void Expect(string label,bool value) { RunTests.Ok(label,value); }
    public static void Run(string repo,string temp) {
        using (var game=new PretendGame(repo,Path.Combine(temp,"more-checks"))) {
            game.Start();
            if (Core.Home!=game.Home || Core.Game!=game.Game) throw new Exception("Pretend game only");
            Expect("Empty message",Speech.Clean(null)=="");
            Expect("Message whitespace",Speech.Clean("  one\r\n two\t ")=="one two");
            Expect("Message length",Speech.Clean(new string('a',200)).Length==Speech.Most);
            Speech.Now.Ready=new List<string>{"  ready  ","",null};
            Speech.Now.Welcome=" hello "; Speech.Now.Greets=true;
            Speech.Save(); Speech.Load();
            Expect("Saved messages",Speech.Now.Ready.SequenceEqual(new[]{"ready"}) && Speech.Now.Greets && Speech.Now.Welcome=="hello");

            Expect("Zone length",Places.Tidy(new string('a',99)).Length==Places.NameMost);
            Expect("Zone control",Places.Tidy(" a\tb ")=="a b");
            var zone=new Place {Site="Test",Name="Pit",Keep=true,R=5,X=-10,Z=-20};
            Places.All=new List<Place>{zone}; Places.Save(); Places.Load();
            Expect("Zone file",Places.All.Count==1 && Places.All[0].Keep && Places.All[0].X==-10);
            Places.Push("1","Test");
            Expect("Zone boundary",Places.Spares(-7,-16)=="Pit");
            Expect("Outside",Places.Spares(-6,-16)=="");
            Places.Push("1","Other");
            Expect("Different site",Places.Spares(-10,-20)=="");
            Places.Push("1","Test"); Places.All[0].On=false;
            Expect("Inactive zone",Places.Spares(-10,-20)=="");

            Core.Set["quiet"]="true"; Core.Set["notify"]="true"; Core.Set["note join"]="true"; Core.Set["note lockdown"]="true";
            Core.Set["note gap"]="9999"; Expect("Gap fallback",Note.Gap==8);
            int seen=0; var before=Note.Out;
            try {
                Note.Drop(); Note.Out=(title,text)=>{seen++;};
                Note.Show("join","Join",""); Expect("Quiet skips join",seen==0);
                Note.Show("lockdown","Lock",""); Expect("Important passes",seen==1);
                Core.Set["notify"]="false"; Note.Show("lockdown","Lock",""); Expect("Master off",seen==1);
            } finally { Note.Out=before; Note.Drop(); }

            var a=new SitePreset(); var b=new SitePreset();
            Expect("Empty comparison",Diffs.Of(a,b).Count==0);
            a.ModVersions["host_tools"]="1.0"; b.ModVersions["host_tools"]="1.1";
            Expect("Version informational",Diffs.Of(a,b).Count==1 && !Diffs.Of(a,b).First().Counts);
            a.ModSettings["host_tools"]=new Dictionary<string,string>{{"lockdown key","F8"},{"enabled","true"}};
            b.ModSettings["host_tools"]=new Dictionary<string,string>{{"lockdown key","F9"},{"enabled","false"}};
            Expect("Ignore keys",Diffs.Of(a,b).Count(x=>x.Counts)==1);
            Expect("Symmetry",Diffs.Of(b,a).Single(x=>x.Counts).Left==Diffs.Of(a,b).Single(x=>x.Counts).Right);
            BySites.Set("Test","alpha"); BySites.Set("Other","beta");
            Expect("Site assignment",BySites.Of("Test")=="alpha" && BySites.Of("Other")=="beta");
            BySites.Set("Test",""); Expect("Site clear",BySites.Of("Test")=="" && BySites.Of("Other")=="beta");
            Expect("No placeholder",!BySites.Known("Unknown site").Contains("Unknown site"));

            Type book=typeof(Window).GetNestedType("RoadBook",BindingFlags.NonPublic);
            string file=Path.Combine(repo,"source","mods","site_paint.stamps.txt");
            var full=Activator.CreateInstance(book,new object[]{file});
            Expect("Picker count",((System.Collections.ICollection)book.GetField("All").GetValue(full)).Count==37);
            string broken=Path.Combine(game.Root,"paint.txt");
            File.WriteAllLines(broken,File.ReadAllLines(file).Where(row=>!row.StartsWith("stamp\t")));
            bool rejected=false;
            try { Activator.CreateInstance(book,new object[]{broken}); }
            catch (TargetInvocationException e) { rejected=e.InnerException is InvalidDataException; }
            Expect("Missing stamps",rejected);

            Core.Set["dash port"]="80"; Expect("Port fallback",Dash.Port==8527);
            Core.Set["dash port"]="4321"; Expect("Loopback only",Dash.Url()=="http://127.0.0.1:4321/live-dash/index.html");
            var reader=typeof(Dash).GetMethod("Read",BindingFlags.NonPublic|BindingFlags.Static);
            var where=typeof(Dash).GetMethod("WhereIs",BindingFlags.NonPublic|BindingFlags.Static);
            string data=Path.Combine(game.Root,"dash.txt");
            string frame="dash\t1\t7\t123\tactive\thost\nx\t-10\nz\t-20\nend\t7\n";
            File.WriteAllText(data,frame);
            var block=reader.Invoke(null,new object[]{data});
            Dash.Know("Test",new[]{new Place {Site="Test",Free=true,Name="Open",X=-10,Z=-20},zone});
            var answer=(Dictionary<string,string>)where.Invoke(null,new object[]{block});
            Expect("Strictest overlap",answer["zone"]=="Pit");
            File.WriteAllText(data,frame.Replace("host","guest"));
            var guest=reader.Invoke(null,new object[]{data});
            Expect("Guest zone hidden",((Dictionary<string,string>)where.Invoke(null,new object[]{guest}))["zone"]=="");
            // what the mod says about the grade sticks, as the page gets it
            var said=typeof(Dash).GetMethod("Said",BindingFlags.NonPublic|BindingFlags.Static); Func<string,double,string> say=(k,v)=>(string)said.Invoke(null,new object[]{k,v});
            Expect("Stick groups",string.Join(" ",Enumerable.Range(0,8).Select(i=>say("gradeGroup",i)).ToArray())=="\"Red\" \"Blue\" \"Yellow\" \"Green\" \"Black\" \"Purple\" \"Pink\" \"Cyan\"" && say("nearGroup",5)=="\"Purple\"");
            Expect("What the blade follows",say("gradeMode",0)=="\"free\"" && say("gradeMode",1)=="\"sticks\"" && say("gradeMode",2)=="\"level\""); Expect("Cut and fill",say("gradeDiff",.12)=="0.12" && say("gradeDiff",-.08)=="-0.08");
            string grade="more1\t7\ngradeMode\t1.000\ngradeGroup\t5.000\ngradeDiff\t-0.080\nsecret\t1.000\nend\t7\n"; File.WriteAllText(data,frame.Replace("end\t7","vehicle\tdozer\nend\t7").PadRight(4608)+grade.PadRight(1536));
            var values=(Dictionary<string,double>)reader.ReturnType.GetField("Values").GetValue(reader.Invoke(null,new object[]{data}));
            Expect("Grade readings arrive",values["gradeMode"]==1 && values["gradeGroup"]==5 && values["gradeDiff"]==-.08 && !values.ContainsKey("secret"));
            File.WriteAllText(data,frame.Replace("end\t7","end\t8"));
            Expect("Torn frame",reader.Invoke(null,new object[]{data})==null);
        }
    }
}
