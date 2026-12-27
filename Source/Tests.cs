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
        static byte[] Model(string json) {
            var bytes=Check.Utf8.GetBytes(json.PadRight((json.Length+3)/4*4));
            using(var ms=new MemoryStream())
            using(var w=new BinaryWriter(ms)) {
                w.Write(0x46546c67); w.Write(2); w.Write(20+bytes.Length);
                w.Write(bytes.Length); w.Write(0x4e4f534a); w.Write(bytes);
                return ms.ToArray();
            }
        }
        static byte[] VariantArchive(byte[] source,string which) {
            using(var input=new MemoryStream(source,false))
            using(var from=new ZipArchive(input,ZipArchiveMode.Read))
            using(var output=new MemoryStream()) {
                using(var to=new ZipArchive(output,ZipArchiveMode.Create,true)) {
                    bool changed=false;
                    foreach(var e in from.Entries) {
                        if(which=="missing" && e.FullName.EndsWith(".ctex"))continue;
                        var dest=to.CreateEntry(e.FullName,CompressionLevel.Fastest);
                        using(var dst=dest.Open())using(var src=e.Open()) {
                            if(!changed && which=="content" && e.FullName.EndsWith(".import")){
                                int first=src.ReadByte();dst.WriteByte((byte)(first^1));changed=true;
                            }
                            src.CopyTo(dst);
                            if(!changed && which=="length" && e.FullName.EndsWith(".import")){dst.WriteByte(0);changed=true;}
                        }
                    }
                    if(which=="script")to.CreateEntry("assets/mods/ndiv_a97/not-an-asset.gd");
                    if(which=="path")to.CreateEntry("../unexpected.txt");
                    if(which=="global")to.CreateEntry("project.binary");
                }
                return output.ToArray();
            }
        }
        static void Permanent(string run) {
            var producer=Profile(run,"KeepHost","\"keep_addon\",\"keep_core\"");
            string addon=Add(producer,"keep_addon","2","Addon");
            Write(addon,"mod.json","{\"id\":\"keep_addon\",\"name\":\"Addon\",\"version\":\"2\",\"game_version\":\"0.7.13\",\"requires\":[\"keep_core\"]}");
            Add(producer,"keep_core","1","Core");
            var package=Blob(producer.Host(false,true));
            var receiver=Profile(run,"KeepGuest","\"my_other_mod\"");
            var before=File.ReadAllText(receiver.Settings);
            Plan received=Import(package,receiver);
            var staged=Bridge.StageLive(receiver,received,new string[0],Path.Combine(run,"keep"));
            Test(staged!=null && staged.Length==2,"live downloads were staged outside the startup directory");
            Keep.SaveDownloads(receiver,received);
            var listed=Keep.Downloads(receiver);
            Test(listed.Length==2 && listed.Single(x=>x.id=="keep_addon").requires.SequenceEqual(new[]{"keep_core"})
                && !Directory.EnumerateFileSystemEntries(receiver.Dir).Any() && File.ReadAllText(receiver.Settings)==before,
                "download cache is not installed, enabled, or applied to the settings");
            string addonDigest=received.needed.Single(x=>x.id=="keep_addon").digest;
            string coreDigest=received.needed.Single(x=>x.id=="keep_core").digest;
            string nativeStore=Child(run,"NativeKeepStore");
            var native=KeepBridge.Prepare(receiver,new KeepBridge.Request{mode="manager",folder=nativeStore,selected=new[]{addonDigest}});
            Test(native.Preview.mods.Length==2 && native.Preview.mods.Single(x=>x.id=="keep_core").dependency &&
                native.Preview.mods.Single(x=>x.id=="keep_addon").digest==addonDigest,
                "native review binding displays selected digests and automatically resolved dependency");
            Test(Directory.GetFiles(nativeStore).Length==0,"native review is read-only");
            string prefix=Path.Combine(run,"keep-decision");
            Check.WriteNew(prefix+".allow",new byte[]{49});
            Check.WriteNew(prefix+".cancel",new byte[]{49});
            Test(!KeepBridge.AwaitDecision(prefix,()=>true,20),"native cancel wins even if approval flag exists");
            File.Delete(prefix+".cancel");
            Test(!KeepBridge.AwaitDecision(prefix,()=>false,20),"closed game without observed approval never confirms");
            Test(KeepBridge.AwaitDecision(prefix,()=>true,20),"live native explicit approval accepted");
            File.Delete(prefix+".allow");
            Test(!KeepBridge.AwaitDecision(prefix,()=>true,20),"native decision expires without approval");
            Reject(()=>KeepBridge.Prepare(receiver,new KeepBridge.Request{mode="game",folder=nativeStore,selected=new[]{addonDigest}}),
                "native game destination cannot be overridden");
            Reject(()=>KeepBridge.Prepare(receiver,new KeepBridge.Request{mode="export",folder="relative",selected=new[]{addonDigest}}),
                "native external destination must be absolute");
            var queued=KeepBridge.Prepare(receiver,new KeepBridge.Request{mode="game",selected=new[]{addonDigest}});
            Reject(()=>KeepBridge.Complete(receiver,queued,false),"native permanent install requires acknowledged actual exit");
            Test(Directory.GetFiles(receiver.Dir).Length==0,"native deferred install touches nothing while game open");
            Test(KeepBridge.Complete(receiver,native,false).written==2,"authorized native manager save works without game closure");
            var nativeExport=Child(run,"NativeExport");
            var exported=KeepBridge.Prepare(receiver,new KeepBridge.Request{mode="export",folder=nativeExport,selected=new[]{addonDigest}});
            Test(KeepBridge.Complete(receiver,exported,false).written==2,"authorized native export includes original dependency");
            string store=Child(run,"CommunityStore");
            string managerProfile=Path.Combine(run,"profiles.json");
            Write(run,"profiles.json","{\"current\":\"my-profile\",\"my-profile\":[\"keep_existing\"]}");
            var managerBefore=File.ReadAllText(managerProfile);
            var closure=Keep.Resolve(receiver,store,Keep.Mode.Manager,new[]{addonDigest});
            Test(closure.OrderBy(x=>x).SequenceEqual(new[]{addonDigest,coreDigest}.OrderBy(x=>x)),"include missing cached dependencies in final review");
            Reject(()=>Keep.Install(receiver,store,Keep.Mode.Manager,new[]{addonDigest}),"an unconfirmed dependency is not installed");
            var saved=Keep.Install(receiver,store,Keep.Mode.Manager,closure);
            Test(saved.written==2 && File.Exists(Path.Combine(store,"keep_addon.zip")) && File.Exists(Path.Combine(store,"keep_core.zip"))
                && File.ReadAllText(managerProfile)==managerBefore && File.ReadAllText(receiver.Settings)==before,
                "manager gets regular ZIPs; profiles and load order are not touched");
            using(var z=ZipArchiveRead(Path.Combine(store,"keep_addon.zip"))) {
                using(var ms=new MemoryStream()) {
                    using(var rootManifest=z.GetEntry("mod.json").Open()) rootManifest.CopyTo(ms);
                    Test(Check.Utf8.GetString(ms.ToArray()).Contains("\"requires\":[\"keep_core\"]"),"root community manifest preserved verbatim");
                }
            }
            Test(Keep.Install(receiver,store,Keep.Mode.Manager,closure).existing==2,"identical install is deduplicated");
            var export=Child(run,"WingSyncExport");
            Test(Keep.Install(receiver,export,Keep.Mode.Export,Keep.Resolve(receiver,export,Keep.Mode.Export,new[]{addonDigest})).written==2,
                "drag-and-drop export includes verified originals and dependencies");
            var conflict=Child(run,"Conflict");
            var conflictZip=Path.Combine(conflict,"keep_addon.zip");
            Check.WriteNew(conflictZip,new byte[]{1,2,3});
            Reject(()=>Keep.Install(receiver,conflict,Keep.Mode.Manager,closure),"filename collision is not overwritten");
            Test(Directory.GetFiles(conflict).Length==1 && File.ReadAllBytes(conflictZip).SequenceEqual(new byte[]{1,2,3}),"no partial install after preflight conflict");
            var conflictGame=Profile(run,"VersionCollision","\"keep_addon\"");
            Add(conflictGame,"keep_addon","1","UnrelatedDisplayName");
            Reject(()=>Keep.Install(receiver,conflictGame.Dir,Keep.Mode.Manager,closure),"same manifest ID under different name is not overwritten");
            var failed=Child(run,"KeepFailed");
            Reject(()=>Keep.Install(receiver,failed,Keep.Mode.Manager,closure,path=>{
                if(path.EndsWith("keep_core.zip",StringComparison.Ordinal)) throw new IOException("Synthetic failure during second publish.");
            }),"publish failure rolls back new files");
            Test(!Directory.EnumerateFileSystemEntries(failed).Any(),"rollback leaves no ZIPs or partial files");
            var cache=Path.Combine(receiver.State,coreDigest+".cache");
            byte[] originalCache=File.ReadAllBytes(cache);
            File.WriteAllBytes(cache,File.ReadAllBytes(Path.Combine(store,"keep_addon.zip")));
            Reject(()=>Keep.Install(receiver,Child(run,"KeepTampered"),Keep.Mode.Manager,closure),"modified download cache is revalidated");
            File.WriteAllBytes(cache,originalCache);
            Test(Keep.Install(receiver,receiver.Dir,Keep.Mode.Game,closure).written==2 && File.ReadAllText(receiver.Settings)==before,
                "permanent native files installed disabled without editing player settings");
            var changedHost=Profile(run,"ChangedKeepHost","\"keep_addon\"");
            Add(changedHost,"keep_addon","3","ChangedAddon");
            var next=Import(Blob(changedHost.Host(false,true)),receiver);
            var permanent=File.ReadAllBytes(Path.Combine(receiver.Dir,"keep_addon.zip"));
            receiver.Apply(next);
            Reject(()=>Keep.Install(receiver,receiver.Dir,Keep.Mode.Game,closure),"temporary setup blocks concurrent permanent game install");
            receiver.Restore();
            Test(File.ReadAllBytes(Path.Combine(receiver.Dir,"keep_addon.zip")).SequenceEqual(permanent) &&
                File.Exists(Path.Combine(receiver.Dir,"keep_core.zip")) && File.ReadAllText(receiver.Settings)==before,
                "temporary session restores permanent mod and player settings without deleting it");
        }
        static void LobbySwitch(string run) {
            var a=Profile(run,"SwitchHostA","\"kept\",\"old_layer\"");
            Add(a,"kept","1","PermanentPack");
            Add(a,"old_layer","1","LayerA");
            var guest=Profile(run,"SwitchGuest","");
            var first=Import(Blob(a.Host(false,true)),guest);
            Keep.SaveDownloads(guest,first);
            var keep=first.needed.Select(x=>x.digest).ToArray();
            Keep.Install(guest,guest.Dir,Keep.Mode.Game,keep);
            var originalSelection=new Selection{enabled=new[]{"kept","old_layer"},order=new[]{"old_layer","kept"}};
            new Config(guest.Settings).Save(originalSelection);
            string permanent=Path.Combine(guest.Dir,"kept.zip"),oldLayer=Path.Combine(guest.Dir,"old_layer.zip");
            byte[] originalPermanent=File.ReadAllBytes(permanent),originalLayer=File.ReadAllBytes(oldLayer);
            string before=File.ReadAllText(guest.Settings);
            var b=Profile(run,"SwitchHostB","\"kept\",\"new_layer\"");
            Add(b,"kept","2","HostVersion");
            Add(b,"new_layer","1","LayerB");
            // TSF packs are multiplayer-relevant even if they contain no data/ JSON.
            var tsfGuest=Profile(run,"SwitchTsfGuest","\"keep_machine\"");
            var machine=Child(tsfGuest.Dir,"Machine");
            Write(machine,"mod.json","{\"id\":\"keep_machine\",\"version\":\"1\",\"name\":\"Keep machine\",\"game_version\":\"0.7.13\"}");
            Write(Child(Child(machine,"tsf"),"keep_machine"),"tsf.json","{\"id\":\"keep_machine\"}");
            var bare=tsfGuest.Compare(new Catalog{mods=new Item[0]});
            Test(bare.startup.SequenceEqual(new[]{"keep_machine"}) && bare.journal.after.Active.Length==0 && bare.details.Any(x=>x.Contains("Temporarily disable")&&x.Contains("keep_machine")),"unwanted installed TSF is disabled rather than retained as cosmetics");
            var hostB=b.Host(false,true);
            var listener=new TcpListener(IPAddress.Loopback,0); listener.Start();
            using(var end=new System.Threading.ManualResetEventSlim()) {
                var server=Task.Run(()=>Transfer.Serve(hostB,listener,()=>!end.IsSet));
                try {
                    int port=((IPEndPoint)listener.LocalEndpoint).Port;
                    bool declined=false;
                    try {Transfer.Fetch("127.0.0.1",port,guest,p=>{
                        Test(p.details.Any(x=>x.Contains("replace local v1")) && p.details.Any(x=>x.Contains("Temporarily disable")&&x.Contains("old_layer")),
                            "B review identifies same-ID permanent replacement and conflicting old-layer disable");
                        throw new OperationCanceledException();
                    });}catch(OperationCanceledException){declined=true;}
                    Test(declined && File.ReadAllBytes(permanent).SequenceEqual(originalPermanent) && File.ReadAllBytes(oldLayer).SequenceEqual(originalLayer)
                        && File.ReadAllText(guest.Settings)==before && !guest.Pending,"cancel B leaves permanent ZIP bytes and custom order exactly untouched");
                    var verified=Transfer.Fetch("127.0.0.1",port,guest,p=>{});
                    guest.Apply(verified);
                    Test(guest.Pending && new Config(guest.Settings).Current.Active.SequenceEqual(new[]{"kept","new_layer"}) && !File.Exists(permanent)
                        && Mods.Scan(guest.Dir)["kept"].version=="2","approved B uses only B active order, temporary replacement");
                    // B must not prepare another catalog until the previous journal is restored.
                    Reject(()=>guest.Compare(a.Host(false,true)),"active B journal blocks next host compare");
                    var key=verified.journal.key;
                    var switchMethod=typeof(Bridge).GetMethod("ConsumeSwitchRequest",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
                    Test(switchMethod!=null,"restore-restart worker owns a journal-key-bound decision");
                    string marker=Path.Combine(guest.State,"wing-"+key+".restore");
                    var wrong=Guid.NewGuid().ToString("N");
                    Check.WriteNew(Path.Combine(guest.State,"wing-"+wrong+".restore"),new byte[]{49});
                    Test(!(bool)switchMethod.Invoke(null,new object[]{guest,key}),"unrelated marker cannot relaunch the current session");
                    Check.WriteNew(marker,new byte[]{48});
                    Test(!(bool)switchMethod.Invoke(null,new object[]{guest,key}),"invalid restore marker does not authorize relaunch");
                    File.Delete(marker);
                    Check.WriteNew(marker,new byte[]{49});
                    Test((bool)switchMethod.Invoke(null,new object[]{guest,key}) && !File.Exists(marker),"only exact one-time approved marker consumed");
                    Test(!(bool)switchMethod.Invoke(null,new object[]{guest,key}),"recovery marker cannot be replayed");
                    guest.Restore();
                    Test(!guest.Pending && File.ReadAllBytes(permanent).SequenceEqual(originalPermanent) && File.ReadAllBytes(oldLayer).SequenceEqual(originalLayer)
                        && File.ReadAllText(guest.Settings)==before,"restore returns exact permanent ZIPs and original order before next room");
                    var reused=Transfer.Fetch("127.0.0.1",port,guest,p=>Test(p.needed.Count==0&&p.details.Any(x=>x.Contains("Use cache")),"B reviewed anew with verified cache reuse"));
                    Test(reused!=null,"repeated B never silently bypasses review");
                    var match=guest.Compare(new Catalog{mods=new[]{a.Host(false,true).mods[1],a.Host(false,true).mods[0]}});
                    Test(match.Matches,"original A matching selection retained after restore");
                    var missing=b.Host(false,false);
                    var blocked=guest.Compare(missing,true);
                    Test(blocked.blocked && blocked.details.Any(x=>x.Contains("Missing local copy")),"B local-only mismatched permanent mod fails safe");
                } finally {end.Set();server.Wait(10000);}
            }
        }      static ZipArchive ZipArchiveRead(string path) {return new ZipArchive(File.OpenRead(path),ZipArchiveMode.Read);}
        static int Main(string[] args) {
            if(args.Length<1) return 2;
            string root=AppDomain.CurrentDomain.BaseDirectory;
            if(args[0]=="lobby-switch-loop") {
                // Two synthetic hosts on local-only addresses; no external listener.
                var fixture=Child(root,"SwitchLoop-"+Guid.NewGuid().ToString("N"));
                var a=Profile(fixture,"HostA","\"local_layer\"");
                var b=Profile(fixture,"HostB","\"local_layer\"");
                foreach(var syntheticHost in new[]{a,b}) {
                    string ver=syntheticHost==a?"2":"3";
                    string mod=Add(syntheticHost,"local_layer",ver,"Host"+ver);
                    Write(mod,"mod.json","{\"id\":\"local_layer\",\"version\":\""+ver+"\",\"name\":\"Host"+ver+"\",\"game_version\":\"0.7.13\"}");
                }
                var l1=new TcpListener(IPAddress.Loopback,Transfer.Port);
                var l2=new TcpListener(IPAddress.Parse("127.0.0.2"),Transfer.Port);
                l1.Start();l2.Start();
                Console.WriteLine("SWITCH LOOP READY");
                var deadline=DateTime.UtcNow.AddMinutes(3);
                Func<bool> active=()=>DateTime.UtcNow<deadline && !File.Exists(Path.Combine(root,"end.switch.loop"));
                var one=Task.Run(()=>Transfer.Serve(a.Host(false,true),l1,active));
                var two=Task.Run(()=>Transfer.Serve(b.Host(false,true),l2,active));
                Task.WaitAll(one,two);
                return 0;
            }
            if(args[0]=="official-loop" || args[0]=="asset-census" || args[0]=="asset-loop" || args[0]=="asset-restore") {
                if(args[0]=="asset-restore"){
                    var restored=new Session(args[1],args[2]); restored.Restore();
                    Test(!restored.Pending && new Config(args[2]).Current.Active.Length==0 && Mods.Scan(restored.Dir).Count==0,"restored empty pretest guest");
                    return 0;
                }
                var list=new System.Collections.Generic.List<Item>();
                foreach(string file in Directory.GetFiles(args[1],"ndiv_*.zip").OrderBy(i=>i)) {
                    long allowance=Check.MaxExpanded;
                    var item=Mods.Local(file,true,true,ref allowance);
                    Console.WriteLine((item.data||item.tsf ? (item.CanSend?"SEND ":"LOCAL "):"EXCLUDED ")+item.id);
                    if(item.data||item.tsf)list.Add(item);
                }
                Console.WriteLine("TOTAL relevant="+list.Count+" send="+list.Count(x=>x.CanSend)+" local="+list.Count(x=>!x.CanSend));
                if(args[0]=="asset-census")return 0;
                if(args[0]=="official-loop"){
                    var demo=Profile(Child(root,"OfficialTest-"+Guid.NewGuid().ToString("N")),"Guest","");
                    var original416=File.ReadAllText(demo.Settings);
                    Test(list.Count==62 && list.Count(x=>x.CanSend)==49,"official 4.1.6 census: 49 send, 13 manual, 1 nonrelevant");
                    var catalog416=new Catalog{mods=list.ToArray()};
                    Reject(()=>demo.Review(Check.Encode(catalog416),p=>{}),"fresh official guest is blocked on missing manual assets");
                    foreach(var item in list.Where(x=>!x.CanSend)) File.Copy(item.PathOnDisk,Path.Combine(demo.Dir,item.id+".zip"));
                    var server416=new TcpListener(IPAddress.Loopback,0); server416.Start();
                    using(var done416=new System.Threading.ManualResetEventSlim()){
                        var job416=Task.Run(()=>Transfer.Serve(catalog416,server416,()=>!done416.IsSet));
                        try{
                            var received416=Transfer.Fetch("127.0.0.1",((IPEndPoint)server416.LocalEndpoint).Port,demo,p=>{});
                            Test(received416.needed.Count==49 && received416.needed.All(x=>x.Payload!=null && x.Payload.Length>0),"official 49 sent after other 13 already match locally");
                            demo.Apply(received416);
                            Test(Mods.Scan(demo.Dir).Count==62,"official selected archives staged offline; game not launched");
                            demo.Restore();
                            Test(Mods.Scan(demo.Dir).Count==13 && File.ReadAllText(demo.Settings)==original416,"official rollback preserves 13 pre-installed archives");
                        }finally{done416.Set(); job416.Wait(10000);}
                    }
                    return 0;
                }
                // Explicit fixture root/settings only. Never run this against a player's game or profile.
                var session=new Session(args[2],args[3]);
                Test(Mods.Scan(session.Dir).Count==0 && new Config(args[3]).Current.Active.Length==0,"fresh isolated guest required");
                var catalog=new Catalog{mods=list.ToArray()};
                var listen=new TcpListener(IPAddress.Loopback,0);
                listen.Start();
                int assetPort=((IPEndPoint)listen.LocalEndpoint).Port;
                using(var done=new System.Threading.ManualResetEventSlim(false)) {
                    var server=Task.Run(()=>Transfer.Serve(catalog,listen,()=>!done.IsSet));
                    try {
                        var assetPlan=Transfer.Fetch("127.0.0.1",assetPort,session,p=>{});
                        Test(assetPlan!=null && assetPlan.needed.Count==list.Count && assetPlan.needed.All(x=>x.Payload!=null),"all selected archive bytes received and independently verified over loopback");
                        Test(Bridge.StageLive(session,assetPlan,new string[0],Path.Combine(args[2],"staged"))==null,"whole set requires real restart");
                        session.Apply(assetPlan);
                        Test(Mods.Scan(session.Dir).Count==list.Count && new Config(args[3]).Current.Active.Length==list.Count,"all packages installed in disposable game root");
                    } finally {done.Set();server.Wait(10000);}
                }
                return 0;
            }
            if(args[0]=="assets") {
                string[] ids="a10c a97 a97m2b amws120 armory gws9 j11ac j36ac j36l jf120 mk57 oth1200 racks rail99 t94p3 type82 yf23ac".Split(' ');
                long room=Check.MaxExpanded;
                var vetted=ids.Select(i=>Mods.Local(Path.Combine(args[1],"ndiv_"+i+".zip"),true,true,ref room)).ToArray();
                Test(vetted.All(x=>x.CanSend && x.Payload!=null && x.size>0 && x.restart),"all 17 vetted packages transferable, restart-only");
                var testRoot=Child(root,"AssetTest-"+Guid.NewGuid().ToString("N"));
                var refItem=vetted.Single(x=>x.id=="ndiv_a97");
                foreach(string kind in new[]{"content","length","missing","script","path","global"}) {
                    string variant=Path.Combine(testRoot,"test-"+kind+".zip");
                    byte[] alteredArchive=VariantArchive(refItem.Payload,kind);
                    File.WriteAllBytes(variant,alteredArchive);
                    long left=Check.MaxExpanded;
                    if(kind=="path")Reject(()=>Mods.Local(variant,true,true,ref left),"host rejects unsafe archive names");
                    else Test(!Mods.Local(variant,true,true,ref left).CanSend,"host does not serve changed resource package: "+kind);
                    long receive=Check.MaxExpanded;
                    Reject(()=>Mods.Verified(refItem,alteredArchive,ref receive),"receiver rejects unapproved build: "+kind);
                }
                var guestSession=Profile(testRoot,"Guest","");
                var catalog=new Catalog{mods=vetted};
                var planV=Import(Blob(catalog),guestSession);
                Test(planV.needed.Count==17 && Bridge.StageLive(guestSession,planV,new string[0],Path.Combine(testRoot,"stage"))==null,"verified 17-package plan refuses live mount");
                guestSession.Apply(planV);
                Test(new Config(guestSession.Settings).Current.Active.Length==17,"all 17 activated in isolated guest");
                guestSession.Restore();
                Test(!guestSession.Pending && new Config(guestSession.Settings).Current.Active.Length==0,"17-package rollback restores guest");
                Console.WriteLine("COMPLETE "+count);
                return 0;
            }
            if(args[0]=="loop-progress") {
                var fixture=Profile(root,"ProgressFixture"+Guid.NewGuid().ToString("N"),"\"progress_demo\"");
                string folder=Add(fixture,"progress_demo","1","Transfer UI fixture");
                File.Delete(Path.Combine(folder,"data","test.json"));
                string missions=Child(Child(Path.Combine(folder,"data"),"custom_missions"),"progress_demo");
                byte[] progressEntropy=new byte[4*1024*1024];
                new Random(706).NextBytes(progressEntropy);
                Write(missions,"progress_payload.json","{\"test\":\""+Convert.ToBase64String(progressEntropy)+"\"}");
                for(int i=0;i<600;i++) Write(missions,"progress_"+i+".json","{}");
                var progressCatalog=fixture.Host(false,true);
                var header=Check.Encode(progressCatalog);
                var progressListener=new TcpListener(IPAddress.Loopback,Transfer.Port);
                progressListener.Start();
                Console.WriteLine("LOOP READY "+progressCatalog.mods[0].size);
                try {
                    for(int i=0;i<2;i++) {
                        if(i==1 && args.Length>1 && args[1]=="cancel") {
                            var cancelWatch=System.Diagnostics.Stopwatch.StartNew();
                            while(cancelWatch.Elapsed.TotalSeconds<5 && !progressListener.Pending()) System.Threading.Thread.Sleep(50);
                            Test(!progressListener.Pending(),"UI cancel never requests payload bytes");
                            break;
                        }
                        using(var socket=progressListener.AcceptTcpClient())
                        using(var stream=socket.GetStream()) {
                            socket.ReceiveTimeout=10000;
                            var hello=Check.Read(stream,Check.Utf8.GetByteCount("NDIV-MODS-ASK-2\n"),32);
                            if(Check.Utf8.GetString(hello)!="NDIV-MODS-ASK-2\n") return 2;
                            stream.Write(BitConverter.GetBytes(header.Length),0,4);
                            stream.Write(header,0,header.Length);
                            if(i==0) continue;
                            if(stream.ReadByte()!=1) return 2;
                            byte[] body=progressCatalog.mods[0].Payload;
                            int end=args.Length>1 && args[1]=="broken"?body.Length/3:body.Length;
                            for(int j=0;j<end;j+=65536) {
                                stream.Write(body,j,Math.Min(65536,end-j));
                                System.Threading.Thread.Sleep(55);
                            }
                        }
                    }
                } finally {progressListener.Stop();}
                Console.WriteLine("LOOP COMPLETE");
                return 0;
            }
            if(args[0]=="loop" || args[0]=="loop-tsf" || args[0]=="loop-model") {
                var example=Example(args[1]);
                var fixture=Profile(root,"Local"+Guid.NewGuid().ToString("N"),"\"wing_test\"");
                var folder=Child(fixture.Dir,"Synthetic");
                Write(folder,"mod.json","{\"id\":\"wing_test\",\"name\":\"Wing Sample\",\"version\":\"1.0\",\"game_version\":\"0.7\"}");
                if(args[0]!="loop-model") Write(Child(Child(Child(folder,"data"),"equipment"),"shields"),"wing_sample.json",
                    "{\"name\":\"WING TEST\",\"model\":\"res://assets/tsf/k89/k89_shield_tex.glb\",\"albedo\":\"res://assets/tsf/k89/k89_shield_albedo.png\",\"style\":\"plates\",\"plates\":4,\"about\":\"Local validation fixture\"}");
                if(args[0]!="loop") {
                    var tsfDir=Child(Child(folder,"tsf"),"wing_model");
                    Write(tsfDir,"tsf.json","{\"id\":\"wing_model\",\"name\":\"Wing Test Model\",\"base\":\"f4\",\"model\":\"res://tsf/wing_model/wing_model.glb\"}");
                    File.WriteAllBytes(Path.Combine(tsfDir,"wing_model.glb"),Model("{\"asset\":{\"version\":\"2.0\"},\"scene\":0,\"scenes\":[{\"nodes\":[0]}],\"nodes\":[{\"name\":\"JOINT_hips\"}]}"));
                }
                example.mods=example.mods.Concat(fixture.Host(false,true).mods).ToArray();
                var local=new TcpListener(IPAddress.Loopback,Transfer.Port);
                local.Start();
                Console.WriteLine("LOOP READY");
                Transfer.Serve(example,local,()=>!File.Exists(Path.Combine(root,"end.loop")));
                return 0;
            }
            string run=Child(root,"test-"+Guid.NewGuid().ToString("N"));
            if(args[0]=="lobby-switch") {LobbySwitch(run); Console.WriteLine("COMPLETE "+count); return 0;}
            if(args[0]=="keep") {Permanent(run); Console.WriteLine(count+" permanent-install checks passed"); return 0;}
            string isolated=Child(run,"Portable setup");
            var plugin=Child(isolated,"ModSync");
            foreach(string name in new[]{"WingSync.gd","LiveMods.gd","KeepUI.gd","NDIV-ModSync.exe"}) Write(plugin,name,"fixture");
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
            var compatible=Profile(run,"Version0713","\"native\"");
            var native=Add(compatible,"native","1","Native");
            Write(native,"mod.json","{\"id\":\"native\",\"version\":\"1\",\"name\":\"Native\",\"game_version\":\"0.7.13\"}");
            Test(compatible.Host(false,true).game=="0.7.13","manifest and data mod target 0.7.13");
            Write(native,"mod.json","{\"id\":\"native\",\"version\":\"1\",\"name\":\"Native\",\"game_version\":\"0.7.9\"}");
            Reject(()=>compatible.Host(false,true),"older exact patch version blocked");
            Write(native,"mod.json","{\"id\":\"native\",\"version\":\"1\",\"name\":\"Native\",\"game_version\":\"0.7.12\"}");
            Reject(()=>compatible.Host(false,true),"0.7.12 exact-patch mod cannot be silently relabeled");
            Test(new Catalog{mods=new Item[0]}.game=="0.7.13","catalog defaults to 0.7.13");
            Reject(()=>new Catalog{game="0.7.9",mods=new Item[0]}.Validate(),"cross-version manifest blocked");
            Reject(()=>new Catalog{game="0.7.12",mods=new Item[0]}.Validate(),"0.7.12 peer rejected by 0.7.13 catalog version guard");
            string oldAppData=Environment.GetEnvironmentVariable("APPDATA");
            try {
                string profile=Child(run,"IsolatedAppData");
                Environment.SetEnvironmentVariable("APPDATA",profile);
                Test(Bridge.Settings==Path.Combine(profile,@"Godot\app_userdata\NDIV\settings.cfg"),"respect explicit isolated profile path");
            } finally { Environment.SetEnvironmentVariable("APPDATA",oldAppData); }
            var allowable=new Catalog{mods=Enumerable.Range(0,Check.MaxCount).Select(i=>new Item{id="pkg"+i,
                size=0,version="1",digest=new string('a',64),data=true}).ToArray()};
            allowable.Validate();
            Test(allowable.mods.Length==128,"maximum approved catalog count accepted");
            var tooMany=new Catalog{mods=allowable.mods.Concat(new[]{new Item{id="extra",size=0,version="1",digest=new string('a',64),data=true}}).ToArray()};
            Reject(()=>tooMany.Validate(),"catalog count over limit rejected");
            allowable.mods[0].size=Check.MaxPack;
            allowable.Validate();
            allowable.mods[1].size=1;
            Reject(()=>allowable.Validate(),"combined compressed budget still enforced");
            using(var zipTest=new MemoryStream()) {
                using(var z=new ZipArchive(zipTest,ZipArchiveMode.Create,true)) {
                    using(var entry=z.CreateEntry("mod.json").Open()) {
                        byte[] manifest=Check.Utf8.GetBytes("{\"id\":\"entry_test\",\"version\":\"1\"}");
                        entry.Write(manifest,0,manifest.Length);
                    }
                    for(int i=0;i<8192;i++) z.CreateEntry("data/entry"+i+".json");
                }
                long expanded=Check.MaxExpanded;
                Reject(()=>Mods.Verified(new Item{id="entry_test"},zipTest.ToArray(),ref expanded),"ZIP entry budget still enforced");
            }
            var diagnosticType=typeof(Transfer).Assembly.GetType("WingSync.Diagnostics");
            Test(diagnosticType!=null,"support diagnostics are available");
            var diagnosticRoot=Child(run,"Diagnostics");
            var diagnostic=Activator.CreateInstance(diagnosticType,new object[]{diagnosticRoot});
            var diagnosticError=diagnosticType.GetMethod("Error",new[]{typeof(Exception)});
            var diagnosis=diagnosticType.GetMethod("RecordMod",new[]{typeof(Item)});
            // Exception text and paths must never be written to shareable support logs.
            diagnosticError.Invoke(diagnostic,new object[]{new EndOfStreamException("198.51.100.1:37655 password=secret C:\\Private\\Player")});
            var report=File.ReadAllText(Path.Combine(diagnosticRoot,"diagnostics.log"));
            Test(report.Contains("transfer_incomplete") && report.Contains("ndiv=0.7.13") && report.Contains("wing="+Check.WingVersion+" ")
                && !report.Contains("198.51.100.1") && !report.Contains("secret") && !report.Contains("Private"),
                "diagnostics records safe error codes without raw input");
            for(int i=0;i<1400;i++) diagnosis.Invoke(diagnostic,new object[]{new Item{id=new string('a',96),size=8192}});
            var supportFiles=Directory.GetFiles(diagnosticRoot,"*.log");
            Test(supportFiles.Length==2 && supportFiles.All(path=>new FileInfo(path).Length<=128*1024)
                && File.ReadAllText(Path.Combine(diagnosticRoot,"diagnostics.log")).Contains("event=package_verified"),
                "support logs rotate at 128 KiB and retain safe package details");
            var patchHost=Profile(run,"PatchHost","\"native_patch\"");
            var patchDir=Child(patchHost.Dir,"NativePatch");
            Write(patchDir,"mod.json","{\"id\":\"native_patch\",\"version\":\"1\",\"game_version\":\"0.7.13\"}");
            Write(Child(Child(Child(patchDir,"patches"),"native_patch"),"data"),"player_callsigns.json","{}");
            var patchCat=patchHost.Host(false,true);
            Test(patchCat.mods.Length==1 && patchCat.mods[0].size>0,"native namespaced JSON patch is transferable");
            var patchGuest=Profile(run,"PatchGuest","");
            var nativePatchPlan=Import(Blob(patchCat),patchGuest);
            Test(Bridge.StageLive(patchGuest,nativePatchPlan,new string[0],Path.Combine(run,"patch"))==null,"native patch requires restart");
            Write(Child(Child(Child(patchDir,"patches"),"other_mod"),"data"),"also.json","{}");
            Test(patchHost.Host(false,true).mods[0].size==0,"foreign patch namespace not transferred");
            var researchHost=Profile(run,"ResearchHost","\"research\"");
            var research=Add(researchHost,"research","1","Research");
            Write(Child(Child(research,"data"),"research"),"test.json","{}");
            var researchPlan=Import(Blob(researchHost.Host(false,true)),patchGuest);
            Test(Bridge.StageLive(patchGuest,researchPlan,new string[0],Path.Combine(run,"research"))==null,"native research tree requires restart");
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
            int port=((IPEndPoint)listener.LocalEndpoint).Port;
            bool canceled=false;
            try {
                Transfer.Fetch("127.0.0.1",port,guest,p=>{
                    Test(p.catalog.mods.All(x=>x.Payload==null) && p.details[0].Contains("B (bravo)")
                        && p.details[0].Contains("replace local v1") && p.details.Contains("Temporarily disable    MyMod (mine)  v1"),
                        "manifest preview contains replacements and disabled mods before payload");
                    throw new OperationCanceledException();
                });
            } catch(OperationCanceledException) {canceled=true;}
            Test(canceled && original==File.ReadAllText(guest.Settings) && !Directory.Exists(guest.State),"cancel leaves setup and cache untouched");
            var switched=new TcpListener(IPAddress.Loopback,0);
            switched.Start();
            var flip=Task.Run(()=>{
                foreach(var snapshot in new[]{cat,new Catalog{mods=cat.mods.Reverse().ToArray()}}) {
                    using(var peer=switched.AcceptTcpClient())
                    using(var stream=peer.GetStream()) {
                        peer.ReceiveTimeout=3000;
                        Check.Read(stream,Check.Utf8.GetByteCount("NDIV-MODS-ASK-2\n"),32);
                        var header=Check.Encode(snapshot);
                        stream.Write(BitConverter.GetBytes(header.Length),0,4);
                        stream.Write(header,0,header.Length);
                        if(stream.ReadByte()!=-1) throw new Exception("Unexpected payload request");
                    }
                }
            });
            Reject(()=>Transfer.Fetch("127.0.0.1",((IPEndPoint)switched.LocalEndpoint).Port,guest,p=>{}),"changed host list after approval rejected");
            Test(flip.Wait(5000),"no download request for changed host list");
            switched.Stop();
            var blocked=guest.Compare(host.Host(false,false),true);
            Test(blocked.blocked && blocked.details[0].Contains("Missing local"),"local-only blocker visible in preview");
            var got=Transfer.Fetch("127.0.0.1",port,guest,p=>Test(!p.blocked && p.needed.Count==2,"approve missing mods"));
            // Verify real bytes via the same callback used by the in-game worker, not elapsed-time estimates.
            var fetchProgress=typeof(Transfer).GetMethod("Fetch",new[]{typeof(string),typeof(int),typeof(Session),typeof(Action<Plan>),typeof(Action<string,long,long>)});
            Test(fetchProgress!=null,"loopback transfer has a byte progress callback");
            var updates=new System.Collections.Generic.List<Tuple<string,long,long>>();
            var largeHost=Profile(run,"ProgressHost","\"progress_mod\"");
            string payload=Add(largeHost,"progress_mod","1","Progress mod");
            // A seeded synthetic payload, plus many tiny files, exercises the real ZIP/loopback pipeline.
            byte[] entropy=new byte[512*1024];
            new Random(706).NextBytes(entropy);
            Write(Path.Combine(payload,"data"),"bulk.json","{\"data\":\""+Convert.ToBase64String(entropy)+"\"}");
            for(int i=0;i<600;i++) Write(Path.Combine(payload,"data"),"sample_"+i+".json","{}");
            var bulk=largeHost.Host(false,true);
            var bulkServer=new TcpListener(IPAddress.Loopback,0);
            bulkServer.Start();
            var stopBulk=new System.Threading.CancellationTokenSource();
            var bulkTask=Task.Run(()=>Transfer.Serve(bulk,bulkServer,()=>!stopBulk.IsCancellationRequested));
            try {
                var bulkGuest=Profile(run,"ProgressGuest","");
                bool approvedBeforeBytes=false;
                var done=(Plan)fetchProgress.Invoke(null,new object[]{"127.0.0.1",((IPEndPoint)bulkServer.LocalEndpoint).Port,bulkGuest,
                    new Action<Plan>(p=>approvedBeforeBytes=updates.Count==0),
                    new Action<string,long,long>((stage,received,total)=>updates.Add(Tuple.Create(stage,received,total)))});
                long expected=bulk.mods.Single().size;
                var samples=updates.Where(x=>x.Item1=="download").ToArray();
                Test(approvedBeforeBytes && samples.Length>=3 && samples[0].Item2==0 && samples.Last().Item2==expected
                    && samples.Any(x=>x.Item2>0 && x.Item2<expected)
                    && samples.All(x=>x.Item3==expected) && samples.Select(x=>x.Item2).SequenceEqual(samples.Select(x=>x.Item2).OrderBy(x=>x)),
                    "download progress is monotonic actual bytes after approval");
                Test(updates.Last().Item1=="verify" && updates.Last().Item2==expected && done.needed.Single().Payload.Length>0,
                    "verified 602-entry mod delivered through real loopback");
            } finally {stopBulk.Cancel();bulkTask.Wait(3000);stopBulk.Dispose();}
            stop=true;
            task.Wait(3000);
            Test(got.needed.Count==2,"real loopback transfer and verification");
            var mixed=Profile(run,"Mixed","\"bravo\", \"skin\", \"alpha\"");
            Add(mixed,"skin","1","Skin",false);
            Add(mixed,"bravo","3","B");
            Add(mixed,"alpha","2","New A");
            Test(mixed.Compare(cat).Matches,"unrelated cosmetics do not force a restart");
            Test(Bridge.StageLive(guest,got,new[]{"mine","bravo"},Path.Combine(run,"add"))==null,"startup mods cannot be removed live");
            var fresh=Profile(run,"Fresh","");
            var mech=Profile(run,"Model","\"wing_model\"");
            string model=Child(mech.Dir,"Test TSF");
            Write(model,"mod.json","{\"id\":\"wing_model\",\"version\":\"1\",\"name\":\"Test machine\"}");
            string tsf=Child(Child(model,"tsf"),"test_model");
            Write(tsf,"tsf.json","{\"id\":\"test_model\"}");
            string glb=Path.Combine(tsf,"test_model.glb");
            File.WriteAllBytes(glb,Model("{\"asset\":{\"version\":\"2.0\"},\"scenes\":[{}]}"));
            var machines=mech.Host(false,true);
            var addMachine=Import(Blob(machines),fresh);
            Test(machines.mods.Single().tsf && addMachine.needed.Single().title=="Test machine" &&
                Bridge.StageLive(fresh,addMachine,new string[0],Path.Combine(run,"vehicle"))==null,"TSF Builder package staged for restart");
            Bridge.LimitShare(machines,approved);
            Test(machines.mods.Length==0,"unapproved optional machines excluded");
            File.WriteAllBytes(glb,Model("{\"images\":[{\"uri\":\"external.png\"}]}"));
            Reject(()=>mech.Host(false,true),"external model textures rejected");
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
            Permanent(run);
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
