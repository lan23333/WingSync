extends Node
# Isolated native test: real LiveMods engine, fake native Join callback to avoid network.
var failures := 0
var calls := 0
var selected := []
var observed_layers := []
var wing

func check(ok: bool, title: String):
    print("LOBBY SWITCH ", "PASS " if ok else "FAIL ", title)
    if not ok: failures+=1

func capture(host,port,_password,_label,_local_port,_via):
    calls+=1
    selected=[host,port]
    observed_layers=[]
    for layer in wing.live.layers:
        observed_layers.append(layer.meta.id)

func _ready():
    call_deferred("run")

func run():
    if OS.get_environment("WING_LOBBY_SWITCH_TEST")!="1":
        get_tree().quit(2)
        return
    for n in range(100):
        wing=get_node_or_null("/root/WingSync")
        if wing!=null and is_instance_valid(wing.browser): break
        await get_tree().create_timer(0.1).timeout
    if wing==null or not is_instance_valid(wing.browser) or wing.live==null:
        check(false,"native WingSync/menu initialized")
        get_tree().quit(1)
        return
    wing.original=capture
    if OS.get_environment("WING_FINAL_LOBBY_TEST")=="1":
        var cosmetic:=false
        for mod in wing.mods.active:
            if mod.id=="cosmetic_only": cosmetic=true
        check(cosmetic and wing._active_ids(wing.mods.active)=="ids:" and wing._check_startup(),"independent cosmetic remains active but excluded from strict startup ids")
    var local=wing.live.read_layer(wing.mods.dir.path_join("local-layer"),"local_layer")
    var host=wing.live.read_layer(wing.mods.dir.path_join("host-layer"),"host_layer")
    if local.is_empty() or host.is_empty():
        check(false,"native synthetic layers load: "+wing.live.fault)
        get_tree().quit(1)
        return
    check(wing.live.apply([local]),"user local session layer applied")
    wing.saved_layers=wing.live.layers.duplicate()
    check(wing.live.apply([host]),"previous host A layer applied")
    wing.prepared=["room-a.invalid",18000]
    wing._before_join("room-b.invalid",18001,"","",0,"relay-fixture")
    check(calls==1 and selected==["room-b.invalid",18001] and observed_layers==["local_layer"],"rapid A prepared to B relay restores exact local layer before native join")
    check(wing.prepared.is_empty() and wing.saved_layers.is_empty(),"prepared identity and snapshot cleared")
    # Recreate a direct A sync & join that has already returned offline.
    wing.saved_layers=[local]
    check(wing.live.apply([host]),"host A applied for leave test")
    wing.following=true
    wing.joined_at=Time.get_ticks_msec()-9000
    var before:=calls
    wing._before_join("room-b.invalid",18001,"","",0,"relay-fixture")
    check(calls==before+1 and observed_layers==["local_layer"] and not wing.following,"leaving A then choosing B restores before native join, even before poll")
    # Outstanding native attempt: block rapid next join while old join is in-flight.
    wing.saved_layers=[local]
    check(wing.live.apply([host]),"host A applied for pending test")
    wing.following=true
    wing.joined_at=Time.get_ticks_msec()
    before=calls
    wing._before_join("room-b.invalid",18001,"","",0,"relay-fixture")
    check(calls==before and wing.live.layers[0].meta.id=="host_layer","rapid B during unresolved native A attempt is blocked")
    wing.joined_at=Time.get_ticks_msec()-9000
    wing._restore_layers()
    # A matching prepared destination still uses the original native join.
    wing.saved_layers=[local]
    check(wing.live.apply([host]),"prepared matching A layer applied")
    wing.prepared=["room-a.invalid",18000]
    before=calls
    wing._before_join("room-a.invalid",18000,"","",0,null)
    check(calls==before+1 and selected==["room-a.invalid",18000] and observed_layers==["host_layer"] and wing.prepared.is_empty(),"exact prepared host uses native join once")
    wing.joined_at=Time.get_ticks_msec()-9000
    # Deliberately invalid oversized prior stack makes the real LiveMods.restore fail before writes.
    var oversized: Array=[]
    for n in range(33): oversized.append(local)
    wing.saved_layers=oversized
    before=calls
    wing._before_join("room-b.invalid",18001,"","",0,"relay-fixture")
    check(calls==before and wing.restore_failed and wing.live.layers[0].meta.id=="host_layer","failed restoration refuses new host without discarding snapshot")
    wing.saved_layers=[local]
    check(wing._restore_layers() and not wing.restore_failed,"restoration can safely retry without stale state")
    # Restarted session must not delegate a new native join behind review.
    wing.resumed=true
    before=calls
    wing._before_join("room-b.invalid",18001,"","",0,"relay-fixture")
    check(calls==before,"resumed journal session cannot silently join another host")
    check(wing.live.layers[0].meta.id=="local_layer","restart recovery prompt leaves layers untouched")
    if wing.has_method("_dismiss_recovery"): wing._dismiss_recovery()
    wing.resumed=false
    wing.live.reset()
    print("LOBBY SWITCH COMPLETE failures=",failures)
    get_tree().quit(0 if failures==0 else 1)