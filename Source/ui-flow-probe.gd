extends Node

var evidence := ""
var failures := 0

func _ready():
    get_tree().root.gui_embed_subwindows=true
    evidence=OS.get_environment("WING_UI_CAPTURE")
    call_deferred("run")

func check(ok: bool, message: String):
    print("UI FLOW ", "PASS " if ok else "FAIL ",message)
    if not ok: failures+=1

func button(root: Node, titles: Array) -> Button:
    if root is Button and root.is_visible_in_tree() and titles.has(root.text.strip_edges()): return root
    for c in root.get_children(true):
        var found=button(c,titles)
        if found!=null: return found
    return null

func take(name: String):
    await get_tree().process_frame
    await RenderingServer.frame_post_draw
    var image=get_tree().root.get_texture().get_image()
    if not image.is_empty() and evidence!="":
        image.save_png(evidence.path_join(name+".png"))

func run():
    var wing=get_node_or_null("/root/WingSync")
    var mode=OS.get_environment("WING_UI_FLOW")
    if evidence.is_empty() or not mode in ["success","cancel","broken"]:
        print("UI FLOW requires a disposable marked test configuration")
        get_tree().quit(2)
        return
    for i in range(80):
        if wing!=null and is_instance_valid(wing.browser): break
        await get_tree().create_timer(0.1).timeout
    if wing==null or not is_instance_valid(wing.browser):
        check(false,"native hooks")
        get_tree().quit(1)
        return
    await get_tree().create_timer(0.6).timeout
    var intro=button(get_tree().root,["MAIN MENU"])
    if is_instance_valid(intro): intro.pressed.emit()
    var crash=button(get_tree().root,["NO THANKS"])
    if is_instance_valid(crash): crash.pressed.emit()
    await get_tree().create_timer(0.4).timeout
    var zh=wing.chinese

    wing._open_sheet()
    await get_tree().create_timer(0.30).timeout
    var language=button(wing.sheet,["English"] if zh else ["简体中文"])
    check(is_instance_valid(language),"language control visible")
    if language!=null:
        language.pressed.emit()
        await get_tree().create_timer(0.35).timeout
        check(wing.chinese!=zh,"language preference changes")
        language=button(wing.sheet,["简体中文"] if zh else ["English"])
        if language!=null:
            language.pressed.emit()
            await get_tree().create_timer(0.35).timeout
        check(wing.chinese==zh,"original language restored")
    await take("01-f8")

    wing._sharing_options()
    await get_tree().create_timer(0.25).timeout
    var path=wing.base.path_join("Data/share.txt")
    var before=FileAccess.file_exists(path)
    wing.share_enabled.button_pressed=not before
    await take("02-host-sharing")
    button(wing.share_dialog,["Cancel","取消"]).pressed.emit()
    await get_tree().create_timer(0.2).timeout
    check(FileAccess.file_exists(path)==before,"cancel host choice changes nothing")
    wing._sharing_options()
    await get_tree().create_timer(0.25).timeout
    wing.share_enabled.button_pressed=true
    button(wing.share_dialog,["Save","保存授权"]).pressed.emit()
    await get_tree().create_timer(0.2).timeout
    check(FileAccess.file_exists(path),"save host choice writes only preference while offline")
    wing._sharing_options()
    await get_tree().create_timer(0.25).timeout
    wing.share_enabled.button_pressed=false
    button(wing.share_dialog,["Save","保存授权"]).pressed.emit()
    await get_tree().create_timer(0.2).timeout
    check(not FileAccess.file_exists(path),"disabling sharing clears preference")
    wing.sheet.hide()

    # Red/green test for a disabled confirmation: it must not write an approval.
    wing.token="00000000000000000000000000000000"
    wing.sync_only=true
    wing._preview({"blocked":true,"download":0,"restart":true,"lines":["Missing local copy    Synthetic required archive"],"sizes":[0]})
    await get_tree().create_timer(0.2).timeout
    var blocked=button(wing.review,["Sync Mod","同步 MOD"])
    check(blocked!=null and blocked.disabled,"missing local-only archive blocks confirmation")
    wing._decide(true)
    check(not FileAccess.file_exists(wing._file(wing.token,"allow")),"blocked confirmation cannot issue approval")
    wing._dismiss()
    wing.token=""

    wing._before_join("127.0.0.1",18000,"","Local transfer fixture",0,null,true)
    for i in range(150):
        if is_instance_valid(wing.review): break
        await get_tree().create_timer(0.05).timeout
    if not is_instance_valid(wing.review):
        check(false,"real preview")
        get_tree().quit(1)
        return
    await get_tree().create_timer(0.3).timeout
    await take("03-real-preview")
    var action=button(wing.review,["Cancel","取消"] if mode=="cancel" else ["Sync Mod","同步 MOD"])
    if not is_instance_valid(action):
        check(false,"real decision control")
        get_tree().quit(1)
        return
    action.pressed.emit()
    var captured=false
    for i in range(300):
        await get_tree().create_timer(0.04).timeout
        if wing.transfer_panel.visible and wing.transfer_bar.value>=12.0 and wing.transfer_bar.value<80.0 and wing.transfer_detail.text.contains("MiB/s"):
            if not captured:
                await take("04-transfer")
                print("UI FLOW METRICS ",wing.transfer_bar.value," ",wing.transfer_detail.text)
                captured=true
        if wing.token.is_empty():
            var expected="已取消同步" if zh and mode=="cancel" else "Sync canceled" if mode=="cancel" else "传输未完成" if zh and mode=="broken" else "Transfer incomplete" if mode=="broken" else "同步完成" if zh else "Mods ready"
            check(wing.banner.text.contains(expected),"expected final status: "+wing.banner.text)
            check(not wing.transfer_panel.visible,"progress hidden after terminal state")
            if mode=="success":
                check(captured and wing.live.layers.size()==1 and wing.live.layers[0].payload.size()==601,"actual progress and 601 loaded JSONs")
                check(wing.live.reset(),"live reset")
            else:
                check(wing.live.layers.is_empty(),"no partial live layer")
                if mode=="broken": check(captured,"received real bytes before interrupted transfer")
            await take("05-final")
            print("UI FLOW COMPLETE failures=",failures)
            get_tree().quit(0 if failures==0 else 1)
            return
    check(false,"real transfer timed out")
    get_tree().quit(1)
