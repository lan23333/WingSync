using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Linq;

namespace WingSync {
    internal static class Package {
        static readonly byte[] Magic=Check.Utf8.GetBytes("NDIV-MODS-1\n");
        const int MaxHeader=128*1024, MaxBytes=Check.MaxPack+MaxHeader+16;
        public static void Write(Stream output,Catalog catalog) {
            catalog.Validate();
            byte[] header=Check.Encode(catalog);
            Check.That(header.Length<=MaxHeader,"Manifest too large.");
            using(var writer=new BinaryWriter(output,Check.Utf8,true)) {
                writer.Write(Magic);
                writer.Write(header.Length);
                writer.Write(header);
                foreach(var m in catalog.mods.Where(m=>m.size>0)) {
                    Check.That(m.Payload!=null && m.Payload.Length==m.size,"Missing mod data for "+m.id);
                    writer.Write(m.Payload);
                }
            }
        }
        public static string FileHash(string path) {
            using(var file=File.OpenRead(path))
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
        }
        public static string Export(string path,Catalog catalog) {
            Check.That(path.EndsWith(".ndivmods",StringComparison.OrdinalIgnoreCase),"Use the .ndivmods extension.");
            using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                Write(f,catalog);
                f.Flush(true);
            }
            return FileHash(path);
        }
        static Uri Link(string url) {
            Uri uri;
            Check.That(Uri.TryCreate(url, UriKind.Absolute, out uri) && uri.Scheme==Uri.UriSchemeHttps
                && !uri.IsLoopback && String.IsNullOrEmpty(uri.UserInfo) && url.Length<=8192,
                "Use a trusted HTTPS link with no credentials or loopback address.");
            return uri;
        }
        public static string PinnedLink(string url,string digest) {
            Check.That(Check.Digest(digest),"Export a package first.");
            var uri=Link(url);
            Check.That(uri.Fragment=="","Use an HTTPS link without a # fragment.");
            return uri.AbsoluteUri+"#sha256="+digest;
        }
        private static byte[] Download(string url,Action<string> status,int start=0,int count=0,Action<long,long> progress=null,long expected=-1) {
            Uri uri=Link(url);
            string pin=uri.Fragment;
            Check.That(pin=="" || Regex.IsMatch(pin,@"\A#sha256=[a-fA-F0-9]{64}\z"),"Invalid link checksum.");
            for(int hop=0;hop<5;hop++) {
                status("Connecting to "+uri.Host+" …");
                var req=(HttpWebRequest)WebRequest.Create(uri);
                req.AllowAutoRedirect=false;
                req.UseDefaultCredentials=false;
                req.Timeout=20000;
                req.ReadWriteTimeout=20000;
                if(count>0) req.AddRange(start,start+count-1);
                using(var resp=(HttpWebResponse)req.GetResponse()) {
                    int code=(int)resp.StatusCode;
                    if(code==301 || code==302 || code==303 || code==307 || code==308) {
                        var next=resp.Headers["Location"];
                        Check.That(!String.IsNullOrEmpty(next),"Download redirect failed.");
                        uri=Link(new Uri(uri,next).AbsoluteUri);
                        continue;
                    }
                    if(count>0) {
                        string range="bytes "+start+"-"+(start+count-1)+"/";
                        Check.That(code==206 && resp.ContentLength==count && (resp.Headers["Content-Range"]??"").StartsWith(range,StringComparison.Ordinal),
                            "The HTTPS host must support byte ranges for the preview.");
                        using(var part=resp.GetResponseStream()) return Check.Read(part,count,MaxHeader);
                    }
                    Check.That(code==200 && resp.ContentLength<=MaxBytes,"Download failed or the file exceeds the size limit.");
                    using(var src=resp.GetResponseStream())
                    using(var ms=new MemoryStream()) {
                        byte[] buffer=new byte[65536];
                        int n;
                        long last=-1;
                        if(progress!=null) progress(0,expected);
                        while((n=src.Read(buffer,0,buffer.Length))>0) {
                            Check.That(ms.Length+n<=MaxBytes,"Download stopped. Package too large.");
                            Check.That(expected<0 || ms.Length+n<=expected,"Package size differs from the reviewed manifest.");
                            ms.Write(buffer,0,n);
                            if(progress!=null) progress(ms.Length,expected);
                            if(ms.Length>=Magic.Length) Check.That(ms.GetBuffer().Take(Magic.Length).SequenceEqual(Magic),
                                "This link did not return a package. Use a direct link or download the file in a browser.");
                            if(ms.Length/Check.MiB!=last) {
                                last=ms.Length/Check.MiB;
                                status("Received "+last+" MiB"+(resp.ContentLength>0?" / "+Math.Ceiling(resp.ContentLength/(double)Check.MiB)+" MiB":""));
                            }
                        }
                        Check.That(expected<0 || ms.Length==expected,"Transfer incomplete. Try syncing again.");
                        byte[] bytes=ms.ToArray();
                        Check.That(pin=="" || Check.Hash(bytes)==pin.Substring(8).ToLowerInvariant(),"Package checksum differs from the host's link. Sync canceled.");
                        return bytes;
                    }
                }
            }
            throw new InvalidDataException("Too many redirects. Download the package manually.");
        }
        public static Plan Fetch(string source,Session session,Action<Plan> approve,Action<string,long,long> progress=null) {
            var prefix=Download(source,t=>{},0,Magic.Length+4);
            int length=BitConverter.ToInt32(prefix,Magic.Length);
            Check.That(prefix.Take(Magic.Length).SequenceEqual(Magic) && length>0 && length<=MaxHeader,"Invalid package header.");
            var header=Download(source,t=>{},prefix.Length,length);
            var plan=session.Review(header,approve);
            if(plan.Matches) return plan;
            long total=prefix.Length+length+plan.catalog.mods.Sum(m=>(long)m.size);
            Action<long,long> report=progress==null?null:new Action<long,long>((received,size)=>progress("download",received,size));
            var bytes=Download(source,t=>{},progress:report,expected:total);
            if(progress!=null) progress("verify",bytes.LongLength,total);
            Check.That(bytes.Take(prefix.Length+length).SequenceEqual(prefix.Concat(header)),"Package changed. Review the list again.");
            using(var ms=new MemoryStream(bytes,false)) {
                var result=Read(ms,session,t=>{},true);
                Check.That(result.details.SequenceEqual(plan.details) && result.journal.before.Same(plan.journal.before),"Local mods changed. Review again.");
                return result;
            }
        }
        public static Plan Load(string source,Session session,Action<string> status,bool preflight=false) {
            if(!preflight) Session.EnsureStopped();
            var s=source.Trim().Trim('"');
            if(s.StartsWith("https://",StringComparison.OrdinalIgnoreCase)) {
                using(var ms=new MemoryStream(Download(s,status),false)) return Read(ms,session,status);
            }
            Check.That(s.EndsWith(".ndivmods",StringComparison.OrdinalIgnoreCase) && !s.StartsWith(@"\\")
                && File.Exists(s), "Choose a local .ndivmods file or paste an HTTPS link.");
            using(var file=File.OpenRead(s)) return Read(file,session,status);
        }
        public static Plan Read(Stream stream,Session session,Action<string> status,bool automatic=false) {
            status("Checking mods, load order and file contents…");
            Check.That(stream.Length<=MaxBytes && Check.Read(stream,Magic.Length,Magic.Length).SequenceEqual(Magic),
                "Ask the host for a valid .ndivmods package.");
            int size=BitConverter.ToInt32(Check.Read(stream,4,4),0);
            var catalog=Check.Decode<Catalog>(Check.Read(stream,size,MaxHeader));
            Check.That(catalog!=null,"The host manifest is empty.");
            catalog.Validate();
            Check.That(!automatic || !catalog.all, "Automatic sync supports data mods only.");
            Check.That(stream.Length-stream.Position==catalog.mods.Sum(m=>(long)m.size),"Package size mismatch. Try downloading again.");
            Plan plan=session.Compare(catalog);
            long budget=Check.MaxExpanded;
            foreach(var item in catalog.mods.Where(m=>m.size>0)) {
                status("Verifying "+item.id+" …");
                byte[] body=Check.Read(stream,item.size,Check.MaxPack);
                byte[] verified=Mods.Verified(item,body,ref budget);
                if(plan.needed.Contains(item)) item.Payload=verified;
            }
            return plan;
        }
    }
}
