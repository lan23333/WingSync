"""Inspect the exact 0.7.12 import without loading game resources or executing their contents.
Read-only developer tool; Python >=3.10 and Node >=24 with native zstd.
This is not a general-purpose Godot format validator or trust enrollment mechanism.
"""
import sys, zipfile, re, json, struct, io, subprocess, pathlib, hashlib, collections, zlib
def require(x, why):
    if not x: raise ValueError(why)
NODE = """const b=require('node:fs').readFileSync(0),z=require('node:zlib'),u=i=>b.readUInt32LE(i),size=u(12),blk=u(8);
if(b.subarray(0,4).toString()!=='RSCC'||u(4)!==2||blk!==4096||!size||size>8*1024*1024)throw Error('RSCC header');
let n=1+Math.floor(size/blk),pos=16+n*4,blocks=[];for(let i=0;i<n;i++){let k=u(16+i*4);if(k>blk*2||pos+k>b.length-4)throw Error('frame');let a=z.zstdDecompressSync(b.subarray(pos,pos+k),{maxOutputLength:blk});if(a.length!==Math.min(blk,size-blk*i))throw Error('length');blocks.push(a);pos+=k;}if(pos!==b.length-4||b.subarray(pos).toString()!=='RSCC')throw Error('trailer');process.stdout.write(Buffer.concat(blocks));"""
class Reader:
    def __init__(self,b): self.b=b;self.i=0;self.strings=[];self.resources=[];self.deps=[]
    def take(self,n):
        require(0<=n<=len(self.b)-self.i,'bounds');self.i+=n;return self.b[self.i-n:self.i]
    def u(self): return struct.unpack('<I',self.take(4))[0]
    def q(self): return struct.unpack('<Q',self.take(8))[0]
    def string(self):
        b=self.take(self.u());require(b.endswith(b'\0') and b'\0' not in b[:-1],'invalid string');return b[:-1].decode()
    def count(self,limit=16384):
        n=self.u();require(n<=limit,'count exceeded');return n
    def val(self,depth=0):
        require(depth<16,'depth');k=self.u()
        if k==1:return None
        if k in (2,3):return self.u()
        if k in (5,44):return self.string()
        if k in (4,10,11,12,13,14,15,16,17,18,20,40,41,50):
            self.take({4:4,10:8,11:16,12:12,13:16,14:16,15:24,16:36,17:48,18:24,20:16,40:8,41:8,50:16}[k]);return ('num',k)
        if k==24:
            kind=self.u()
            if kind==0:return None
            require(kind in (2,3),'unsupported object ref');idx=self.u();require(idx<len(self.resources if kind==2 else self.deps),'bad object index');return ('ref',kind,idx)
        if k==26:
            d={}
            for _ in range(self.count()):
                key=self.val(depth+1);require(isinstance(key,str) and key not in d,'dictionary key');d[key]=self.val(depth+1)
            return d
        if k==30:return [self.val(depth+1) for _ in range(self.count())]
        if k==31:
            n=self.count(8<<20);self.take((n+3)//4*4);return ('bytes',n)
        if k==32:return [self.u() for _ in range(self.count(1<<18))]
        if k==34:return [self.string() for _ in range(self.count())]
        if k in (33,35,36,37,48,49,53):
            n=self.count(1<<19);self.take(n*{33:4,35:12,36:16,37:8,48:8,49:8,53:16}[k]);return ('array',k,n)
        raise ValueError('unrecognized Variant '+str(k)+' at '+str(self.i))
def inspect_scn(data, names, id):
    raw=subprocess.run(['node','-e',NODE],input=data,stdout=subprocess.PIPE,check=True,timeout=10).stdout
    r=Reader(raw)
    require([r.u() for _ in range(5)]in ([0,0,4,7,6],[0,0,4,8,6]) and r.string()=='PackedScene','unsupported resource version')
    require(r.q()==0 and r.u()==3,'header flags');r.q();require(not any(r.take(44)),'unexpected header')
    r.strings=[r.string() for _ in range(r.count())]
    for _ in range(r.count()):
        typ,path,uid=r.string(),r.string(),r.q()
        require(typ in ('Texture2D','CompressedTexture2D') and path.startswith('res://assets/mods/'+id+'/') and path[6:]+'.import' in names,'unresolved external dependency '+typ+' '+path)
        r.deps.append((typ,path,uid))
    r.resources=[(r.string(),r.q()) for _ in range(r.count())];require(r.resources,'empty scene')
    types,properties,node_types,node_props=set(),set(),set(),set()
    for i,(ident,off) in enumerate(r.resources):
        require(r.i==off,'resource offset');cls=r.string();types.add(cls)
        require(cls in ('ArrayMesh','StandardMaterial3D','PackedScene'),'unsupported class '+cls)
        d={}
        for j in range(r.count()):
            key=r.strings[r.u()];require(key not in d,'duplicate property');d[key]=r.val()
        require(d.get('script') is None, 'non-null script');properties.update(d)
        require(set(d)<=set(('resource_name script _bundled _surfaces albedo_texture albedo_color blend_shape_mode cull_mode metadata/_gltf_primary_texture_coord metallic roughness shadow_mesh').split()), 'unexpected saved property: '+str(set(d)))
        if cls=='PackedScene':
            require(i+1==len(r.resources) and '_bundled' in d,'unexpected PackedScene')
            bundle=d['_bundled'];names_,nodes=bundle['names'],iter(bundle['nodes']);require(bundle['conn_count']==0 and not bundle['conns'] and not bundle.get('editable_instances') and bundle.get('base_scene',-1)==-1,'complex scene')
            for _ in range(bundle['node_count']):
                parent,owner,ty,ni,instance,cp=[next(nodes) for _ in range(6)]
                cls_=names_[ty];node_types.add(cls_);require(cls_ in ('Node3D','MeshInstance3D') and instance==0xffffffff and cp<=128,'unsupported scene node '+cls_)
                for j in range(cp):
                    prop=names_[next(nodes)];idx=next(nodes);require(idx<len(bundle['variants']),'node property variant');require(prop in ('mesh','transform'), 'unexpected node property '+prop);node_props.add(prop)
                require(next(nodes)==0,'node groups')
            require(next(nodes,None) is None,'trailing node records')
    require(r.take(4)==b'RSRC' and r.i==len(raw),'unexpected resource trailer')
    return types,properties,node_types,node_props
IDS='a10c a97 a97m2b amws120 armory gws9 j11ac j36ac j36l jf120 mk57 oth1200 racks rail99 t94p3 type82 yf23ac'.split()
def dotnetstr(s):
    b=s.encode();n=len(b);prefix=bytearray()
    while n>=128:prefix.append((n&127)|128);n>>=7
    return bytes(prefix)+bytes((n,))+b
def inspect_zip(p):
    id=p.stem
    with zipfile.ZipFile(p) as z:
        infos=z.infolist();names=set(z.namelist())
        total=sum(i.file_size for i in infos)
        require(1<len(infos)<=32 and len(names)==len(infos) and total<=8<<20, 'review bounds')
        index=bytearray(); targets=set(); imports={}
        for n in sorted(names):
            require(re.fullmatch(r'[a-zA-Z0-9_./-]{1,200}',n) and all(v not in ('','.','..') for v in n.split('/')),n)
            b=z.read(n)
            index+=dotnetstr(n)+struct.pack('<I',len(b))+dotnetstr(hashlib.sha256(b).hexdigest())
            if n=='README.txt':continue
            if n.endswith('.json'):
                t=json.loads(b.decode('utf-8-sig'))
                if n=='mod.json':
                    require(t['id']==id and (t['game_version']=='0.7.12' or t['game_version']=='0.7' and t.get('version')=='4.1.6'),'manifest mismatch')
                else:
                    require(n.startswith(('data/','patches/'+id+'/data/')) or n=='tsf/'+id[5:]+'/tsf.json',n)
                    for path in re.findall(r'res://[^"\s]+',b.decode('utf-8-sig')):
                        require(path[6:] in names or path[6:]+'.import' in names,'unknown data dependency: '+path)
                    if id=='ndiv_a10c':
                        if t.get('cockpit')=='hide': t.pop('cockpit')
                        require(t=={'format':1,'id':'a10c','name':'A-10C Thunderbolt II','base':'f4','requires_tech':'xb_tsf_a10c'},'unexpected inherited model')
            elif n.endswith('.import'):
                require(n.startswith('assets/mods/'+id+'/') and b.endswith(b'\0'),'remap namespace')
                t=b[:-1].decode('utf-8').strip()
                # ConfigFile must contain only the reviewed inert remap dialect, not arbitrary keys/sections.
                require(re.fullmatch(r'\[remap\]\s+importer="(?:texture|scene)"\s+(?:importer_version=1\s+)?type="(?:CompressedTexture2D|PackedScene)"\s+uid="uid://[a-z0-9]+"\s+path="res://[^"\n]+"\s*(?:metadata=\{\s*"vram_texture": false\s*\}\s*generator_parameters=\{\s*"md5": "[a-f0-9]{32}"\s*\})?',t),n+' invalid remap')
                dst=re.search(r'path="res://([^"]+)"',t)[1];stem=n.split('/')[-1][:-7];ending='scn' if n.endswith('.glb.import') else 'ctex'
                require(re.fullmatch(r'\.godot/imported/'+re.escape(stem)+r'-[a-f0-9]{32}\.'+ending,dst) and dst in names and dst not in targets,'remap destination')
                targets.add(dst);imports[n[:-7]]=dst
            elif n.endswith('.scn'):
                inspect_scn(b,names,id)
            elif n.endswith('.ctex'):
                require(b[:4]==b'GST2' and len(b)>=56,'GST2');ver,w,h=struct.unpack_from('<III',b,4)
                require(ver==1 and 0<w<=2048 and 0<h<=2048 and b[36:40]==b'\2\0\0\0','unsupported CTEX')
                nw,nh,mips=struct.unpack_from('<HHI',b,40);require((w,h)==(nw,nh) and mips<=12,'CTEX mipmap')
                pos=52
                for _ in range(mips+1):
                    size=struct.unpack_from('<I',b,pos)[0];pos+=4;chunk=b[pos:pos+size];pos+=size
                    require(len(chunk)==size and size>=16 and chunk[:4]==b'RIFF' and chunk[8:12]==b'WEBP' and struct.unpack_from('<I',chunk,4)[0]+8==size,'non-WebP mip')
                require(pos==len(b),'CTEX trailer')
            elif n.endswith('.tscn'):
                require(n.startswith('mod_assets/'+id+'/'),'scene namespace')
                t=b.decode('utf-8-sig');heads=set(re.findall(r'^\[(\w+)',t,re.M))
                require(heads<=set('gd_scene node sub_resource'.split()) and not re.search(r'ext_resource|res://|uid://|user://|script\s*=|instance\s*=|Object\(',t,re.I),'nonlocal scene feature')
                require(set(re.findall(r'^\[.*? type="([^"]+)"',t,re.M))<=set('CylinderMesh MeshInstance3D ArrayMesh BoxMesh Node3D StandardMaterial3D'.split()),'scene class')
                require(set(re.findall(r'^(\w[\w/:]*)\s*=',t,re.M))<=set('_surfaces albedo_color cull_mode material_override mesh metallic position roughness size transform bottom_radius height radial_segments rotation top_radius'.split()),'scene properties')
                require(set(re.findall(r'(?<!\w)([A-Za-z_]\w*)\(',t))<=set('AABB Color PackedByteArray SubResource Transform3D Vector3 Vector4'.split()),'scene constructors')
                require(set(re.findall(r'SubResource\("([^"]+)"\)',t))<=set(re.findall(r'^\[sub_resource[^\]]* id="([^"]+)"',t,re.M)),'missing subresource')
            elif n.endswith('.png'):
                require(n=='tsf/t94p3/body.png' and b[:8]==b'\x89PNG\r\n\x1a\n','unexpected PNG')
                pos=8;tags=[]
                while pos<len(b):
                    size=struct.unpack_from('>I',b,pos)[0];tag=b[pos+4:pos+8];chunk=b[pos+8:pos+8+size];pos+=size+12
                    require(pos<=len(b) and struct.unpack_from('>I',b,pos-4)[0]==zlib.crc32(tag+chunk) and tag in (b'IHDR',b'IDAT',b'IEND',b'sRGB',b'pHYs',b'gAMA',b'tEXt',b'cHRM'),'PNG chunk')
                    if tag==b'IHDR':require(len(chunk)==13 and struct.unpack_from('>II',chunk)==(1024,1024),'PNG dimensions')
                    tags.append(tag)
                require(tags[0]==b'IHDR' and tags[-1]==b'IEND' and b'IDAT' in tags,'PNG structure')
            elif n.endswith('.glb'):
                require(n=='tsf/t94p3/t94p3.glb' and b[:4]==b'glTF' and struct.unpack_from('<II',b,4)==(2,len(b)),'GLB header')
                length,tag=struct.unpack_from('<II',b,12);require(tag==0x4e4f534a and 0<length<=len(b)-20,'GLB JSON')
                t=json.loads(b[20:20+length]);require(all('uri' not in x for x in t.get('buffers',[])+t.get('images',[])),'external GLB URI')
            elif n.endswith('.wav'):
                require(n.startswith('assets/mods/'+id+'/') or id=='ndiv_armory' and re.fullmatch('audio/sfx/slug120b_[123]\\.wav',n),'audio paths')
                require(b[:4]==b'RIFF' and b[8:12]==b'WAVE' and struct.unpack_from('<I',b,4)[0]+8==len(b),'WAVE format')
            else:raise ValueError('unrecognized file '+n)
        require(targets=={n for n in names if n.startswith('.godot/')},'unclaimed imported resource')
        return hashlib.sha256(index).hexdigest(),total,len(names)
def main():
    root=pathlib.Path(sys.argv[1])
    for suffix in (IDS if len(sys.argv)==2 else sys.argv[2:]):
        id='ndiv_'+suffix
        digest,size,entries=inspect_zip(root/(id+'.zip'))
        print(id,digest,size,entries)
if __name__=='__main__': main()
