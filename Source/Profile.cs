using System;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Diagnostics;

namespace WingSync {
    [DataContract]
    internal class Selection {
        [DataMember] public string[] enabled, order;
        public string[] Active { get { return order.Where(enabled.Contains).Union(enabled).ToArray(); } }
        public bool Same(Selection o) { return enabled.SequenceEqual(o.enabled) && order.SequenceEqual(o.order); }
        public void Validate() {
            foreach (var a in new [] {enabled,order})
                Check.That(a != null && a.All(Check.Id) && a.Distinct().Count()==a.Length,"The mod list has duplicate or invalid IDs.");
        }
    }
    internal sealed class Config {
        private static readonly Regex Header = new Regex(@"(?m)^[ \t]*\[[^\r\n]+\][ \t]*\r?$");
        private readonly string path, raw, newline;
        private readonly bool bom, found;
        private readonly int begin, end;
        public readonly Selection Current;
        public bool HasModsSection { get { return found; } }

        public Config(string file) {
            path = file;
            Check.That(File.Exists(file), "Launch NDIV once and exit before opening Wing Sync.");
            Check.Plain(file);
            byte[] bytes = File.ReadAllBytes(file);
            raw = Check.Utf8.GetString(bytes);
            bom = raw.StartsWith("\uFEFF",StringComparison.Ordinal);
            if (bom) raw=raw.Substring(1);
            newline = raw.Contains("\r\n") ? "\r\n" : "\n";
            begin=end=raw.Length;
            bool inside=false;
            foreach (Match h in Header.Matches(raw)) {
                if (inside) {end=h.Index; inside=false;}
                if (h.Value.Trim()=="[mods]") {
                    Check.That(!found,"Duplicate [mods] sections in settings.cfg.");
                    inside=found=true;
                    begin=h.Index+h.Length;
                }
            }
            string section = raw.Substring(begin,end-begin);
            Current = new Selection {enabled=Read(section,"enabled"),order=Read(section,"order")};
            Current.Validate();
        }
        private static Regex Key(string key) { return new Regex("(?m)^[ \t]*"+key+@"[ \t]*=([^\r\n]*)"); }
        private static string[] Read(string section, string key) {
            MatchCollection matches=Key(key).Matches(section);
            if (matches.Count==0) return new string[0];
            string value=matches[0].Groups[1].Value.Trim();
            Check.That(matches.Count==1 && value.StartsWith("[") && value.EndsWith("]"),"Unsupported mod setting · " + key);
            string inner=value.Substring(1,value.Length-2).Trim();
            if (inner=="") return new string[0];
            return inner.Split(',').Select(x=>{
                string s=x.Trim();
                Check.That(s.Length>=3 && s[0]=='"' && s[s.Length-1]=='"', "Unsupported mod list format.");
                return s.Substring(1,s.Length-2);
            }).ToArray();
        }
        private string Update(string section,string key,string[] ids) {
            string line=key+"=["+String.Join(", ",ids.Select(s=>"\""+s+"\""))+"]";
            Regex re=Key(key);
            if(re.IsMatch(section)) return re.Replace(section,line);
            return section.TrimEnd('\r','\n')+newline+line+newline+newline;
        }
        public void Save(Selection next,bool removeAddedSection=false) {
            next.Validate();
            string section=raw.Substring(begin,end-begin);
            string prefix=raw.Substring(0,begin);
            string header=newline+newline+"[mods]"+(newline=="\r\n"?"\r":"");
            bool trim=removeAddedSection && found && end==raw.Length && prefix.EndsWith(header,StringComparison.Ordinal)
                && next.enabled.Length==0 && next.order.Length==0
                && Key("order").Replace(Key("enabled").Replace(section,""),"").Trim()=="";
            if(!trim && Current.Same(next)) return;
            if(!found) section=newline+newline+"[mods]"+newline;
            section=Update(Update(section,"enabled",next.enabled),"order",next.order);
            string output=trim?prefix.Substring(0,prefix.Length-header.Length):prefix+section+raw.Substring(end);
            string pending=path+".ndivsync-"+Guid.NewGuid().ToString("N");
            Check.That(File.ReadAllText(path,Check.Utf8)==raw, "Another app changed your settings. Try again.");
            Check.WriteNew(pending,Check.Utf8.GetBytes((bom?"\uFEFF":"")+output));
            try {
                Check.That(File.ReadAllText(path,Check.Utf8)==raw, "Another app changed your settings. Try again.");
                File.Replace(pending,path,null);
            } finally {
                if(File.Exists(pending)) File.Delete(pending);
            }
        }
    }

    [DataContract]
    internal class Catalog {
        [DataMember] public string format="NDIV-ModSync/1";
        [DataMember] public string game=Check.GameVersion;
        [DataMember] public bool all;
        [DataMember] public string address {get;set;}
        [DataMember] public Item[] mods;
        public void Validate() {
            Check.That(format=="NDIV-ModSync/1" && game==Check.GameVersion && mods!=null && mods.Length<=Check.MaxCount,
                "Incompatible manifest or game version.");
            Check.That(String.IsNullOrEmpty(address) || Regex.IsMatch(address,@"\A[a-zA-Z0-9.\[\]:_-]{1,255}\z"),
                "Enter an IP address or hostname with an optional port. Leave out passwords.");
            var seen = new HashSet<string>();
            long sum=0;
            foreach (Item m in mods) {
                Check.That(m!=null && (all || m.data || m.tsf),"Invalid multiplayer manifest.");
                m.Validate();
                Check.That(seen.Add(m.id),"The host list has duplicate IDs.");
                sum+=m.size;
            }
            Check.That(sum<=Check.MaxPack,"Combined package exceeds 256 MiB.");
        }
        public string Describe() {
            string s=all ? "Enabled mods" : "Data and TSF mods";
            return s + "  ·  "+mods.Length+"\r\n" + (mods.Length==0 ? "The host has no mods in this category." :
                String.Join("\r\n",mods.Select((m,i)=> (i+1)+".  "+m + (m.size==0?"    Local only":"    "+Math.Ceiling(m.size/1024.0)+" KB"))));
        }
    }

    [DataContract]
    internal class Install {
        [DataMember] public string old;
        [DataMember] public string id, digest;
        public string Target { get { return "ndivsync_"+digest+".zip"; } }
        public string Cache { get { return digest+".cache"; } }
    }
    [DataContract]
    internal class Record {
        [DataMember] public string key;
        [DataMember] public Selection before,after;
        [DataMember] public bool addedSection;
        [DataMember] public Install[] install;
        public void Validate() {
            Check.That(key!=null && Regex.IsMatch(key,@"\A[a-f0-9]{32}\z") && install.Length<=Check.MaxCount,"Damaged recovery record.");
            before.Validate(); after.Validate();
            foreach(var m in install) {
                Check.That(Check.Id(m.id) && Check.Digest(m.digest) && (m.old==null ||
                    (m.old.Length>0 && m.old.IndexOfAny(Path.GetInvalidFileNameChars())<0 && m.old==m.old.Trim()
                    && !m.old.EndsWith(".") && !m.old.Equals("MODDING_KIT",StringComparison.OrdinalIgnoreCase))),"Invalid recovery path.");
            }
        }
    }
    internal class Plan {
        public Record journal;
        public Catalog catalog;
        public List<Item> needed=new List<Item>();
        public bool blocked;
        public string[] startup;
        public bool Matches {get {return !blocked && journal.install.Length==0 && journal.before.Active.SequenceEqual(journal.after.Active);}}
        public List<string> details=new List<string>();
        public string Describe() {
            return (catalog.all ? "All host mods" : "Host data and TSF mods with local cosmetics") + "  ·  "+catalog.mods.Length+"\r\n"
                + (details.Count==0?"No changes needed.":String.Join("\r\n",details));
        }
    }

    internal sealed class Session {
        public readonly string Root, Dir, Settings, State, Active;
        public bool Pending {get {return File.Exists(Active);} }
        public Session(string root, string settings) {
            Root=Path.GetFullPath(root);
            Dir=Path.Combine(Root,"mods");
            Settings=settings;
            State=Path.Combine(Root,"ModSync","Data");
            Active=Path.Combine(State,"active.json");
            Check.Plain(Root);
            Check.Plain(Dir);
            if(Directory.Exists(Path.Combine(Root,"ModSync"))) Check.Plain(Path.Combine(Root,"ModSync"));
            if(Directory.Exists(State)) Check.Plain(State);
        }
        public static void EnsureStopped() {
            foreach (var p in Process.GetProcessesByName("NDIV")) {
                using (p) if (!p.HasExited) throw new InvalidOperationException("Exit NDIV before continuing.");
            }
        }
        public Catalog Host(bool all, bool send, string[] active = null) {
            var prefs = new Config(Settings).Current;
            var local = Mods.Scan(Dir);
            var items = new List<Item>();
            long budget=Check.MaxExpanded;
            foreach(string id in active ?? prefs.Active) {
                Check.That(local.ContainsKey(id),"Missing enabled mod · " + id);
                if(!all && !local[id].data && !local[id].tsf) continue;
                var item=Mods.Local(local[id].PathOnDisk,true,send,ref budget);
                Check.That(item.id==id, "A mod changed during the scan. Try again.");
                items.Add(item);
            }
            var cat=new Catalog{all=all,mods=items.ToArray()};
            cat.Validate();
            return cat;
        }
        public Plan Compare(Catalog cat,bool preview=false) {
            cat.Validate();
            Check.That(!Pending, "Restore the previous setup before joining again.");
            var local=Mods.Scan(Dir);
            var prefs=new Config(Settings);
            var before=prefs.Current;
            var plan=new Plan{catalog=cat,startup=before.Active.Where(id=>local.ContainsKey(id) && (local[id].data || local[id].tsf)).ToArray()};
            var jobs=new List<Install>();
            var wanted=cat.mods.Select(m=>m.id).ToList();
            var keep=before.Active.Where(id=>!cat.all && local.ContainsKey(id) && !local[id].data && !local[id].tsf && !wanted.Contains(id)).ToArray();
            long budget=Check.MaxExpanded;
            foreach(var item in cat.mods) {
                Item existing;
                local.TryGetValue(item.id,out existing);
                if(existing!=null && item.Same(Mods.Local(existing.PathOnDisk,true,false,ref budget))) {
                    plan.details.Add((before.enabled.Contains(item.id)?"Match    ":"Enable    ")+item);
                    continue;
                }
                if(item.size==0 && preview) {
                    plan.blocked=true;
                    plan.details.Add("Missing local copy    "+item);
                    continue;
                }
                Check.That(item.size>0, "Install the exact version of "+item+" locally. This mod is available only as a local match.");
                var job=new Install{id=item.id,digest=item.digest,old=existing==null?null:Path.GetFileName(existing.PathOnDisk)};
                Check.That(!Check.Exists(Path.Combine(Dir,job.Target)),"Filename already taken · "+job.Target);
                jobs.Add(job);
                string cache=Path.Combine(State,job.Cache);
                bool cached=File.Exists(cache);
                if(cached) {
                    Check.Plain(cache);
                    Check.That(item.Same(Mods.Local(cache,true,false,ref budget)), "Cache verification failed for "+cache);
                } else plan.needed.Add(item);
                plan.details.Add((cached?"Use cache    ":"Install    ")+item+(existing==null?"":"    Back up and replace local v"+existing.version));
            }
            foreach(var id in before.Active.Except(wanted).Except(keep))
                plan.details.Add("Temporarily disable    "+(local.ContainsKey(id)?local[id].ToString():id));
            var enabled=before.Active.Where(x=>!keep.Contains(x)).SequenceEqual(wanted)?before.Active:keep.Concat(wanted).ToArray();
            var after=new Selection{enabled=enabled,order=enabled.Union(before.order).ToArray()};
            if(before.Active.SequenceEqual(enabled)) after=before;
            if(!before.order.SequenceEqual(after.order)) plan.details.Add("Use the host's load order.");
            plan.journal=new Record{key=Guid.NewGuid().ToString("N"),before=before,after=after,install=jobs.ToArray(),addedSection=!prefs.HasModsSection};
            plan.journal.Validate();
            return plan;
        }
        private string Saved(Record r,Install job) {return Path.Combine(State,r.key+"-"+job.id+".original");}
        private static void Move(string from,string to) {
            Check.Plain(from);
            Check.That(!Check.Exists(to),"Destination already exists. Kept the original file at "+to);
            if(Directory.Exists(from)) Directory.Move(from,to); else File.Move(from,to);
        }
        private static void VerifyFile(string path,Install job) {
            long budget=Check.MaxExpanded;
            Check.That(File.Exists(path) && Mods.Local(path,true,false,ref budget).digest==job.digest, "File changed. Left in place at "+path);
        }
        public Plan Review(byte[] header,Action<Plan> approve) {
            var catalog=Check.Decode<Catalog>(header);
            Check.That(catalog!=null && !catalog.all,"Automatic sync requires a data and TSF manifest.");
            var plan=Compare(catalog,true);
            approve(plan);
            Check.That(!plan.blocked,"A local-only mod is missing.");
            return plan;
        }
        public void Recheck(Plan plan) {
            Check.That(!plan.blocked,"A local-only mod is missing.");
            var fresh=Compare(plan.catalog);
            var r=plan.journal;
            Check.That(fresh.journal.addedSection==r.addedSection && fresh.journal.before.Same(r.before) && Check.Encode(fresh.journal.install).SequenceEqual(Check.Encode(r.install))
                && fresh.journal.after.Same(r.after) && fresh.details.SequenceEqual(plan.details)
                && fresh.startup.SequenceEqual(plan.startup),"Your setup changed. Preview again.");
        }
        public void Apply(Plan plan,Diagnostics diagnostics=null) {
            using(var guard=new Keep.Guard(Dir)) ApplyLocked(plan,diagnostics);
        }
        private void ApplyLocked(Plan plan,Diagnostics diagnostics) {
            EnsureStopped();
            Recheck(plan);
            var r=plan.journal;
            Directory.CreateDirectory(State);
            Check.Plain(State);
            foreach(var job in r.install) {
                string cache=Path.Combine(State,job.Cache);
                if(!File.Exists(cache)) {
                    var item=plan.needed.Single(x=>x.id==job.id);
                    Check.That(item.Payload!=null, "Missing package data for "+job.id);
                    string part=cache+"."+r.key+".part";
                    Check.WriteNew(part,item.Payload);
                    VerifyFile(part,job);
                    File.Move(part,cache);
                }
                VerifyFile(cache,job);
            }
            EnsureStopped();
            Check.WriteNew(Active,Check.Encode(r));
            try {
                foreach(var job in r.install) {
                    if(job.old!=null) Move(Path.Combine(Dir,job.old),Saved(r,job));
                    Move(Path.Combine(State,job.Cache),Path.Combine(Dir,job.Target));
                }
                var cfg=new Config(Settings);
                Check.That(cfg.Current.Same(r.before),"Mod settings changed.");
                cfg.Save(r.after);
            } catch(Exception e) {
                try { RestoreWithLog(false,diagnostics,true); }
                catch(Exception rollback) { throw new IOException(e.Message+"\r\nRecovery incomplete. "+rollback.Message, e); }
                throw;
            }
        }
        public void Restore(bool confirmChanged=false,Diagnostics diagnostics=null) {
            RestoreWithLog(confirmChanged,diagnostics,false);
        }
        void RestoreWithLog(bool confirmChanged,Diagnostics diagnostics,bool lockHeld) {
            diagnostics=diagnostics??new Diagnostics(State);
            diagnostics.Record(DiagnosticEvent.rollback_started);
            try {
                if(lockHeld) RestoreCore(confirmChanged);
                else using(var guard=new Keep.Guard(Dir)) RestoreCore(confirmChanged);
                diagnostics.Record(DiagnosticEvent.rollback_ok);
            } catch(Exception error) {
                diagnostics.Error(DiagnosticEvent.rollback_failed,error);
                throw;
            }
        }
        void RestoreCore(bool confirmChanged) {
            EnsureStopped();
            Check.Plain(State); Check.Plain(Active);
            var r=Check.Decode<Record>(File.ReadAllBytes(Active));
            r.Validate();
            var cfg=new Config(Settings);
            if(!cfg.Current.Same(r.after) && !cfg.Current.Same(r.before)) {
                Check.That(confirmChanged,"The mod list changed during play. Exit NDIV and select Restore setup to back up your changes before restoring.");
                Check.WriteNew(Path.Combine(State,Guid.NewGuid().ToString("N")+".changed.json"),Check.Encode(cfg.Current));
            }
            foreach(var job in r.install) {
                string dest=Path.Combine(Dir,job.Target),cache=Path.Combine(State,job.Cache);
                Check.That(Check.Exists(dest)!=Check.Exists(cache),"Unexpected file state. Preserved files for "+job.id);
                VerifyFile(Check.Exists(dest)?dest:cache,job);
                if(job.old!=null) Check.That(Check.Exists(Saved(r,job))!=Check.Exists(Path.Combine(Dir,job.old)),
                    "Conflict at the original mod path · "+job.old);
            }
            foreach(var job in r.install.Reverse()) {
                string dest=Path.Combine(Dir,job.Target);
                if(File.Exists(dest)) Move(dest,Path.Combine(State,job.Cache));
                if(job.old!=null && Check.Exists(Saved(r,job))) Move(Saved(r,job),Path.Combine(Dir,job.old));
            }
            cfg.Save(r.before,r.addedSection);
            Move(Active,Path.Combine(State,r.key+".restored.json"));
        }
    }
}
