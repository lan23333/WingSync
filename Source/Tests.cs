using System;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;

namespace WingSync {
    internal static class Tests {
        static int count;
        static void Test(bool b,string title) { if(!b) throw new Exception("FAIL "+title); Console.WriteLine("PASS "+title);count++; }
        static void Reject(Action op,string title) {
            try {op();} catch(Exception ex) {Test(ex is IOException || ex is InvalidDataException,title);return;}
            throw new Exception("accepted invalid case: "+title);
        }
        static string Child(string dir,string name) {return Directory.CreateDirectory(Path.Combine(dir,name)).FullName;}
        static void Write(string d,string file,string text) {File.WriteAllText(Path.Combine(d,file),text,Check.Utf8);}
        static Session Profile(string root,string name,string ids) {
            string dir=Child(root,name);
            Child(dir,"mods");
            Write(dir,"settings.cfg","[video]\r\nfov=90\r\n\r\n[mods]\r\nenabled=["+ids+"]\r\norder=["+ids+"]\r\n\r\n[misc]\r\nui=1\r\n");
            return new Session(dir,Path.Combine(dir,"settings.cfg"));
        }
        static string Add(Session s,string id,string ver,string name,bool data=true) {
            string mod=Child(s.Dir,name);
            Write(mod,"mod.json","{\"id\":\""+id+"\",\"version\":\""+ver+"\",\"name\":\""+name+"\",\"game_version\":\"0.7\"}");
            Write(Child(mod,data?"data":"assets"),"test.json","{\"test\":"+ver+"}");
            return mod;
        }
        static byte[] Blob(Catalog cat) {
            using(var ms=new MemoryStream()) {Package.Write(ms,cat);return ms.ToArray();}
        }
        static Plan Import(byte[] blob,Session session) {
            using(var ms=new MemoryStream(blob)) return Package.Read(ms,session,s=>{},true);
        }
        static Catalog Example(string root) {
            long budget=Check.MaxExpanded;
            var it=Mods.Local(Path.Combine(root,@"mods\example_callsigns.zip"),true,true,ref budget);
            Test(it.size==0 && it.id=="example_callsigns","built-in content is never transferred");
            return new Catalog {mods=new[]{it}};
        }
        static int Main(string[] args) {
            if(args.Length<1) return 2;
            string root=AppDomain.CurrentDomain.BaseDirectory;
            if(args[0]=="loop") {
                var example=Example(args[1]);
                var fixture=Profile(root,"Local"+Guid.NewGuid().ToString("N"),"\"wing_test\"");
                var folder=Child(fixture.Dir,"Synthetic");
                Write(folder,"mod.json","{\"id\":\"wing_test\",\"name\":\"Wing Sample\",\"version\":\"1.0\",\"game_version\":\"0.7\"}");
                Write(Child(Child(Child(folder,"data"),"equipment"),"shields"),"wing_sample.json",
                    "{\"name\":\"WING TEST\",\"model\":\"res://assets/tsf/k89/k89_shield_tex.glb\",\"albedo\":\"res://assets/tsf/k89/k89_shield_albedo.png\",\"style\":\"plates\",\"plates\":4,\"about\":\"Local validation fixture\"}");
                example.mods=example.mods.Concat(fixture.Host(false,true).mods).ToArray();
                var local=new TcpListener(IPAddress.Loopback,Transfer.Port);
                local.Start();
                Console.WriteLine("LOOP READY");
                Transfer.Serve(example,local,()=>!File.Exists(Path.Combine(root,"end.loop")));
                return 0;
            }
            string run=Child(root,"test-"+Guid.NewGuid().ToString("N"));
            string isolated=Child(run,"Portable setup");
            var plugin=Child(isolated,"ModSync");
            foreach(string name in new[]{"WingSync.gd","LiveMods.gd","NDIV-ModSync.exe"}) Write(plugin,name,"fixture");
            // This test executable immediately returns without arguments. No game files required.
            File.Copy(typeof(Tests).Assembly.Location,Path.Combine(isolated,"NDIV.exe"));
            Test(Setup.Play(isolated)==0 && !File.Exists(Path.Combine(isolated,"override.cfg")),"portable launch leaves no override on a clean install");
            Write(isolated,"override.cfg","[rendering]\nmock=1\n");
            Test(Setup.Configure(isolated,true)==0 && Setup.Configure(isolated,true)==0,"repeat install on disk");
            Test(Setup.Configure(isolated,false)==0 && File.ReadAllText(Path.Combine(isolated,"override.cfg"))=="[rendering]\nmock=1\n","preserve prior renderer settings");
            foreach(string ini in new[]{"[a]\nx=1", "[a]\r\nx=1\r\n", "[autoload]\nOther=\"*other.gd\"\n[display]\ny=2\n"}) {
                string script="D:/game/ModSync/WingSync.gd";
                string result=Setup.Change(ini,script,true);
                Test(result==Setup.Change(result,script,true) && Setup.Change(result,script,false)==ini,"installer idempotence and removal");
            }
            var host=Profile(run,"Host","\"bravo\", \"alpha\", \"skin\"");
            var guest=Profile(run,"Guest","\"mine\", \"skin\", \"bravo\"");
            string alpha=Add(host,"alpha","2","New A");
            Add(host,"bravo","3","B");
            Add(host,"skin","1","Skin",false);
            Add(guest,"skin","1","Skin",false);
            Add(guest,"mine","1","MyMod");
            string older=Add(guest,"bravo","1","Old B");
            var cat=host.Host(false,true);
            Test(cat.mods.Length==2 && cat.mods[0].id=="bravo" && cat.mods[1].size>0,"active data in host order");
            var original=File.ReadAllText(guest.Settings);
            byte[] pack=Blob(cat);
            var plan=Import(pack,guest);
            Test(plan.needed.Count==2 && original==File.ReadAllText(guest.Settings),"preview does not write settings");
            Reject(()=>Import(pack.Take(pack.Length-1).ToArray(),guest),"incomplete data blocked");
            Reject(()=>Import(Blob(host.Host(false,false)),guest),"missing local-only mod blocked");
            Reject(()=>Import(Blob(host.Host(true,true)),guest),"automatic cosmetics rejected");
            var altered=host.Host(false,true);
            altered.mods[0].digest=new string('a',64);
            Reject(()=>Import(Blob(altered),guest),"content mismatch rejected");
            var dup=host.Host(false,true);
            dup.mods[1]=dup.mods[0];
            Reject(()=>Import(Blob(dup),guest),"duplicate mod id blocked");
            var scripted=host.Host(false,true);
            using(var ms=new MemoryStream()) {
                using(var z=new ZipArchive(ms,ZipArchiveMode.Create,true)) z.CreateEntry("../a.gd");
                long budget=Check.MaxExpanded;
                Reject(()=>Mods.Verified(scripted.mods[0],ms.ToArray(),ref budget),"path traversal blocked");
            }
            Write(alpha,"run.gd","test");
            Test(host.Host(false,true).mods[1].size==0,"unsupported files never shared");
            string url=Package.PinnedLink("https://example.org/test.ndivmods",new string('b',64));
            Test(url.Contains("#sha256="),"HTTPS link with hash");
            Reject(()=>Package.PinnedLink("http://example.org/",new string('b',64)),"HTTP blocked");
            string approved=Path.Combine(run,"share.txt");
            Write(run,"share.txt","bravo\n");
            var approvedCat=host.Host(false,true);
            Bridge.LimitShare(approvedCat,approved);
            Test(approvedCat.mods[0].size>0 && approvedCat.mods[1].size==0,"sharing limited by host IDs");
            var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start();
            bool stop=false;
            var task=Task.Run(()=>Transfer.Serve(cat,listener,()=>!stop));
            var got=Transfer.Fetch("127.0.0.1",((IPEndPoint)listener.LocalEndpoint).Port,guest);
            stop=true;
            task.Wait(3000);
            Test(got.needed.Count==2,"real loopback transfer and verification");
            Test(Bridge.StageLive(guest,got,new[]{"mine","bravo"},Path.Combine(run,"add"))==null,"startup mods cannot be removed live");
            var fresh=Profile(run,"Fresh","");
            var staged=Bridge.StageLive(fresh,Import(pack,fresh),new string[0],Path.Combine(run,"add"));
            Test(staged.Length==2 && File.Exists(Path.Combine(run,"add-1.zip")),"stage additions outside game folder");
            Test(Bridge.Ids("ids:bravo,alpha").SequenceEqual(new[]{"bravo","alpha"}),"preserve live host load order");
            guest.Apply(got);
            Test(!Directory.Exists(older) && guest.Pending && new Config(guest.Settings).Current.Active.SequenceEqual(new[]{"skin","bravo","alpha"}),"guest skin kept, order follows host");
            Test(Mods.Scan(guest.Dir)["bravo"].version=="3","same ID replaced temporarily");
            Reject(()=>guest.Apply(plan),"active session lock");
            File.WriteAllText(guest.Settings,File.ReadAllText(guest.Settings).Replace("fov=90","fov=72"),Check.Utf8);
            guest.Restore();
            Test(File.ReadAllText(guest.Settings)==original.Replace("fov=90","fov=72") && Directory.Exists(older)
                && Mods.Scan(guest.Dir)["bravo"].version=="1" && !guest.Pending,"restore originals and keep other settings");
            var again=Import(pack,guest);
            Test(again.needed.Count==0,"second join uses verified cache");
            guest.Apply(again);
            var now=new Config(guest.Settings);
            now.Save(new Selection{enabled=new string[0],order=new string[0]});
            Reject(()=>guest.Restore(),"manual mod changes protected");
            guest.Restore(true);
            Test(!guest.Pending && Directory.Exists(older),"explicit recovery after conflict");
            var empty=Profile(run,"empty","");
            Write(empty.Root,"settings.cfg","[video]\ntest=3\n");
            empty.Apply(Import(pack,empty));
            Test(new Config(empty.Settings).Current.Active.SequenceEqual(new[]{"bravo","alpha"}),"first run without mods section");
            empty.Restore();
            Test(new Config(empty.Settings).Current.Active.Length==0,"restore empty selection");
            Test(File.ReadAllText(empty.Settings)=="[video]\ntest=3\n","remove temporary mod section");
            Test(guest.State==Path.Combine(guest.Root,"ModSync","Data"),"cache and journal inside the mod folder");
            var vanilla=new Catalog {mods=new Item[0]};
            guest.Apply(Import(Blob(vanilla),guest));
            Test(new Config(guest.Settings).Current.Active.SequenceEqual(new[]{"skin"}),"vanilla host disables extra data only");
            guest.Restore();
            if(args.Length==2) Example(args[1]);
            Console.WriteLine("COMPLETE "+count);
            return 0;
        }
    }
}
