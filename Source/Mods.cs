using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace WingSync {
    internal static class Check {
        public const string GameVersion = "0.7.12";
        public const int MiB = 1024 * 1024;
        public const int MaxPack = 256 * MiB, MaxExpanded = 512 * MiB, MaxCount = 128;
        public static readonly UTF8Encoding Utf8 = new UTF8Encoding(false,true);
        public static void That(bool valid, string why) {
            if (!valid) throw new InvalidDataException(why);
        }
        public static bool Id(string s) { return s != null && Regex.IsMatch(s, @"\A[a-z0-9_-]{1,96}\z"); }
        public static bool Digest(string s) { return s != null && Regex.IsMatch(s, @"\A[0-9a-f]{64}\z"); }
        public static string Hash(byte[] bytes) {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        public static byte[] Encode<T>(T data) {
            using (var ms = new MemoryStream()) {
                new DataContractJsonSerializer(typeof(T)).WriteObject(ms, data);
                return ms.ToArray();
            }
        }
        public static T Decode<T>(byte[] bytes) {
            using (var ms = new MemoryStream(bytes)) return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(ms);
        }
        public static byte[] Read(Stream src, long count, int limit) {
            That(count >= 0 && count <= limit, "Invalid data length.");
            var b = new byte[(int)count];
            for (int pos = 0; pos < b.Length;) {
                int n = src.Read(b,pos,b.Length-pos);
                if (n <= 0) throw new EndOfStreamException("Transfer incomplete. Try syncing again.");
                pos += n;
            }
            return b;
        }
        public static void Plain(string path) {
            That((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0, "Links and junctions are unsupported · " + path);
        }
        public static bool Exists(string p) { return File.Exists(p) || Directory.Exists(p); }
        public static void WriteNew(string path, byte[] bytes) {
            using (var f = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                f.Write(bytes,0,bytes.Length);
                f.Flush(true);
            }
        }
    }

    [DataContract]
    internal class Metadata {
        [DataMember] public string id {get;set;}
        [DataMember] public string name {get;set;}
        [DataMember] public string version {get;set;}
        [DataMember] public string game_version {get;set;}
    }

    [DataContract]
    internal class Item {
        [DataMember] public string id, version, digest;
        [DataMember] public string title;
        [DataMember] public bool data;
        [DataMember] public bool tsf;
        [DataMember] public bool restart;
        [DataMember] public int size;
        public byte[] Payload;
        public string PathOnDisk;
        public bool CanSend;
        public void Validate() {
            Check.That(title==null || title.Length<=140 && !title.Any(c=>Char.IsControl(c) || Char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format),"Invalid mod name.");
            Check.That(Check.Id(id) && Check.Digest(digest) && !String.IsNullOrEmpty(version)
                && version.Length <= 100 && !version.Any(c=>Char.IsControl(c) || Char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)
                && size >= 0 && size <= Check.MaxPack, "Invalid mod ID, version, size or checksum.");
            Check.That(size == 0 || id != "example_callsigns", "Bundled examples cannot be shared.");
        }
        public bool Same(Item other) {
            return other != null && id == other.id && version == other.version && digest == other.digest && data == other.data && tsf==other.tsf && restart==other.restart
                && (title==null || title==other.title);
        }
        public override string ToString() { return (String.IsNullOrEmpty(title)||title==id?id:title+" ("+id+")") + "  v" + version + (tsf?"   [TSF]":""); }
    }

    // Read individual entries only. Archive names never become destination paths.
    internal static class Mods {
        private sealed class Entry {
            public string name;
            public long length;
            public Func<Stream> open;
            public byte[] Bytes(int max) {
                using (var s = open()) {
                    byte[] bytes = Check.Read(s,length,max);
                    Check.That(s.ReadByte() == -1,"Unexpected file size · " + name);
                    return bytes;
                }
            }
        }
        private static void Name(string name) {
            Check.That(name.Length > 0 && name.Length <= 240 && !name.Contains('\\') && !name.Any(Char.IsControl)
                && name.Split('/').All(s => s != "" && s != "." && s != ".." && !s.EndsWith(".") && !s.EndsWith(" ")
                && s.IndexOfAny(Path.GetInvalidFileNameChars()) < 0), "Unsafe mod path · " + name);
        }
        private static void Folder(string folder, string prefix, List<Entry> entries, int depth, ref int nodes) {
            Check.That(depth <= 16, "Too many nested folders.");
            foreach (string path in Directory.EnumerateFileSystemEntries(folder)) {
                Check.That(++nodes <= 8192,"Too many mod files.");
                Check.Plain(path);
                string name = prefix + Path.GetFileName(path);
                Name(name);
                if (Directory.Exists(path)) Folder(path, name + "/", entries,depth+1, ref nodes);
                else entries.Add(new Entry {name=name,length=new FileInfo(path).Length,open=()=>File.OpenRead(path)});
            }
        }
        private static bool NativePatch(string name, string id) {
            return name.StartsWith("patches/" + id + "/data/",StringComparison.Ordinal)
                && name.EndsWith(".json",StringComparison.Ordinal);
        }
        private static bool Transferable(string name, string id) {
            return name == "mod.json" || name == "README.txt" || name == "CHANGELOG.txt"
                || (name.StartsWith("data/",StringComparison.Ordinal) && name.EndsWith(".json",StringComparison.Ordinal)) || NativePatch(name,id)
                || Regex.IsMatch(name,@"\Atsf/([a-z0-9_]{1,96})/(tsf\.json|\1\.glb)\z")
                || (name.StartsWith("assets/mods/" + id + "/",StringComparison.Ordinal)
                    && Regex.IsMatch(name, @"\.(wav|ogg|mp3)\z",RegexOptions.IgnoreCase));
        }
        private static Item Inspect(List<Entry> files, bool full, bool pack, bool incoming, ref long budget) {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            foreach (Entry e in files) {
                Name(e.name);
                Check.That(names.Add(e.name), "Duplicate mod path · " + e.name);
                Check.That(e.length >= 0 && e.length <= Check.MaxExpanded-total, "A mod exceeds 512 MiB uncompressed.");
                total += e.length;
            }
            Entry manifest = files.SingleOrDefault(f=>f.name == "mod.json");
            Check.That(manifest != null, "Missing mod.json at the package root.");
            byte[] metadata = manifest.Bytes(128*1024);
            var meta = Check.Decode<Metadata>(metadata.Take(3).SequenceEqual(new byte[]{239,187,191})
                ? metadata.Skip(3).ToArray() : metadata);
            Check.That(meta != null && Check.Id(meta.id),"Invalid ID in mod.json.");
            var item = new Item { id = meta.id, title=meta.name, version = meta.version, data = files.Any(f=>f.name.StartsWith("data/",StringComparison.OrdinalIgnoreCase) || NativePatch(f.name,meta.id)),
                restart=files.Any(f=>NativePatch(f.name,meta.id) || f.name.StartsWith("data/research/",StringComparison.Ordinal)),
                tsf=files.Any(f=>Regex.IsMatch(f.name,@"\Atsf/[a-z0-9_]{1,96}/tsf\.json\z")) };
            if (!full) return item;
            Check.That(total <= budget, "Selected mods exceed 512 MiB uncompressed.");
            budget -= total;
            Check.That(String.IsNullOrEmpty(meta.game_version) || meta.game_version=="0.7" || meta.game_version==Check.GameVersion,
                item.id + " does not target NDIV " + Check.GameVersion + ".");
            item.CanSend = item.id != "example_callsigns" && item.id != "example_equipment"
                && files.All(f=>Transferable(f.name,item.id));
            foreach (var f in files.Where(f=>f.name.StartsWith("tsf/",StringComparison.Ordinal))) {
                var parts=f.name.Split('/');
                if(parts.Length!=3 || !names.Contains("tsf/"+parts[1]+"/tsf.json") ||
                   !names.Contains("tsf/"+parts[1]+"/"+parts[1]+".glb")) item.CanSend=false;
            }
            Check.That(!incoming || item.CanSend, "Unsupported files in mod · " + item.id);
            // Stable content hash: ignore container format, compression level and timestamps.
            using (var index = new MemoryStream())
            using (var writer = new BinaryWriter(index,Check.Utf8,true))
            using (var output = new MemoryStream()) {
                bool write = pack && item.CanSend;
                using (var zip = write ? new ZipArchive(output,ZipArchiveMode.Create,true) : null) {
                    foreach (Entry e in files.OrderBy(x=>x.name,StringComparer.Ordinal)) {
                        byte[] b = e == manifest ? metadata : e.Bytes(Check.MaxExpanded);
                        if(write && e.name.EndsWith(".glb",StringComparison.Ordinal)) ValidateModel(b);
                        writer.Write(e.name);
                        writer.Write(b.Length);
                        writer.Write(Check.Hash(b));
                        if (write) {
                            var dest = zip.CreateEntry(e.name,CompressionLevel.Fastest);
                            using (var stream=dest.Open()) stream.Write(b,0,b.Length);
                            Check.That(output.Length <= Check.MaxPack, "Package too large.");
                        }
                    }
                }
                writer.Flush();
                item.digest = Check.Hash(index.ToArray());
                if (write) { item.Payload = output.ToArray(); item.size = item.Payload.Length; }
                item.Validate();
                return item;
            }
        }
        [DataContract]
        private class GlbRoot {
            [DataMember] public GlbSource[] buffers {get;set;}
            [DataMember] public GlbSource[] images {get;set;}
        }
        [DataContract]
        private class GlbSource { [DataMember] public string uri {get;set;} }
        private static void ValidateModel(byte[] bytes) {
            Check.That(bytes.Length>=24 && BitConverter.ToUInt32(bytes,0)==0x46546c67 && BitConverter.ToUInt32(bytes,4)==2
                && BitConverter.ToUInt32(bytes,8)==bytes.Length && BitConverter.ToUInt32(bytes,16)==0x4e4f534a,"Expected a TSF Builder GLB 2.0 file.");
            int n=BitConverter.ToInt32(bytes,12);
            Check.That(n>0 && n<=bytes.Length-20 && n<=16*Check.MiB,"Invalid GLB metadata length.");
            var json=Check.Decode<GlbRoot>(bytes.Skip(20).Take(n).ToArray());
            Check.That(json!=null && (json.buffers??new GlbSource[0]).Concat(json.images??new GlbSource[0])
                .All(x=>x!=null && x.uri==null),"TSF models must embed all buffers and images.");
        }
        private static Item Archive(Stream stream, bool full, bool pack, bool incoming, ref long budget) {
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, true)) {
                Check.That(zip.Entries.Count <= 8192,"Too many ZIP entries.");
                var entries = new List<Entry>();
                foreach (var e in zip.Entries) {
                    Check.That(((e.ExternalAttributes >> 16) & 0xf000) != 0xa000 &&
                        (e.ExternalAttributes & (int)FileAttributes.ReparsePoint)==0,"Links are not allowed inside a ZIP.");
                    if (e.FullName.EndsWith("/",StringComparison.Ordinal)) {
                        Name(e.FullName.Substring(0,e.FullName.Length-1));
                        Check.That(e.Length == 0,"Invalid directory entry.");
                        continue;
                    }
                    entries.Add(new Entry {name=e.FullName,length=e.Length,open=e.Open});
                }
                return Inspect(entries,full,pack,incoming,ref budget);
            }
        }
        public static Item Local(string path, bool full, bool pack, ref long budget) {
            Check.Plain(path);
            Item item;
            try {
                if (Directory.Exists(path)) {
                    var entries = new List<Entry>();
                    int nodes = 0;
                    Folder(path,"",entries,0,ref nodes);
                    item = Inspect(entries,full,pack,false,ref budget);
                } else {
                    using (var f = File.OpenRead(path)) item = Archive(f,full,pack,false,ref budget);
                }
            } catch(Exception e) { throw new InvalidDataException(Path.GetFileName(path) + " · " + e.Message,e); }
            item.PathOnDisk = path;
            return item;
        }
        public static byte[] Verified(Item expected, byte[] input, ref long budget) {
            // Repack incoming entries so an alternative ZIP parser cannot see extra, unexamined content.
            using (var ms = new MemoryStream(input,false)) {
                Item actual = Archive(ms,true,true,true,ref budget);
                Check.That(expected.Same(actual),"Files differ from the host manifest for " + expected.id);
                return actual.Payload;
            }
        }
        public static Dictionary<string,Item> Scan(string mods) {
            Check.Plain(mods);
            var result = new Dictionary<string,Item>();
            long budget = Check.MaxExpanded;
            foreach (string path in Directory.EnumerateFileSystemEntries(mods)) {
                if (Path.GetFileName(path).Equals("MODDING_KIT",StringComparison.OrdinalIgnoreCase)) continue;
                Check.Plain(path);
                if (Directory.Exists(path) ? !File.Exists(Path.Combine(path,"mod.json"))
                    : !path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)) continue;
                var m = Local(path,false,false,ref budget);
                Check.That(!result.ContainsKey(m.id),"Resolve duplicate local mods with ID " + m.id);
                result.Add(m.id,m);
            }
            return result;
        }
    }
}
