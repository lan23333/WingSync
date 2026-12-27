using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace WingSync {
    // The manager and NDIV consume ordinary ZIPs, never Wing Sync cache names.
    // No manager database, deploy journal, profiles, or NDIV settings are edited here.
    internal static class Keep {
        internal enum Mode { Game, Manager, Export }
        internal sealed class Download {
            internal string id, title, version, digest, path;
            internal string[] requires;
            public override string ToString() {
                return title+" ("+id+") v"+version+" ["+digest.Substring(0,8)+"]"
                    +(requires.Length==0 ? "" : "  —  requires "+String.Join(", ",requires));
            }
        }
        internal sealed class Result {
            internal int written, existing;
        }
        private sealed class Job {
            internal string target, part, hash;
            internal bool published;
        }
        internal sealed class Guard : IDisposable {
            private readonly Mutex mutex;
            internal Guard(string directory) {
                string key=Check.Hash(Check.Utf8.GetBytes(Canonical(directory).ToUpperInvariant()));
                mutex=new Mutex(false,@"Local\WingSync-install-"+key);
                try {
                    try { Check.That(mutex.WaitOne(0),"Another Wing Sync operation is using this destination. Try again."); }
                    catch(AbandonedMutexException) {} // Previous process is gone; disk state is checked anew.
                } catch {mutex.Dispose(); throw;}
            }
            public void Dispose() {mutex.ReleaseMutex();mutex.Dispose();}
        }
        private static string Canonical(string p) {return new DirectoryInfo(p).FullName.TrimEnd('\\','/');}
        private static bool SamePath(string a,string b) {return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        private static bool Within(string p,string root) {return SamePath(p,root) || p.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase);}
        private static void PlainAncestors(string path) {
            for(var d=new DirectoryInfo(path);d!=null;d=d.Parent) Check.Plain(d.FullName);
        }
        private static string Target(Session session, string folder, Mode mode) {
            var target=Canonical(folder);
            var game=Canonical(session.Dir);
            Check.That(Directory.Exists(target) && new DirectoryInfo(folder).Parent!=null,"Choose an existing folder, not a drive root.");
            Check.That(mode==Mode.Game ? SamePath(target,game) :
                !Within(target,Canonical(session.Root)) && !Within(Canonical(session.Root),target),
                "Choose a separate manager store or export folder outside the game folder.");
            PlainAncestors(target);
            return target;
        }
        private static string Field(Dictionary<string,object> record,string key) {
            object value;
            return record.TryGetValue(key,out value) ? value as string : null;
        }
        private static Download Describe(string path, string digest) {
            byte[] raw;
            using(var file=File.OpenRead(path))
            using(var archive=new ZipArchive(file,ZipArchiveMode.Read)) {
                var entry=archive.GetEntry("mod.json");
                Check.That(entry!=null,"No mod.json at the root of "+Path.GetFileName(path)+".");
                using (var data=entry.Open()) raw=Check.Read(data,entry.Length,128*1024);
            }
            // Match the community parser: do not rewrite the verified manifest or strip a BOM.
            var json=new JavaScriptSerializer {MaxJsonLength=128*1024,RecursionLimit=16};
            var record=json.Deserialize<Dictionary<string,object>>(Check.Utf8.GetString(raw));
            Check.That(record!=null,"Invalid ZIP manifest.");
            string id=Field(record,"id"), title=Field(record,"name"), version=Field(record,"version");
            Check.That(Check.Id(id) && !String.IsNullOrWhiteSpace(title) && !String.IsNullOrWhiteSpace(version),
                "The standard ZIP requires valid id, name and version fields.");
            string game=Field(record,"game_version");
            Check.That(String.IsNullOrEmpty(game)||game=="0.7"||game==Check.GameVersion,"The mod does not target NDIV "+Check.GameVersion+".");
            object value;
            record.TryGetValue("requires",out value);
            var values=value is string ? new[]{value} : ((value as System.Collections.IEnumerable) ?? new object[0]).Cast<object>();
            var requires=values.OfType<string>().Select(v=>v.Trim()).Where(v=>v.Length>0).Distinct(StringComparer.Ordinal).ToArray();
            Check.That(requires.Length<=Check.MaxCount && requires.All(Check.Id),"Invalid or excessive mod dependencies.");
            return new Download {id=id,title=title,version=version,digest=digest,requires=requires,path=path};
        }
        internal static Download[] Downloads(Session session) {
            if(!Directory.Exists(session.State)) return new Download[0];
            PlainAncestors(session.State);
            var all=new List<Download>();
            foreach(var path in Directory.EnumerateFiles(session.State,"*.cache").OrderByDescending(File.GetLastWriteTimeUtc)) {
                string hash=Path.GetFileNameWithoutExtension(path);
                if(!Check.Digest(hash)) continue;
                try {
                    Check.Plain(path);
                    if(new FileInfo(path).Length>Check.MaxPack) continue;
                    long budget=Check.MaxExpanded;
                    var item=Mods.Local(path,false,false,ref budget);
                    var d=Describe(path,hash);
                    Check.That(item.id==d.id && item.version==d.version,"Inconsistent mod manifest.");
                    item.digest=hash; item.Validate();
                    all.Add(d);
                    if(all.Count>=Check.MaxCount) break;
                } catch(IOException) {} catch(InvalidDataException) {} catch(UnauthorizedAccessException) {} catch(ArgumentException) {}
                  catch(InvalidOperationException) {} catch(System.Runtime.Serialization.SerializationException) {}
            }
            return all.OrderBy(d=>d.id,StringComparer.Ordinal).ThenBy(d=>d.version,StringComparer.Ordinal).ToArray();
        }
        internal static void SaveDownloads(Session session,Plan plan) {
            using(var guard=new Guard(session.Dir)) {
                Check.That(!session.Pending,"Finish temporary sync before keeping downloads.");
                if(plan.needed.Count==0) return;
                Directory.CreateDirectory(session.State);
                PlainAncestors(session.State);
                foreach(var item in plan.needed) {
                    // Payload came from Package.Read or Transfer.Fetch -> Mods.Verified.
                    Check.That(Check.Digest(item.digest) && item.Payload!=null,"Missing verified download.");
                    string path=Path.Combine(session.State,item.digest+".cache");
                    if(Check.Exists(path)) continue; // Never rewrite an existing cache.
                    string part=path+"."+Guid.NewGuid().ToString("N")+".part";
                    try { Check.WriteNew(part,item.Payload); File.Move(part,path); }
                    finally { if(File.Exists(part)) File.Delete(part); }
                }
            }
        }
        private static Dictionary<string,List<string>> DiskMods(string target) {
            var result=new Dictionary<string,List<string>>(StringComparer.Ordinal);
            long budget=Check.MaxExpanded;
            foreach(var path in Directory.EnumerateFileSystemEntries(target)) {
                string name=Path.GetFileName(path);
                if(name.Equals("MODDING_KIT",StringComparison.OrdinalIgnoreCase)) continue;
                bool zip=name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase);
                bool directory=Directory.Exists(path);
                if(!directory && !zip) continue;
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) {
                    // A deployed community link is named for its ID. Never follow it.
                    string id=(zip ? Path.GetFileNameWithoutExtension(name) : name).ToLowerInvariant();
                    if(Check.Id(id)) AddDisk(result,id,path);
                    continue;
                }
                if(directory && !File.Exists(Path.Combine(path,"mod.json"))) continue;
                try { AddDisk(result,Mods.Local(path,false,false,ref budget).id,path); }
                catch(InvalidDataException e) {
                    // Unknown files may already shadow a canonical target; keep them and block it.
                    var id=(zip ? Path.GetFileNameWithoutExtension(name) : name).ToLowerInvariant();
                    if(Check.Id(id)) AddDisk(result,id,path);
                    else if(directory) throw new InvalidDataException("Cannot safely identify existing mod "+name+". No files changed.",e);
                }
            }
            return result;
        }
        private static void AddDisk(Dictionary<string,List<string>> result,string id,string path) {
            List<string> paths;
            if(!result.TryGetValue(id,out paths)) result[id]=paths=new List<string>();
            paths.Add(path);
        }
        private static Download Choose(Download[] available,string digest) {
            Check.That(Check.Digest(digest),"Invalid download fingerprint.");
            return available.SingleOrDefault(d=>d.digest==digest);
        }
        internal static string[] Resolve(Session session,string folder,Mode mode,string[] selected) {
            var target=Target(session,folder,mode);
            return ResolveKeys(Downloads(session),DiskMods(target),selected);
        }
        private static string[] ResolveKeys(Download[] available,Dictionary<string,List<string>> disk,string[] selected) {
            Check.That(selected!=null && selected.Length>0 && selected.Length<=Check.MaxCount,"Select at least one downloaded mod.");
            var byId=new Dictionary<string,Download>(StringComparer.Ordinal);
            var queue=new Queue<Download>();
            foreach(var digest in selected.Distinct(StringComparer.Ordinal)) {
                var d=Choose(available,digest);
                Check.That(d!=null,"A selected download is unavailable or invalid. Refresh the list.");
                Check.That(!byId.ContainsKey(d.id),"Select just one version of "+d.id+".");
                byId.Add(d.id,d); queue.Enqueue(d);
            }
            while(queue.Count!=0) {
                var d=queue.Dequeue();
                foreach(string id in d.requires) {
                    if(byId.ContainsKey(id)) continue;
                    List<string> existing;
                    if(disk.TryGetValue(id,out existing)) {
                        Check.That(existing.Count==1,"Multiple copies of required mod "+id+" already exist in the destination.");
                        // Do not count an unknown symlink, directory or malformed package as a satisfied dependency.
                        long budget=Check.MaxExpanded;
                        Check.That(Mods.Local(existing[0],true,false,ref budget).id==id,"Could not verify required mod "+id+" in the destination.");
                        continue;
                    }
                    var choices=available.Where(x=>x.id==id).ToArray();
                    Check.That(choices.Length!=0,"Required mod "+id+" is missing. Download it or install it with the manager first.");
                    Check.That(choices.Length==1,"Select the intended downloaded version of required mod "+id+".");
                    byId.Add(id,choices[0]); queue.Enqueue(choices[0]);
                }
            }
            return byId.Values.OrderBy(x=>x.id,StringComparer.Ordinal).Select(x=>x.digest).ToArray();
        }
        internal static Result Install(Session session,string folder,Mode mode,string[] approved,Action<string> beforePublish=null) {
            string target=Target(session,folder,mode);
            using(var guard=new Guard(target)) {
                if(mode==Mode.Game) {
                    Check.That(!session.Pending,"Restore the temporary Wing Sync setup before installing permanent mods.");
                    try {Session.EnsureStopped();}
                    catch(InvalidOperationException e) {throw new InvalidDataException(e.Message+" Keep this window open, close NDIV, then click Install again.",e);}
                }
                var available=Downloads(session);
                var disk=DiskMods(target);
                var keys=ResolveKeys(available,disk,approved);
                Check.That(keys.Length==approved.Distinct(StringComparer.Ordinal).Count(),"The selection has new dependencies. Review it again.");
                var result=new Result();
                var jobs=new List<Job>();
                long budget=Check.MaxExpanded, verify=Check.MaxExpanded;
                try {
                    foreach(string key in keys) {
                        var entry=Choose(available,key);
                        var path=Path.Combine(target,entry.id+".zip");
                        Check.That(!Reserved(entry.id),"Reserved game or Windows mod name: "+entry.id+".");
                        Check.Plain(entry.path);
                        byte[] bytes;
                        using(var file=File.OpenRead(entry.path)) bytes=Check.Read(file,file.Length,Check.MaxPack);
                        var expected=Mods.Local(entry.path,true,false,ref budget);
                        Check.That(expected.digest==key && expected.id==entry.id && expected.version==entry.version,
                            "The cached download for "+entry.id+" changed. Nothing was installed.");
                        byte[] canonical=Mods.Verified(expected,bytes,ref verify);
                        List<string> other;
                        if(disk.TryGetValue(entry.id,out other)) {
                            Check.That(other.Count==1,"Duplicate local copies of "+entry.id+". Nothing was installed.");
                            long compare=Check.MaxExpanded;
                            var present=Mods.Local(other[0],true,false,ref compare);
                            Check.That(expected.Same(present),"A different version or build of "+entry.id+" already exists. Nothing was overwritten.");
                            result.existing++; continue;
                        }
                        Check.That(!Check.Exists(path),"Destination already exists: "+entry.id+".zip. Nothing was overwritten.");
                        var job=new Job{target=path,part=Path.Combine(target,".wingsync-"+Guid.NewGuid().ToString("N")+".part"),
                            hash=Check.Hash(canonical)};
                        jobs.Add(job);
                        Check.WriteNew(job.part,canonical);
                    }
                    // Recheck for concurrent manager/import activity before publishing each archive.
                    PlainAncestors(target);
                    if(mode==Mode.Game) Session.EnsureStopped();
                    foreach(var job in jobs) {
                        if(beforePublish!=null) beforePublish(job.target);
                        File.Move(job.part,job.target); // Atomic, under the same directory, and never replaces a file.
                        job.published=true;
                    }
                    var finished=DiskMods(target);
                    foreach(string key in keys) {
                        var entry=Choose(available,key);
                        Check.That(finished.ContainsKey(entry.id) && finished[entry.id].Count==1,
                            "The destination changed while installing "+entry.id+".");
                    }
                    result.written=jobs.Count;
                    return result;
                } catch(Exception original) {
                    var problems=new List<string>();
                    foreach(var job in jobs.Where(j=>j.published).Reverse()) {
                        try {
                            if(!File.Exists(job.target)) continue;
                            PlainAncestors(target);
                            Check.Plain(job.target);
                            using(var file=File.OpenRead(job.target))
                                Check.That(Check.Hash(Check.Read(file,file.Length,Check.MaxPack))==job.hash,
                                    "Modified ZIP left in place: "+Path.GetFileName(job.target)+".");
                            File.Delete(job.target);
                        } catch(Exception e) {problems.Add(e.Message);}
                    }
                    if(problems.Count!=0) throw new IOException(original.Message+" Rollback needs attention: "+String.Join(" ",problems),original);
                    throw;
                } finally {
                    foreach(var job in jobs) {
                        try { if(File.Exists(job.part)) {PlainAncestors(target);Check.Plain(job.part);File.Delete(job.part);} }
                        catch(IOException) {} catch(InvalidDataException) {} catch(UnauthorizedAccessException) {}
                    }
                }
            }
        }
        private static bool Reserved(string id) {
            return id=="modding_kit" || id=="game_files" || id=="con" || id=="prn" || id=="aux" || id=="nul" ||
                Enumerable.Range(0,10).Any(i=>id=="com"+i || id=="lpt"+i);
        }
    }
}
