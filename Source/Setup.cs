using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;
using System.Diagnostics;
using System.Threading;

namespace WingSync {
    internal static class Setup {
        public static string Change(string original,string script,bool install) {
            string nl=original.Contains("\r\n")?"\r\n":"\n";
            var own=new Regex(@"(?m)^WingSync=""\*[^""\r\n]*/ModSync/WingSync\.gd""[ \t]*\r?\n?");
            var other=new Regex(@"(?m)^[ \t]*WingSync[ \t]*=");
            var header=new Regex(@"(?m)^\[autoload\][ \t]*\r?$");
            string entry="WingSync=\"*"+script.Replace('\\','/')+"\""+nl;
            string tail=nl+"[autoload]"+nl;
            string cfg=own.Replace(original,"");
            Check.That(!other.IsMatch(cfg),"Another WingSync entry exists. Check override.cfg.");
            if(!install) {
                if(!own.IsMatch(original)) return original;
                return cfg.EndsWith(tail,StringComparison.Ordinal)?cfg.Substring(0,cfg.Length-tail.Length):cfg;
            }
            var h=header.Match(cfg);
            if(!h.Success) return cfg+tail+entry;
            int index=cfg.IndexOf('\n',h.Index);
            if(index<0) return cfg+nl+entry;
            return cfg.Insert(index+1,entry);
        }
        public static int Configure(string root,bool install) {
            try {
                Session.EnsureStopped();
                Check.That(File.Exists(Path.Combine(root,"NDIV.exe")),"Place the ModSync folder next to NDIV.exe.");
                var home=Path.Combine(root,"ModSync");
                var state=Path.Combine(home,"Data");
                Check.Plain(home);
                if(install) Directory.CreateDirectory(state);
                if(Directory.Exists(state)) Check.Plain(state);
                Check.That(!File.Exists(Path.Combine(state,"active.json")),"Use Restore setup in NDIV-ModSync.exe before changing the installation.");
                string script=Path.Combine(root,@"ModSync\WingSync.gd");
                if(install) {
                    Check.Plain(script);
                    Check.Plain(Path.Combine(root,@"ModSync\LiveMods.gd"));
                    Check.Plain(Path.Combine(root,@"ModSync\KeepUI.gd"));
                    Check.Plain(Path.Combine(home,"NDIV-ModSync.exe"));
                }
                string cfg=Path.Combine(root,"override.cfg");
                bool exists=File.Exists(cfg);
                if(exists) Check.Plain(cfg);
                string original=exists?Check.Utf8.GetString(File.ReadAllBytes(cfg)):"";
                string output=Change(original,script,install);
                if(original==output) return 0;
                string marker=Path.Combine(state,"created-override.flag");
                if(!exists) {
                    Check.WriteNew(cfg,Check.Utf8.GetBytes(output));
                    if(!File.Exists(marker)) Check.WriteNew(marker,new byte[0]);
                }
                else {
                    var stage=Path.Combine(state,Guid.NewGuid().ToString("N")+".pending");
                    if(!Directory.Exists(state)) Directory.CreateDirectory(state);
                    Check.That(File.ReadAllBytes(cfg).SequenceEqual(Check.Utf8.GetBytes(original)),"The configuration changed. Try again.");
                    if(!install && output.Length==0 && File.Exists(marker)) {
                        File.Move(cfg,Path.Combine(state,Guid.NewGuid().ToString("N")+".unregistered"));
                    } else {
                        Check.WriteNew(stage,Check.Utf8.GetBytes(output));
                        File.Replace(stage,cfg,null);
                    }
                    if(!install && File.Exists(marker)) File.Delete(marker);
                }
                return 0;
            } catch(Exception ex) {
                File.WriteAllText(Path.Combine(Bridge.Home,"last-error.txt"),ex.Message);
                return 1;
            }
        }
        public static int Play(string root) {
            bool installedHere=false;
            int result=0;
            try {
                string cfg=Path.Combine(root,"override.cfg");
                if(File.Exists(cfg)) Check.Plain(cfg);
                string old=File.Exists(cfg)?File.ReadAllText(cfg,Check.Utf8):"";
                string script=Path.Combine(root,@"ModSync\WingSync.gd");
                bool alreadyInstalled=Change(old,script,false)!=old;
                if(Configure(root,true)!=0) return 1;
                installedHere=!alreadyInstalled;
                using(var p=Process.Start(new ProcessStartInfo(Path.Combine(root,"NDIV.exe")) {
                    UseShellExecute=false,WorkingDirectory=root
                })) p.WaitForExit();
                // The sync worker may start a second game process while switching profiles.
                int quiet=0;
                while(quiet<12) {
                    Thread.Sleep(400);
                    var games=Process.GetProcessesByName("NDIV");
                    var workers=Process.GetProcessesByName("NDIV-ModSync");
                    bool active=games.Length>0 || (workers.Length>1 && File.Exists(Path.Combine(root,@"ModSync\Data\active.json")));
                    foreach(var p in games.Concat(workers)) p.Dispose();
                    quiet=active?0:quiet+1;
                }
            } catch(Exception ex) {
                File.WriteAllText(Path.Combine(Bridge.Home,"last-error.txt"),ex.Message);
                result=1;
            } finally {
                if(installedHere && Configure(root,false)!=0) result=1;
            }
            return result;
        }
    }
}
