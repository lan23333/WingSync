using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Threading;

namespace WingSync {
    // Local-only IPC for the native Godot Keep window. A single worker owns a
    // reviewed digest closure until the specific confirmation/cancel arrives.
    // No preview or request can publish ZIPs by itself.
    internal static class KeepBridge {
        const int MaxRequest=64*1024, MaxReply=2*Check.MiB;
        [DataContract] internal sealed class Request {
            [DataMember] public string mode {get;set;}
            [DataMember] public string folder {get;set;}
            [DataMember] public string[] selected {get;set;}
        }
        [DataContract] internal sealed class Choice {
            [DataMember] public string id,title,version,digest;
            [DataMember] public string[] requires;
            [DataMember] public bool dependency;
        }
        [DataContract] internal sealed class Packet {
            [DataMember] public string status,mode,destination,error;
            [DataMember] public Choice[] mods;
            [DataMember] public int written,existing;
        }
        internal sealed class Prepared {
            internal readonly string Root,Destination;
            internal readonly Keep.Mode Mode;
            internal readonly string[] Approved;
            internal readonly Packet Preview;
            internal Prepared(string root,string destination,Keep.Mode mode,string[] approved,Packet preview) {
                Root=root;Destination=destination;Mode=mode;Approved=(string[])approved.Clone();Preview=preview;
            }
        }
        static Choice View(Keep.Download d,bool dependency=false) {
            return new Choice{id=d.id,title=d.title,version=d.version,digest=d.digest,requires=d.requires,dependency=dependency};
        }
        internal static Prepared Prepare(Session session,Request request) {
            Check.That(request!=null && request.selected!=null && request.selected.Length>0 &&
                request.selected.Length<=Check.MaxCount && request.selected.All(Check.Digest),"Select valid downloaded mods.");
            Keep.Mode mode;
            switch(request.mode) {
                case "game": mode=Keep.Mode.Game; break;
                case "manager": mode=Keep.Mode.Manager; break;
                case "export": mode=Keep.Mode.Export; break;
                default: throw new InvalidDataException("Unknown Keep destination.");
            }
            if(mode==Keep.Mode.Game) {
                Check.That(String.IsNullOrEmpty(request.folder),"The game destination is fixed.");
                Check.That(!session.Pending,"Restore the temporary Wing Sync setup before installing permanent mods.");
            } else Check.That(!String.IsNullOrWhiteSpace(request.folder) && request.folder.Length<=2048 &&
                Path.IsPathRooted(request.folder),"Choose an existing absolute destination folder.");
            string destination=Keep.Target(session,mode==Keep.Mode.Game?session.Dir:request.folder,mode);
            var approved=Keep.Resolve(session,destination,mode,request.selected);
            var available=Keep.Downloads(session);
            var choices=approved.Select(k=>{
                var d=available.SingleOrDefault(x=>x.digest==k);
                Check.That(d!=null,"Downloads changed. Refresh and review again.");
                return View(d,!request.selected.Contains(k));
            }).ToArray();
            var packet=new Packet{status="review",mode=request.mode,destination=destination,mods=choices};
            return new Prepared(session.Root,destination,mode,approved,packet);
        }
        internal static Keep.Result Complete(Session session,Prepared prepared,bool gameExited) {
            Check.That(prepared!=null && String.Equals(prepared.Root,session.Root,StringComparison.OrdinalIgnoreCase),
                "The reviewed game installation changed.");
            Check.That(prepared.Mode!=Keep.Mode.Game || gameExited,"Exit NDIV before installing permanent mods.");
            // Keep.Install independently checks the current files, dependency
            // closure, recovery journal, links, sizes, digests and collisions.
            return Keep.Install(session,prepared.Destination,prepared.Mode,prepared.Approved);
        }
        static bool Flag(string path) {
            if(!File.Exists(path)) return false;
            Check.Plain(path);
            using(var stream=File.OpenRead(path)) {
                Check.That(stream.Length==1 && stream.ReadByte()==49,"Invalid Keep decision.");
            }
            return true;
        }
        internal static bool AwaitDecision(string prefix,Func<bool> alive,int milliseconds) {
            var watch=Stopwatch.StartNew();
            while(alive() && watch.ElapsedMilliseconds<milliseconds) {
                // Cancel has priority; losing the game before observing approval
                // is never treated as authorization.
                if(Flag(prefix+".cancel")) return false;
                if(Flag(prefix+".allow")) return alive() && !Flag(prefix+".cancel");
                Thread.Sleep(40);
            }
            return false;
        }
        static void RemoveOwn(string path) {
            try {if(File.Exists(path)) {Check.Plain(path);File.Delete(path);}}
            catch(IOException){} catch(InvalidDataException){} catch(UnauthorizedAccessException){}
        }
        static byte[] ReadBounded(string path,int limit) {
            Check.Plain(path);
            using(var stream=File.OpenRead(path)) return Check.Read(stream,stream.Length,limit);
        }
        static void Publish(string prefix,string suffix,Packet packet) {
            var target=prefix+suffix;
            var part=target+".writing";
            byte[] bytes=Check.Encode(packet);
            Check.That(bytes.Length<=MaxReply,"Keep review is too large.");
            Check.WriteNew(part,bytes);
            try {File.Move(part,target);}
            finally {RemoveOwn(part);}
        }
        static void Terminal(string prefix,Packet packet,bool approved) {
            // A confirmed action gets a durable receipt even if the game
            // exits before it reads the terminal response. No remote upload.
            if(approved) {
                try {Publish(prefix,".receipt",packet);}
                catch(IOException){} catch(InvalidDataException){} catch(UnauthorizedAccessException){}
            }
            try {Publish(prefix,".result",packet);}
            catch(IOException){} catch(InvalidDataException){} catch(UnauthorizedAccessException){}
        }
        internal static int Run(string[] args) {
            string prefix=null, mode=null;
            bool approved=false;
            Diagnostics diagnostics=null;
            try {
                Check.That(args.Length==3 && (args[0]=="--keep-list" || args[0]=="--keep-review")
                    && Regex.IsMatch(args[2],@"\A[a-f0-9]{32}\z"),"Invalid Keep request.");
                int pid;
                Check.That(Int32.TryParse(args[1],NumberStyles.None,CultureInfo.InvariantCulture,out pid) && pid>0,"Invalid game process.");
                var session=new Session(Bridge.Root,Bridge.Settings);
                Directory.CreateDirectory(session.State);
                Check.Plain(session.State);
                using(var game=Process.GetProcessById(pid)) {
                    Check.That(String.Equals(game.MainModule.FileName,Path.Combine(session.Root,"NDIV.exe"),
                        StringComparison.OrdinalIgnoreCase),"This request came from a different game installation.");
                    prefix=Path.Combine(session.State,"keep-"+args[2]);
                    diagnostics=new Diagnostics(session.State);
                    if(args[0]=="--keep-list") {
                        var files=Keep.Downloads(session).Select(d=>View(d)).ToArray();
                        Publish(prefix,".list",new Packet{status="list",mods=files});
                        return 0;
                    }
                    var request=Check.Decode<Request>(ReadBounded(prefix+".request",MaxRequest));
                    RemoveOwn(prefix+".request");
                    var prepared=Prepare(session,request);
                    mode=prepared.Preview.mode;
                    if(game.HasExited || Flag(prefix+".cancel")) throw new OperationCanceledException();
                    Publish(prefix,".review",prepared.Preview);
                    diagnostics.Record(DiagnosticEvent.keep_reviewed);
                    approved=AwaitDecision(prefix,()=>!game.HasExited,150000);
                    if(!approved) throw new OperationCanceledException();
                    diagnostics.Record(DiagnosticEvent.keep_approved);
                    if(prepared.Mode==Keep.Mode.Game) {
                        // The game explicitly promised to quit only after this
                        // acknowledgement. No installation happens before exit.
                        Publish(prefix,".queued",new Packet{status="queued",mode=mode});
                        diagnostics.Record(DiagnosticEvent.keep_waiting_exit);
                        Check.That(game.WaitForExit(60000),"NDIV did not exit in time. No mods were installed.");
                    }
                    var saved=Complete(session,prepared,game.HasExited);
                    diagnostics.Record(DiagnosticEvent.keep_saved);
                    Terminal(prefix,new Packet{status="saved",mode=mode,written=saved.written,existing=saved.existing},approved);
                    return 0;
                }
            } catch(OperationCanceledException) {
                if(diagnostics!=null) diagnostics.Record(DiagnosticEvent.keep_canceled);
                if(prefix!=null) Terminal(prefix,new Packet{status="canceled",mode=mode},false);
                return 0;
            } catch(Exception e) {
                if(diagnostics!=null) diagnostics.Error(DiagnosticEvent.keep_failed,e);
                if(prefix!=null) Terminal(prefix,new Packet{status="error",mode=mode,
                    error=e.Message.Length<=800?e.Message:e.Message.Substring(0,800)},approved);
                return 1;
            } finally {
                if(prefix!=null) foreach(string suffix in new[]{".request",".allow",".cancel"}) RemoveOwn(prefix+suffix);
            }
        }
    }
}
