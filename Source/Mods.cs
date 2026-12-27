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
        public const string GameVersion = "0.7.12", WingVersion = "0.4.6-preview";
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
        public static byte[] Read(Stream src, long count, int limit, Action<int> received=null) {
            That(count >= 0 && count <= limit, "Invalid data length.");
            var b = new byte[(int)count];
            for (int pos = 0; pos < b.Length;) {
                int n = src.Read(b,pos,received==null?b.Length-pos:Math.Min(65536,b.Length-pos));
                if (n <= 0) throw new EndOfStreamException("Transfer incomplete. Try syncing again.");
                pos += n;
                if(received!=null) received(n);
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
        // Exact data-only builds, never host-provided trust. Hash includes every canonical path, size and byte.
        // See audit/native_assets.py. Do not add a generic .scn/.tscn/.import/.godot rule.
        sealed class AssetBuild {
            public readonly string digest; public readonly int bytes, count;
            public AssetBuild(string hash,int len,int entries){digest=hash;bytes=len;count=entries;}
        }
        static readonly Dictionary<string,AssetBuild> KnownAssetBuilds=new Dictionary<string,AssetBuild>(StringComparer.Ordinal){
            {"ndiv_a10c",new AssetBuild("787efc83370ae8e3d32cceb16df213315273d7d0b2ad3410fe064bc9aa2e0c6f",1720,3)},
            {"ndiv_a97",new AssetBuild("511c9937fefa78394058148a2f7bb807c13d77634b55d185a8dc9f2c3f13aaf8",887575,7)},
            {"ndiv_a97m2b",new AssetBuild("ea8c6e0bd3252eb8e950634b7e1b0b8123d925879f155ad4b1855b83d702e318",713951,7)},
            {"ndiv_amws120",new AssetBuild("92a5145123f9e6185bf7afae684945d867c3d27df45bc67c504a15ed98193300",226166,5)},
            {"ndiv_armory",new AssetBuild("8dbbaec40c456b2c44c468c0516b80cf5cd5af2b60279b7dda03f4553f1c56d7",353786,10)},
            {"ndiv_gws9",new AssetBuild("a76edc1d808e811f6005e33c2c46206da737d1979fff5170a28f18f83ad15457",947033,7)},
            {"ndiv_j11ac",new AssetBuild("a5836f37934be8c317073d0914b97d13321b027418adb1c371f3f607f29b037d",115504,7)},
            {"ndiv_j36ac",new AssetBuild("5d0d702aabcf0a0dfffbd84f3b92809924a06e1974a77b6f02b87c5d3dda5637",117016,7)},
            {"ndiv_j36l",new AssetBuild("68b8ed49b533469d401ec8208cf1d35f46bb20f9c9e210860bcdaa0aeec150d3",210967,8)},
            {"ndiv_jf120",new AssetBuild("86f238d7b81ee76468df267d7db42ca708645588e0a0f42eba550f54bd9df3dd",754897,7)},
            {"ndiv_mk57",new AssetBuild("a5bfec68ca89b8969ccc6142aea7275a79a6cc8ed076453e1d63e14ccc6fd1e9",1197806,8)},
            {"ndiv_oth1200",new AssetBuild("361e3b809dd637233171abe9c7f27d93c9593f5bd3c3bd34dd86847e803f73ef",373347,8)},
            {"ndiv_racks",new AssetBuild("b722a1acd7f790ff28cbed8185110926bb1b4bdcd38671e6d2398d6c07713efc",2562774,18)},
            {"ndiv_rail99",new AssetBuild("9ddeb7fdc0e3f54cdc78cfd783218b6f6cc295d9a8ab8d0bb34aa90fe92a1942",305198,8)},
            {"ndiv_t94p3",new AssetBuild("2600b65737d09e8fdd60997eb7f9ede90ebbfadf84f4428fdd0ad580f8452b54",2493771,5)},
            {"ndiv_type82",new AssetBuild("ec64900262bbed7fe5dc685e72dc72737c86c4d709bf7bc075d5e28798a7ef39",918979,7)},
            {"ndiv_yf23ac",new AssetBuild("126353734568fc6ae33a97731ddb02d1fd28585b4e6a2098eef2e75763e5864e",1514732,7)}
        };
        // Distinct original v4.1.6 packages. Never treat a re-packed native port as the author's release.
        static readonly Dictionary<string,AssetBuild> OfficialAssets416=new Dictionary<string,AssetBuild>(StringComparer.Ordinal){
            {"ndiv_a10c",new AssetBuild("a172c88146496f57301f7cb661e5707767e671748e601dd1dddcebdfefaf9266",1675,3)},
            {"ndiv_amws120",new AssetBuild("922260507dcb74ec308666431dbd99fe4ef310ba9548982ac8ad7a7dce22ef8d",226100,5)},
            {"ndiv_armory",new AssetBuild("af16945254d58d273e6fcbdde9f065b0957943bf942b3ed87e55f5898a977f8b",354331,11)},
            {"ndiv_racks",new AssetBuild("8570f2f3d1f33259b893448712cc3fda8c78257840c126e251d2b8275ee9d57c",2562708,18)}
        };
        static bool ReviewedPath(string path,string id) {
            if(Transferable(path,id)) return true;
            if(path=="tsf/t94p3/body.png") return id=="ndiv_t94p3";
            if(id=="ndiv_armory" && Regex.IsMatch(path,@"\Aaudio/sfx/slug120b_[123]\.wav\z")) return true;
            if((id=="ndiv_armory" || id=="ndiv_racks") && Regex.IsMatch(path,@"\Amod_assets/"+id+@"/[a-z0-9_]+\.tscn\z")) return true;
            string stem=id.Substring(5);
            return Regex.IsMatch(path,@"\Aassets/mods/"+id+"/"+stem+@"(?:\.glb|_[A-Za-z0-9_-]+\.png)\.import\z")
                || Regex.IsMatch(path,@"\A\.godot/imported/"+stem+@"(?:\.glb-[a-f0-9]{32}\.scn|_[A-Za-z0-9_-]+\.png-[a-f0-9]{32}\.ctex)\z");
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
            AssetBuild reviewed=null;
            bool maybeReviewed = !item.CanSend &&
                ((meta.game_version==Check.GameVersion && KnownAssetBuilds.TryGetValue(item.id,out reviewed)) ||
                 (meta.game_version=="0.7" && meta.version=="4.1.6" && OfficialAssets416.TryGetValue(item.id,out reviewed)))
                && total==reviewed.bytes && files.Count==reviewed.count && files.All(f=>ReviewedPath(f.name,item.id));
            Check.That(!incoming || item.CanSend || maybeReviewed, "Unsupported files in mod · " + item.id);
            // Stable content hash: ignore container format, compression level and timestamps.
            using (var index = new MemoryStream())
            using (var writer = new BinaryWriter(index,Check.Utf8,true))
            using (var output = new MemoryStream()) {
                bool write = pack && (item.CanSend || maybeReviewed);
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
                if(maybeReviewed && String.Equals(item.digest,reviewed.digest,StringComparison.Ordinal)) {
                    item.CanSend=true;
                    item.restart=true; // imported visuals and inherited models must use native startup registration.
                }
                Check.That(!incoming || item.CanSend,"Unrecognized reviewed asset build for " + item.id);
                if (write && item.CanSend) { item.Payload = output.ToArray(); item.size = item.Payload.Length; }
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
