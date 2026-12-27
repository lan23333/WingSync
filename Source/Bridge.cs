using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.Serialization;
using System.Collections.Generic;

namespace WingSync {
    // The side channel serves a single immutable, explicitly approved public package.
    // It has no filename, upload, login, or remote command protocol.
    internal static class Transfer {
        public const int Port=17779;
        private static readonly byte[] Hello=Check.Utf8.GetBytes("NDIV-MODS-ASK-2\n");
        public static void Serve(Catalog cat,TcpListener listener,Func<bool> running) {
            cat.Validate();
            byte[] header=Check.Encode(cat);
            Check.That(header.Length<=128*1024,"Manifest too large.");
            var slots=new SemaphoreSlim(4);
            try {
                while(running()) {
                    if(!listener.Pending() || !slots.Wait(0)) {Thread.Sleep(90);continue;}
                    var client=listener.AcceptTcpClient();
                    Task.Run(()=>{
                        try {
                            using(client) {
                                client.ReceiveTimeout=4000; client.SendTimeout=10000;
                                using(var stream=client.GetStream()) {
                                    if(!Check.Read(stream,Hello.Length,Hello.Length).SequenceEqual(Hello)) return;
                                    byte[] len=BitConverter.GetBytes(header.Length);
                                    stream.Write(len,0,len.Length);
                                    stream.Write(header,0,header.Length);
                                    // A preview closes here. Only an approved second request selects files.
                                    var request=Check.Read(stream,cat.mods.Length,Check.MaxCount);
                                    for(int j=0;j<request.Length;j++) {
                                        if(request[j]==0) continue;
                                        byte[] blob=cat.mods[j].Payload;
                                        if(request[j]!=1 || blob==null || cat.mods[j].size!=blob.Length) return;
                                        for(int i=0;i<blob.Length && running();i+=65536)
                                            stream.Write(blob,i,Math.Min(65536,blob.Length-i));
                                    }
                                }
                            }
                        } catch(IOException) {} catch(SocketException) {} catch(ObjectDisposedException) {}
                        finally {slots.Release();}
                    });
                }
            } finally {listener.Stop();}
        }
        static byte[] Request(string host,int port,byte[] approved,Plan plan,Action<string,long,long> progress=null) {
            IPAddress addr;
            bool ip=IPAddress.TryParse(host,out addr);
            using(var client=new TcpClient(ip?addr.AddressFamily:AddressFamily.InterNetwork)) {
                try {
                    var connect=client.BeginConnect(host,port,null,null);
                    using(var handle=connect.AsyncWaitHandle) {
                        if(!handle.WaitOne(2300)) return null;
                        client.EndConnect(connect);
                    }
                } catch(SocketException) {return null;}
                client.ReceiveTimeout=12000;client.SendTimeout=4000;
                using(var stream=client.GetStream()) {
                    stream.Write(Hello,0,Hello.Length);
                    int size=BitConverter.ToInt32(Check.Read(stream,4,4),0);
                    var bytes=Check.Read(stream,size,128*1024);
                    if(approved==null) return bytes;
                    Check.That(bytes.SequenceEqual(approved),"Host mods changed. Review the list again.");
                    var request=plan.catalog.mods.Select(x=>(byte)(plan.needed.Contains(x)?1:0)).ToArray();
                    stream.Write(request,0,request.Length);
                    long budget=Check.MaxExpanded;
                    long received=0,total=plan.needed.Sum(x=>(long)x.size);
                    if(progress!=null) progress("download",0,total);
                    foreach(var item in plan.needed) {
                        byte[] payload=Check.Read(stream,item.size,Check.MaxPack,n=>{
                            received+=n;
                            if(progress!=null) progress("download",received,total);
                        });
                        if(progress!=null) progress("verify",received,total);
                        item.Payload=Mods.Verified(item,payload,ref budget);
                    }
                    return bytes;
                }
            }
        }
        public static Plan Fetch(string host,int port,Session session,Action<Plan> approve,Action<string,long,long> progress=null) {
            var header=Request(host,port,null,null);
            if(header==null) return null;
            var plan=session.Review(header,approve);
            if(plan.needed.Count>0)
                Check.That(Request(host,port,header,plan,progress)!=null,"Host disconnected. Sync canceled.");
            return plan;
        }
    }

    // Worker-local telemetry only; this does not change the network protocol. The reply file
    // remains the authority for success or failure. The game polls a tiny atomic snapshot.
    internal sealed class TransferProgress : IDisposable {
        [DataContract]
        internal sealed class Snapshot {
            [DataMember] public string stage;
            [DataMember] public long received,total;
            [DataMember] public double rate;
        }
        readonly string path;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Snapshot latest=new Snapshot();
        double published=-1000, sampled;
        long sampledBytes;
        string stage;
        public TransferProgress(string path) {this.path=path;}
        public void Update(string phase,long received,long total) {
            double now=clock.Elapsed.TotalSeconds;
            double elapsed=now-sampled;
            if(phase=="download" && elapsed>=0.2) {
                double current=(received-sampledBytes)/elapsed;
                latest.rate=latest.rate>0?0.65*latest.rate+0.35*current:current;
                sampled=now;sampledBytes=received;
            }
            latest.stage=phase;latest.received=received;latest.total=total;
            if(stage==phase && now-published<0.2) return;
            string part=path+".writing";
            try {
                Check.WriteNew(part,Check.Encode(latest));
                try {
                    if(File.Exists(path)) File.Replace(part,path,null,true);
                    else File.Move(part,path);
                } finally {Delete(part);}
                published=now;stage=phase;
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        public long Bytes {get{return latest.received;}}
        public void Prepare() {Update("prepare",latest.received,latest.total);}
        static void Delete(string name) {
            try {File.Delete(name);} catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        public void Dispose() {Delete(path);}
    }

    internal static class Bridge {
        [DataContract]
        internal class LiveEntry {
            [DataMember] public string id,path;
        }
        internal static string[] Ids(string value) {
            Check.That(value.StartsWith("ids:",StringComparison.Ordinal),"Missing list of loaded mods.");
            var items=value.Substring(4).Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
            Check.That(items.All(Check.Id) && items.Distinct().Count()==items.Length,"Invalid list of loaded mods.");
            return items;
        }
        static bool CanStage(Plan plan,string[] current) {
            var active=plan.startup;
            var target=plan.catalog.mods;
            return !target.Skip(active.Length).Any(m=>m.tsf || m.restart) && active.SequenceEqual(current) &&
                target.Take(active.Length).Select(m=>m.id).SequenceEqual(active) &&
                !plan.journal.install.Any(i=>active.Contains(i.id)) && target.Length-active.Length<=32;
        }
        internal static LiveEntry[] StageLive(Session session,Plan plan,string[] current,string prefix) {
            if(!CanStage(plan,current)) return null;
            var local=Mods.Scan(session.Dir);
            var pending=new List<LiveEntry>();
            foreach(var m in plan.catalog.mods.Skip(current.Length)) {
                var job=plan.journal.install.FirstOrDefault(i=>i.id==m.id);
                string path="";
                if(job==null) path=local[m.id].PathOnDisk.Replace('\\','/');
                else {
                    var payload=m.Payload ?? File.ReadAllBytes(Path.Combine(session.State,job.Cache));
                    Check.WriteNew(prefix+"-"+pending.Count+".zip",payload);
                }
                pending.Add(new LiveEntry{id=m.id,path=path});
            }
            return pending.ToArray();
        }
        public static string Home {get{return AppDomain.CurrentDomain.BaseDirectory;}}
        public static string Root {get{return Directory.GetParent(Home.TrimEnd(Path.DirectorySeparatorChar)).FullName;}}
        static string Data {get{return Path.Combine(Home,"Data");}}
        public static string Settings {get{string appdata=Environment.GetEnvironmentVariable("APPDATA"); if(String.IsNullOrEmpty(appdata)) appdata=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); return Path.Combine(appdata,@"Godot\app_userdata\NDIV\settings.cfg");}}
        static string ReplyFile(string token) {return Path.Combine(Data,"wing-"+token);}
        static void Reply(string token,string value,string suffix=".reply") {
            string path=ReplyFile(token);
            Check.WriteNew(path+".writing",Check.Utf8.GetBytes(value));
            File.Move(path+".writing",path+suffix);
        }
        [DataContract]
        internal class Preview {
            [DataMember] public bool blocked;
            [DataMember] public string[] lines;
            [DataMember] public int[] sizes;
            [DataMember] public long download;
            [DataMember] public bool restart;
        }
        static void Review(Plan plan,Process game,string token,bool force,bool web,string[] current) {
            bool matches=plan.Matches && plan.startup.SequenceEqual(current);
            if(!force && matches) return;
            string path=ReplyFile(token);
            var preview=new Preview {
                blocked=plan.blocked,lines=plan.details.ToArray(),sizes=plan.catalog.mods.Select(m=>m.size).ToArray(),
                download=web && !plan.Matches ? plan.catalog.mods.Sum(m=>(long)m.size) : plan.needed.Sum(m=>(long)m.size),
                restart=!matches && !CanStage(plan,current)
            };
            Reply(token,Check.Utf8.GetString(Check.Encode(preview)),".preview");
            try {
                var watch=Stopwatch.StartNew();
                while(!game.HasExited && watch.Elapsed.TotalSeconds<150) {
                    if(File.Exists(path+".cancel")) break;
                    if(!plan.blocked && File.Exists(path+".allow")) return;
                    Thread.Sleep(75);
                }
                throw new OperationCanceledException();
            } finally {
                foreach(var ext in new[]{".preview",".allow",".cancel"}) if(File.Exists(path+ext)) File.Delete(path+ext);
            }
        }
        internal static string Source(string path,string host) {
            if(!File.Exists(path)) return null;
            Check.Plain(path);
            foreach(string row in File.ReadLines(path)) {
                int eq=row.IndexOf('=');
                if(eq<=0 || row.TrimStart().StartsWith("#")) continue;
                string key=row.Substring(0,eq).Trim();
                if(!key.Equals(host,StringComparison.OrdinalIgnoreCase)) continue;
                string value=row.Substring(eq+1).Trim();
                Check.That(value.StartsWith("https://",StringComparison.OrdinalIgnoreCase),"A fixed source must be a direct HTTPS link.");
                return value;
            }
            return null;
        }
        internal static void LimitShare(Catalog cat,string path) {
            Check.Plain(path);
            var allowed=File.ReadAllLines(path).Select(x=>x.Trim()).Where(x=>Check.Id(x)).ToArray();
            foreach(Item m in cat.mods) {
                if(!allowed.Contains(m.id)) {m.Payload=null; m.size=0;}
            }
            cat.mods=cat.mods.Where(m=>m.data || m.size>0).ToArray();
        }
        // Capability is the validated journal's random key, not a room address or password.
        // Only the controller that owns this restart can consume its one-time local decision.
        internal static bool ConsumeSwitchRequest(Session session,string key) {
            if(key==null || !Regex.IsMatch(key,@"\A[a-f0-9]{32}\z") || !session.Pending) return false;
            string marker=Path.Combine(session.State,"wing-"+key+".restore");
            try {
                Check.Plain(session.Active);
                Record active=Check.Decode<Record>(File.ReadAllBytes(session.Active));
                active.Validate();
                if(active.key!=key || !File.Exists(marker)) return false;
                Check.Plain(marker);
                if(new FileInfo(marker).Length!=1 || File.ReadAllBytes(marker)[0]!=49) return false;
                File.Delete(marker);
                return true;
            } catch(IOException) {return false;}
              catch(UnauthorizedAccessException) {return false;}
              catch(InvalidDataException) {return false;}
              catch(System.Runtime.Serialization.SerializationException) {return false;}
        }
        static ProcessStartInfo GameStart(Session session,bool headless) {
            var start=new ProcessStartInfo(Path.Combine(session.Root,"NDIV.exe")) {
                UseShellExecute=false, WorkingDirectory=session.Root
            };
            foreach(var name in new[]{"NDIV_WING_REQUEST","NDIV_WING_RESUME","NDIV_WING_EXPECT","NDIV_WING_RESTORE","NDIV_WING_CLEAN_RESTORED"})
                start.EnvironmentVariables.Remove(name);
            if(headless) start.Arguments="--headless --render-thread safe --quit-after 650";
            return start;
        }
        static void Play(Session session,Plan plan,string resume,bool headless,Diagnostics diagnostics) {
            session.Apply(plan,diagnostics);
            bool restoreAndRestart=false;
            try {
                var start=GameStart(session,headless);
                // The join destination is the player's original selection, never package metadata.
                start.EnvironmentVariables["NDIV_WING_RESUME"]=resume;
                start.EnvironmentVariables["NDIV_WING_EXPECT"]=String.Join(",",plan.catalog.mods.Select(m=>m.id));
                start.EnvironmentVariables["NDIV_WING_RESTORE"]=plan.journal.key;
                using (var child=Process.Start(start)) {
                    start.EnvironmentVariables.Remove("NDIV_WING_RESUME");
                    diagnostics.Record(DiagnosticEvent.restart_started);
                    child.WaitForExit();
                    diagnostics.Record(DiagnosticEvent.game_exited);
                }
                Thread.Sleep(2500);
                while(Process.GetProcessesByName("NDIV").Length>0) Thread.Sleep(1250);
                restoreAndRestart=ConsumeSwitchRequest(session,plan.journal.key);
                if(restoreAndRestart) diagnostics.Record(DiagnosticEvent.switch_restore_requested);
            } finally {session.Restore(false,diagnostics);}
            // A failed or conflicting rollback throws above: do not start NDIV with the old
            // temporary profile. No next-room destination survives the restart.
            if(restoreAndRestart && !session.Pending) {
                Session.EnsureStopped();
                var clean=GameStart(session,headless);
                clean.EnvironmentVariables["NDIV_WING_CLEAN_RESTORED"]="1";
                using(var child=Process.Start(clean)) {
                    diagnostics.Record(DiagnosticEvent.switch_clean_restart);
                    child.WaitForExit();
                }
            }
        }
        static bool WaitForExit(Process game,string token,Diagnostics diagnostics) {
            string ack=ReplyFile(token)+".go";
            string live=ReplyFile(token)+".done";
            var watch=Stopwatch.StartNew();
            while(!File.Exists(ack) && watch.Elapsed.TotalSeconds<30) {
                if(File.Exists(live)) {
                    Check.Plain(live);
                    bool applied=new FileInfo(live).Length==7 && File.ReadAllText(live,Check.Utf8)=="applied";
                    File.Delete(live);
                    diagnostics.Record(applied?DiagnosticEvent.live_applied:DiagnosticEvent.live_canceled);
                    return false;
                }
                Thread.Sleep(100);
            }
            Check.That(File.Exists(ack),"Switch canceled.");
            Check.Plain(ack);
            File.Delete(ack);
            Check.That(game.WaitForExit(45000),"NDIV is still running. No changes applied.");
            return true;
        }
        public static int Run(string[] args) {
            string token=null;
            bool replied=false;
            TransferProgress progress=null;
            Diagnostics diagnostics=null;
            try {
                Check.That(args.Length>=3 && Regex.IsMatch(args[2],@"\A[a-f0-9]{32}\z"),"Invalid sync session.");
                token=args[2];
                string resume=Environment.GetEnvironmentVariable("NDIV_WING_REQUEST");
                Environment.SetEnvironmentVariable("NDIV_WING_REQUEST",null);
                var session=new Session(Root,Settings);
                Directory.CreateDirectory(Data);
                Check.Plain(Data);
                diagnostics=new Diagnostics(Data);
                using(var game=Process.GetProcessById(Int32.Parse(args[1]))) {
                    Check.That(String.Equals(game.MainModule.FileName,Path.Combine(Root,"NDIV.exe"),StringComparison.OrdinalIgnoreCase),"This request came from a different game installation.");
                    if(args[0]=="--serve") {
                        string approved=Path.Combine(Data,"share.txt");
                        Check.That(File.Exists(approved),"Host sharing is off.");
                        var cat=session.Host(false,true,Ids(args[3]));
                        Check.That(args.Length==4 && args[3]=="ids:"+String.Join(",",cat.mods.Select(x=>x.id)),
                            "Loaded mods differ from the saved setup. Restart NDIV before hosting.");
                        LimitShare(cat,approved);
                        var endpoint=new TcpListener(IPAddress.Any,Transfer.Port);
                        endpoint.Start(8);
                        Reply(token,"SERVING");replied=true;
                        diagnostics.Record(DiagnosticEvent.share_started);
                        string stop=ReplyFile(token)+".stop";
                        Transfer.Serve(cat,endpoint,()=>!game.HasExited && !File.Exists(stop));
                        if(File.Exists(stop)) File.Delete(stop);
                        return 0;
                    }
                    Check.That(args[0]=="--join" && args.Length==8 && !String.IsNullOrWhiteSpace(resume),"Invalid join request.");
                    string host=args[3];
                    Check.That(Uri.CheckHostName(host)!=UriHostNameType.Unknown && host.Length<=255,"Invalid host address.");
                    string src=Source(Path.Combine(Data,"sources.txt"),host);
                    var current=Ids(args[5]);
                    diagnostics.Record(DiagnosticEvent.join_started);
                    Action<Plan> approve=p=>{
                        diagnostics.Record(DiagnosticEvent.preview_ready);
                        Review(p,game,token,args[6]=="prepare" || args[7]=="live",src!=null,current);
                        diagnostics.Record(DiagnosticEvent.preview_allowed);
                    };
                    progress=new TransferProgress(ReplyFile(token)+".progress");
                    Plan plan=src!=null?Package.Fetch(src,session,approve,progress.Update):Transfer.Fetch(host,Transfer.Port,session,approve,progress.Update);
                    if(plan==null) {diagnostics.Record(DiagnosticEvent.host_unavailable);Reply(token,"VANILLA");return 0;}
                    diagnostics.RecordTransfer(progress.Bytes);
                    foreach(var item in plan.needed) diagnostics.RecordMod(item);
                    Check.That(!plan.catalog.all,"Automatic sync supports data mods only.");
                    progress.Prepare();
                    session.Recheck(plan);
                    if(plan.Matches && plan.startup.SequenceEqual(current)) {
                        diagnostics.Record(DiagnosticEvent.matching_setup);
                        Reply(token,"MATCH");return 0;
                    }
                    var staged=StageLive(session,plan,current,ReplyFile(token));
                    string response=staged==null?"RESTART":"LIVE "+Check.Utf8.GetString(Check.Encode(staged));
                    diagnostics.Record(staged==null?DiagnosticEvent.restart_staged:DiagnosticEvent.live_staged);
                    Reply(token,response);replied=true;
                    if(!WaitForExit(game,token,diagnostics)) {
                        if(staged!=null) Keep.SaveDownloads(session,plan);
                        return 0;
                    }
                    Play(session,plan,resume,args[4]=="headless",diagnostics);
                    return 0;
                }
            } catch(Exception e) {
                try {
                    if(!replied && token!=null) Reply(token,e is OperationCanceledException?"CANCEL":"ERROR "+e.Message);

                } catch(Exception) {}
                if(diagnostics!=null) diagnostics.Error(e is OperationCanceledException?DiagnosticEvent.preview_canceled:DiagnosticEvent.failed,e);
                return 1;
            } finally {if(progress!=null) progress.Dispose();}
        }
    }
}
