extends Node
# Native multi-process test, only synthetic loopback hosts. Test environment inherited by the helper.
var wing
var failed := false
var evidence := ""

func check(ok: bool, title: String):
    print("RESTART SWITCH ", "PASS " if ok else "FAIL ", title)
    if not ok: failed=true

func mark(name: String):
    var f=FileAccess.open(evidence.path_join(name),FileAccess.WRITE)
    if f:
        f.store_string("FAIL" if failed else "PASS")
        f.close()

func wait_menu() -> bool:
    for n in range(120):
        wing=get_node_or_null("/root/WingSync")
        if wing!=null and is_instance_valid(wing.browser) and not wing.resume_pending: return true
        await get_tree().create_timer(0.1).timeout
    return false

func active_version() -> String:
    for m in wing.mods.active:
        if m.id=="local_layer": return str(m.version)
    return ""

func wait_preview() -> bool:
    for n in range(130):
        if is_instance_valid(wing.review): return true
        await get_tree().create_timer(0.1).timeout
    return false

func _ready():
    call_deferred("run")

func run():
    evidence=OS.get_environment("WING_RESTART_SWITCH_TEST")
    if evidence.is_empty(): get_tree().quit(2);return
    if not await wait_menu():
        check(false,"menu ready");mark("failed");get_tree().quit(1);return
    if wing.clean_restored:
        check(not wing.resumed and wing.prepared.is_empty() and not FileAccess.file_exists(wing.base.path_join("Data/active.json")),"clean restart has no stale prepared target or journal")
        check(active_version()=="1","native startup restored exact original local version")
        wing._before_join("127.0.0.2",18002,"","Host B",0,null,true)
        check(await wait_preview(),"new B receives a fresh preview (not auto-approved)")
        if is_instance_valid(wing.review):
            wing._decide(false)
            for n in range(60):
                if wing.token.is_empty(): break
                await get_tree().create_timer(0.1).timeout
            check(wing.token.is_empty() and active_version()=="1","cancel B retains original startup version")
        mark("clean");get_tree().quit(1 if failed else 0);return
    if wing.resumed:
        check(active_version()=="2" and FileAccess.file_exists(wing.base.path_join("Data/active.json")),"A native restart loaded host version")
        check(wing.prepared==["127.0.0.1",18001],"Sync Mod prepare identity bound to A")
        wing._before_join("127.0.0.2",18002,"","Host B",0,null,true)
        check(is_instance_valid(wing.recovery_dialog) and wing.token.is_empty(),"B first asks to restore A with no B transfer")
        if not is_instance_valid(wing.recovery_dialog): mark("failed");get_tree().quit(1);return
        wing._dismiss_recovery()
        check(active_version()=="2" and FileAccess.file_exists(wing.base.path_join("Data/active.json")),"cancelling recovery keeps A intact")
        wing._before_join("127.0.0.2",18002,"","Host B",0,null,true)
        check(wing._can_auto_restore(),"original controller can restore and restart")
        mark("resumed")
        wing._confirm_recovery()
        return
    check(active_version()=="1","original native startup version loaded")
    wing._before_join("127.0.0.1",18001,"","Host A",0,null,true)
    check(await wait_preview(),"A preview is shown before restart")
    if not is_instance_valid(wing.review): mark("failed");get_tree().quit(1);return
    mark("initial")
    wing._decide(true)