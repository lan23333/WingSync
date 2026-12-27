extends RefCounted
# Only paths with a known, reversible refresh strategy may be changed.
# Never mount a downloaded pack. Extract validated JSON into a fresh local layer.
var mods
var pilots
var equipment
var boot := []
var layers := []
var originals := {}
var generated := []
var temporary_zips := []
var fault := ""
var chinese := false
var root: String
const CALLS := "data/player_callsigns.json"
const LIMIT := 16*1024*1024
const FILE_LIMIT := 2048
const MOD_LIMIT := 32

func _t(english: String, zh: String) -> String:
    return zh if chinese else english

func setup(tree: SceneTree):
    root = OS.get_executable_path().get_base_dir().path_join("ModSync/Data")
    mods = tree.root.get_node("Mods")
    pilots = tree.root.get_node("Pilots")
    boot = mods.active.duplicate(true)
    for info in ProjectSettings.get_global_class_list():
        if str(info.get("class"))=="Equipment":
            equipment = load(info.path)
            break

func _permitted(p: String, id: String) -> bool:
    if p==CALLS: return true
    if not p.ends_with(".json") or p.contains("\\") or p.contains(":") or p.contains("..") or p.contains("//"): return false
    if p.begins_with("data/custom_missions/"+id+"/"): return true
    return p.get_base_dir() in ["data/equipment/guns","data/equipment/shields"]

func _fail(reason: String) -> Dictionary:
    fault = reason
    return {}

func read_layer(source: String, expected: String, byte_budget:=LIMIT, file_budget:=FILE_LIMIT) -> Dictionary:
    if not source.is_absolute_path() or not FileAccess.file_exists(source) and not DirAccess.dir_exists_absolute(source):
        return _fail(_t("Mod file missing.","找不到 MOD 文件。"))
    var folder := DirAccess.dir_exists_absolute(source)
    var meta := {}
    if folder:
        if not source.begins_with(mods.dir+"/"): return _fail(_t("Invalid mod folder.","文件夹位置无效。"))
        for found in mods.found:
            if found.file==source: meta=found.duplicate(true)
    elif not source.to_lower().ends_with(".zip"): return _fail(_t("Choose a ZIP or folder mod.","只支持普通 ZIP 和文件夹 MOD。"))
    var result: String = mods.scan(source)
    if not result.is_empty(): return _fail(_t("NDIV rejected the mod. ","游戏校验失败：")+result)
    if not folder: meta = mods.read_manifest(source)
    if not meta.get("ok",false) or meta.id!=expected or not mods.version_ok(meta.game_version):
        return _fail(_t("Invalid manifest or incompatible game version.","清单无效或游戏版本不符。"))
    for m in boot:
        if m.id==meta.id: return _fail(_t("This mod loaded at startup. Restart to replace it.","启动时已加载这个 ID，需要重启后替换。"))
    var archive := ZIPReader.new()
    if not folder and archive.open(source)!=OK: return _fail(_t("Could not open the mod.","无法打开 MOD。"))
    var payload := {}
    var amount := 0
    var paths: PackedStringArray=mods.files_of(meta) if folder else archive.get_files()
    for path in paths:
        if path.ends_with("/") or path in ["mod.json","README.txt","CHANGELOG.txt"]: continue
        if not _permitted(path,meta.id) or payload.has(path): return _fail(_t("Restart required for ","此文件需重启：")+path)
        if payload.size()>=file_budget: return _fail(_t("Restart required: too many live files (2,048 per session).","需要重启：热加载会话最多 2,048 个文件。"))
        var bytes := FileAccess.get_file_as_bytes(source.path_join(path)) if folder else archive.read_file(path)
        amount += bytes.size()
        if amount>byte_budget: return _fail(_t("Restart required: live data exceeds 16 MiB per session.","需要重启：热加载数据超过每会话 16 MiB。"))
        var json = JSON.parse_string(bytes.get_string_from_utf8().trim_prefix("\ufeff"))
        if not json is Dictionary: return _fail(_t("Invalid JSON object in ","不是有效的 JSON 对象：")+path)
        if path==CALLS and not json.get("groups") is Array: return _fail(_t("The callsign list needs a groups field.","呼号表缺少 groups。"))
        payload[path]=bytes
    if not folder: archive.close()
    if payload.is_empty(): return _fail(_t("This mod has no data that can load live.","没有可热加载的数据。"))
    meta.loaded=true
    return {"meta":meta,"payload":payload}

func _refresh(paths: Dictionary):
    var gear := false
    for p in paths:
        if p.begins_with("data/equipment/"): gear=true
    if paths.has(CALLS):
        pilots.get_script().set("_curated",[])
        pilots.curated_groups()
    if gear:
        equipment.set("_loaded",false)
        equipment.set("_items",{"guns":{},"shields":{}})
        equipment.set("_order",{"guns":[],"shields":[]})
        equipment.set("_hash_text","")
        equipment.set("_snd",{})
        equipment.set("_at","")
        equipment.wire()
    # Invalidate the cached value only. The game computes the new key itself.
    mods.set("_mp_key","?")
    mods.mp_key()

func _content(stack: Array) -> Dictionary:
    var files := {}
    for item in stack: files.merge(item.payload,true)
    return files

func _write(target: Dictionary) -> bool:
    if target.is_empty(): return true
    var filename := root.path_join("wing-delta-"+Crypto.new().generate_random_bytes(16).hex_encode()+".pck")
    var pack := PCKPacker.new()
    if pack.pck_start(filename)!=OK: return false
    generated.append(filename)
    for path in target:
        var code: int
        if target[path]==null:
            code=pack.add_file_removal("res://"+path)
        else:
            code=pack.add_file_from_buffer("res://"+path,target[path])
        if code!=OK: return false
    if pack.flush()!=OK: return false
    if not ProjectSettings.load_resource_pack(ProjectSettings.globalize_path(filename),true): return false
    for path in target:
        if target[path]==null:
            if FileAccess.file_exists("res://"+path): return false
        elif FileAccess.get_file_as_bytes("res://"+path)!=target[path]: return false
    return true

func apply(next: Array) -> bool:
    fault=""
    var files := 0
    var bytes := 0
    for item in next:
        files+=item.payload.size()
        for data in item.payload.values(): bytes+=data.size()
    if files>FILE_LIMIT or bytes>LIMIT or next.size()>MOD_LIMIT:
        fault=_t("Restart required: the session supports 32 mods, 2,048 files or 16 MiB live.","需要重启：热加载会话上限为 32 个 MOD、2,048 个文件及 16 MiB。")
        return false
    var data := _content(next)
    var previous := _content(layers)
    var touched := previous.duplicate()
    touched.merge(data,true)
    if touched.is_empty(): return true
    var total := 0
    for p in touched:
        if p.begins_with("data/equipment/") and not is_instance_valid(equipment):
            fault=_t("Could not refresh equipment.","游戏装备表无法刷新。")
            return false
        if not originals.has(p):
            originals[p]=FileAccess.get_file_as_bytes("res://"+p) if FileAccess.file_exists("res://"+p) else null
        if not previous.has(p): previous[p]=originals[p]
        if not data.has(p): data[p]=originals[p]
        if data[p]!=null: total+=data[p].size()
    if total>LIMIT:
        fault=_t("The session limit is 32 mods or 16 MiB of data.","超出热加载容量。")
        return false
    if not _write(data):
        fault=_t("Could not load the mod. Previous setup restored.","未能挂载，已恢复上一个状态。") if _write(previous) else _t("Could not restore the previous setup. Restart NDIV.","挂载失败，请重启游戏。")
        return false
    mods.active.assign(boot)
    for item in next: mods.active.append(item.meta)
    _refresh(touched)
    layers=next.duplicate()
    return true

func index(id: String) -> int:
    for i in layers.size():
        if layers[i].meta.id==id: return i
    return -1

func toggle(item: Dictionary) -> bool:
    var next=layers.duplicate()
    var i:=index(item.id)
    if i!=-1: next.remove_at(i)
    else:
        var layer:=read_layer(item.file,item.id)
        if layer.is_empty(): return false
        next.append(layer)
    return apply(next)

func remote(items: Array, token: String) -> bool:
    var next: Array=[]
    var bytes_left:=LIMIT
    var files_left:=FILE_LIMIT
    if items.size()>MOD_LIMIT: return false
    for i in items.size():
        if items[i] is Dictionary and items[i].get("path","")=="":
            temporary_zips.append(root.path_join("wing-"+token+"-"+str(i)+".zip"))
    for i in items.size():
        var info=items[i]
        if not info is Dictionary or not info.get("id") is String: return false
        var path: String=info.get("path","")
        if path=="":
            path=root.path_join("wing-"+token+"-"+str(i)+".zip")
        elif not path.begins_with(mods.dir+"/"): return false
        var layer:=read_layer(path,info.id,bytes_left,files_left)
        if layer.is_empty(): return false
        files_left-=layer.payload.size()
        for data in layer.payload.values(): bytes_left-=data.size()
        next.append(layer)
    return apply(next)

func move_layer(id: String, delta: int) -> bool:
    var i := index(id)
    if i<0 or i+delta<0 or i+delta>=layers.size(): return false
    var next := layers.duplicate()
    var entry = next.pop_at(i)
    next.insert(i+delta,entry)
    return apply(next)

func conflicts() -> Dictionary:
    var owners := {}
    var result := {}
    for item in mods.active:
        for p in mods.files_of(item):
            if not str(p).begins_with("data/"): continue
            if not owners.has(p): owners[p]=[]
            owners[p].append(item.id)
    for p in owners:
        var ids: Array=owners[p]
        if ids.size()<2: continue
        for id in ids:
            result[id]=str(result.get(id,""))+str(p)+"   →   "+str(ids.back())+"\n"
    return result

func reset() -> bool:
    return layers.is_empty() or apply([])

func finish():
    for path in generated+temporary_zips:
        if FileAccess.file_exists(path):
            DirAccess.remove_absolute(ProjectSettings.globalize_path(path))
