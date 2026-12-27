extends Node

var failures:=0
var evidence: String
var scenario: String
var destination: String

func _ready():
    evidence=OS.get_environment("WING_KEEP_CAPTURE")
    scenario=OS.get_environment("WING_KEEP_CASE")
    destination=OS.get_environment("WING_KEEP_TARGET")
    if evidence.is_empty() or not scenario in ["manager","export","cancel","close","noapprove","conflict","game","receipt"]:
        get_tree().quit(2)
        return
    get_tree().root.gui_embed_subwindows=true
    call_deferred("run")

func check(ok: bool, text: String):
    print("NATIVE KEEP ", "PASS " if ok else "FAIL ", text)
    if not ok: failures+=1

func find_button(root: Node,titles: Array) -> Button:
    if root is Button and root.is_visible_in_tree() and titles.has(root.text.strip_edges()): return root
    for c in root.get_children(true):
        var found=find_button(c,titles)
        if found!=null: return found
    return null

func snapshot(name: String):
    await get_tree().process_frame
    await RenderingServer.frame_post_draw
    var image=get_tree().root.get_texture().get_image()
    if not image.is_empty(): image.save_png(evidence.path_join(name+".png"))

func finish():
    print("NATIVE KEEP COMPLETE failures=",failures)
    get_tree().quit(0 if failures==0 else 1)

func wait_idle(k) -> bool:
    for i in range(220):
        if k.token.is_empty(): return true
        await get_tree().create_timer(0.05).timeout
    return false

func zip_exists(directory: String,id: String) -> bool:
    return FileAccess.file_exists(directory.path_join(id+".zip"))

func inside(b: Control,win: Window) -> bool:
    if not is_instance_valid(b): return false
    var rect=b.get_global_rect()
    return rect.position.x>=-1 and rect.position.y>=-1 and rect.end.x<=float(win.size.x)+1 and rect.end.y<=float(win.size.y)+1

func run():
    var wing=get_node_or_null("/root/WingSync")
    for i in range(90):
        if wing!=null and is_instance_valid(wing.browser) and is_instance_valid(wing.keep_ui): break
        await get_tree().create_timer(0.10).timeout
    if wing==null or not is_instance_valid(wing.keep_ui):
        check(false,"native Keep UI is installed")
        finish()
        return
    await get_tree().create_timer(0.8).timeout
    var intro=find_button(get_tree().root,["MAIN MENU"])
    if intro!=null: intro.pressed.emit()
    var crash=find_button(get_tree().root,["NO THANKS"])
    if crash!=null: crash.pressed.emit()
    await get_tree().create_timer(0.3).timeout
    wing._open_sheet()
    await get_tree().create_timer(0.3).timeout
    var trigger=find_button(wing.sheet,["Keep downloads","保留下载"])
    if not is_instance_valid(trigger):
        check(false,"F8 Keep action")
        finish()
        return
    trigger.pressed.emit()
    var k=wing.keep_ui
    if not (await wait_idle(k)):
        check(false,"verified list timeout")
        finish()
        return
    check(is_instance_valid(k.window) and k.window.visible and k.checkboxes.size()>=2,"F8 opens actual Godot Keep window with cached downloads")
    check(k.window.exclusive and not wing.sheet.exclusive and not wing.sheet.visible,"Keep owns the native modal; F8 is released")
    await snapshot("01-native-keep")
    if scenario=="receipt":
        check(not k.last_receipt.is_empty() and (k.last_receipt.contains("Saved") or k.last_receipt.contains("已保存")),"persistent receipt appears in native Keep after restart")
        var found:=0
        var active:=0
        for item in wing.mods.found:
            if str(item.get("id","")) in ["keep_addon","keep_core"]: found+=1
        for item in wing.mods.active:
            if str(item.get("id","")) in ["keep_addon","keep_core"]: active+=1
        check(found==2 and active==0,"permanent files seen by NDIV but not enabled")
        await snapshot("02-installed-receipt")
        finish()
        return
    var selected=false
    for cb in k.checkboxes:
        if cb.text.begins_with("Addon") and cb.text.ends_with("v2"):
            cb.button_pressed=true
            selected=true
    check(selected,"pick explicit cached addon version 2")
    if not selected:
        finish()
        return
    var game:=scenario=="game" or scenario=="noapprove"
    if not game:
        k.mode.select(2 if scenario=="export" else 1)
        k.mode.item_selected.emit(k.mode.selected)
        k.browse_button.pressed.emit()
        await get_tree().create_timer(0.3).timeout
        check(is_instance_valid(k.picker) and k.picker.visible and not k.picker.use_native_dialog,"embedded Godot folder chooser")
        check(k.picker.size.x<=get_tree().root.size.x and k.picker.size.y<=get_tree().root.size.y and inside(k.picker.get_ok_button(),k.picker),"directory confirmation fits viewport")
        k.picker.current_dir=destination
        await get_tree().create_timer(0.2).timeout
        await snapshot("02a-native-folder")
        k.picker.dir_selected.emit(destination)
        k.picker.hide()
        check(k.folder.text==destination,"picked explicit external destination")
    await get_tree().create_timer(0.25).timeout
    var view=get_tree().root.size
    check(k.window.size.x<=view.x and k.window.size.y<=view.y-24,"Keep window within viewport")
    for b in [k.refresh_button,k.review_button,k.close_button]:
        check(inside(b,k.window),"visible Keep "+b.text)
    await snapshot("02-selected")
    k.review_button.pressed.emit()
    for i in range(220):
        if k.phase=="await" and is_instance_valid(k.review): break
        await get_tree().create_timer(0.05).timeout
    if not is_instance_valid(k.review):
        check(false,"actual helper review exists")
        print("NATIVE KEEP STATUS ",k.status.text)
        finish()
        return
    var yes=find_button(k.review,["Install & exit NDIV","安装并退出 NDIV","Save to Manager","保存到管理器","Export selected ZIPs","导出所选 ZIP"])
    var no=find_button(k.review,["Cancel","取消"])
    check(inside(yes,k.review) and inside(no,k.review),"confirmation and cancel fully visible")
    var contents:=""
    for child in k.review.find_children("*","RichTextLabel",true,false):
        contents+=child.text
    check(contents.contains("keep_addon") and contents.contains("keep_core") and contents.contains("SHA-256"),"review displays selected package and required dependency with fingerprints")
    check(k.review.exclusive and not k.window.exclusive and not k.window.visible,"review owns the native modal; Keep is released")
    await snapshot("03-review")
    var target=wing.mods.dir if game else destination
    check(not zip_exists(target,"keep_core"),"no dependency written before approval")
    if scenario=="noapprove":
        print("NATIVE KEEP deliberate exit with review unapproved")
        finish()
        return
    if scenario=="cancel":
        no.pressed.emit()
    elif scenario=="close":
        k.review.close_requested.emit()
    else:
        yes.pressed.emit()
    if scenario=="game":
        for i in range(120):
            if k.phase=="queued":
                check(not zip_exists(target,"keep_addon") and not zip_exists(target,"keep_core"),"game queue acknowledgement precedes all writes")
                print("NATIVE KEEP WAITING FOR NORMAL EXIT")
                # The production UI must quit the game, not the fixture.
                return
            await get_tree().create_timer(0.02).timeout
        check(false,"deferred installation did not acknowledge")
        finish()
        return
    if not (await wait_idle(k)):
        check(false,"terminal result timed out")
        finish()
        return
    var zh=wing.chinese
    if scenario in ["cancel","close"]:
        check(k.status.text.contains("已取消" if zh else "Canceled"),"cancellation result displayed")
        check(not zip_exists(target,"keep_addon") and not zip_exists(target,"keep_core"),"no external ZIP written")
    elif scenario=="conflict":
        check(k.status.text.contains("保留失败" if zh else "Keep failed"),"conflict is visible in native window")
        check(zip_exists(target,"keep_addon") and not zip_exists(target,"keep_core"),"conflicting file preserved and dependency not published")
    else:
        check(k.status.text.contains("已保存 2" if zh else "Saved 2"),"two selected/required archives reported saved")
        check(zip_exists(target,"keep_addon") and zip_exists(target,"keep_core"),"ordinary ZIPs written to external destination")
        check(not zip_exists(wing.mods.dir,"keep_addon"),"external action did not install into game")
    await snapshot("04-terminal")
    check(k.window.exclusive and k.window.visible,"Keep resumes the native modal after review")
    k.close_button.pressed.emit()
    await get_tree().create_timer(0.2).timeout
    check(not k.active() and wing.sheet.exclusive and wing.sheet.visible,"Close returns modal ownership to F8")
    finish()
