extends Node

var failures: Array[String]=[]
var checks:=0
var f8_unhandled:=0

func _ready():
    get_tree().root.gui_embed_subwindows=true
    call_deferred("run")

func _unhandled_key_input(event):
    if event is InputEventKey and event.pressed and not event.echo and event.keycode==KEY_F8:
        f8_unhandled+=1

func check(ok: bool, label: String):
    checks+=1
    print("SHORTCUT ", "PASS " if ok else "FAIL ", label)
    if not ok: failures.append(label)

func visible(win) -> bool:
    return is_instance_valid(win) and win.visible

func event_for(key: Key,ctrl:=false,shift:=false,alt:=false,repeat:=false) -> InputEventKey:
    var e=InputEventKey.new()
    e.keycode=key
    e.pressed=true
    e.ctrl_pressed=ctrl
    e.shift_pressed=shift
    e.alt_pressed=alt
    e.echo=repeat
    return e

func tap(key: Key,ctrl:=false,shift:=false,alt:=false):
    var e=event_for(key,ctrl,shift,alt)
    Input.parse_input_event(e)
    await get_tree().create_timer(.15).timeout
    e=event_for(key,ctrl,shift,alt)
    e.pressed=false
    Input.parse_input_event(e)
    await get_tree().process_frame

func find_named(n: Node,wanted:String):
    if n.name==wanted: return n
    for child in n.get_children(true):
        var found=find_named(child,wanted)
        if found!=null: return found
    return null

func find_button(n: Node,labels:Array):
    if n is Button and n.is_visible_in_tree() and n.text in labels: return n
    for c in n.get_children(true):
        var found=find_button(c,labels)
        if found!=null: return found
    return null

func finish():
    print("SHORTCUT COMPLETE ",checks," checks, ",failures.size()," failures")
    get_tree().quit(0 if failures.is_empty() else 1)

func run():
    var mode=OS.get_environment("WING_SHORTCUT_TEST")
    var wing=get_node_or_null("/root/WingSync")
    for i in range(100):
        if wing!=null and is_instance_valid(wing.browser): break
        await get_tree().create_timer(.1).timeout
    if wing==null or not is_instance_valid(wing.browser) or not mode in ["fresh","reload","invalid"]:
        check(false,"disposable native setup")
        finish()
        return
    var intro=find_button(get_tree().root,["MAIN MENU"])
    if intro!=null: intro.pressed.emit()
    var crash=find_button(get_tree().root,["NO THANKS"])
    if crash!=null: crash.pressed.emit()
    await get_tree().create_timer(.6).timeout
    check(wing._idle(),"normal main menu is idle")
    var map_conflicts: Array[String]=[]
    for action in InputMap.get_actions():
        for e in InputMap.action_get_events(action):
            if e is InputEventKey and (e.keycode in [KEY_F9,KEY_F10] or e.physical_keycode in [KEY_F9,KEY_F10]):
                map_conflicts.append(str(action)+":"+e.as_text())
    print("SHORTCUT NATIVE INPUTMAP F9/F10: ",map_conflicts)
    check(map_conflicts.is_empty(),"native InputMap has no F9/F10 actions")
    await tap(KEY_F8)
    check(not visible(wing.sheet),"F8 no longer opens Wing Sync")
    check(f8_unhandled==1,"F8 reaches other unhandled input listeners")
    if visible(wing.sheet): wing.sheet.hide()
    if mode=="reload":
        await tap(KEY_F9)
        check(not visible(wing.sheet),"persisted shortcut no longer uses F9")
        await tap(KEY_F10)
        check(not visible(wing.sheet),"persisted chord requires Ctrl")
        await tap(KEY_F10,true)
        check(visible(wing.sheet),"persisted Ctrl+F10 opens after restart")
        finish()
        return
    await tap(KEY_F9,true)
    check(not visible(wing.sheet),"plain shortcut ignores unwanted modifiers")
    await tap(KEY_F9)
    check(visible(wing.sheet),"plain F9 opens Wing Sync")
    var launcher=find_named(wing,"WingSyncMenuButton")
    if is_instance_valid(launcher):
        check(launcher.tooltip_text.contains("F9"),"visible launcher advertises default shortcut")
    if not visible(wing.sheet):
        finish()
        return
    if mode=="invalid":
        check(FileAccess.get_file_as_string(wing.base.path_join("Data/menu-shortcut.txt")).strip_edges()=="F8","unknown legacy choice falls back without overwriting file")
        finish()
        return
    wing.sheet.window_input.emit(event_for(KEY_F8))
    check(visible(wing.sheet),"F8 no longer closes the Wing Sync sheet")
    wing.sheet.window_input.emit(event_for(KEY_F9,false,false,false,true))
    check(visible(wing.sheet),"held/repeat shortcut does not close the sheet")
    var shortcut=find_named(wing.sheet,"MenuShortcutSelect")
    check(is_instance_valid(shortcut) and shortcut is OptionButton and shortcut.item_count>=2,"visible configurable shortcut selector")
    if not is_instance_valid(shortcut) or not shortcut is OptionButton:
        finish()
        return
    var rect=shortcut.get_global_rect()
    check(rect.position.x>=0 and rect.position.y>=0 and rect.end.x<=wing.sheet.size.x+1 and rect.end.y<=wing.sheet.size.y+1,"selector fits native window")
    var selected: int=-1
    for i in range(shortcut.item_count):
        if shortcut.get_item_text(i)=="Ctrl+F10": selected=i
    check(selected>=0,"Ctrl+F10 supported alternative")
    if selected<0:
        finish()
        return
    shortcut.select(selected)
    shortcut.item_selected.emit(selected)
    check(FileAccess.get_file_as_string(wing.base.path_join("Data/menu-shortcut.txt")).strip_edges()=="Ctrl+F10","explicit choice persisted")
    if is_instance_valid(launcher):
        check(launcher.tooltip_text.contains("Ctrl+F10"),"launcher tooltip tracks new shortcut immediately")
    wing.sheet.window_input.emit(event_for(KEY_F9))
    check(visible(wing.sheet),"old shortcut no longer closes open sheet")
    wing.sheet.window_input.emit(event_for(KEY_F10,true,true))
    check(visible(wing.sheet),"unexpected extra modifier does not close sheet")
    wing.sheet.window_input.emit(event_for(KEY_F10,true))
    check(not visible(wing.sheet),"configured shortcut closes sheet")
    await tap(KEY_F9)
    check(not visible(wing.sheet),"old shortcut no longer opens sheet")
    await tap(KEY_F10)
    check(not visible(wing.sheet),"bare F10 does not activate selected chord")
    await tap(KEY_F10,true)
    check(visible(wing.sheet),"configured chord opens actual main menu sheet")
    if not visible(wing.sheet):
        finish()
        return
    var trigger=find_button(wing.sheet,["Keep downloads","保留下载"])
    check(is_instance_valid(trigger),"native Keep entry remains available")
    if trigger==null:
        finish()
        return
    trigger.pressed.emit()
    var keep=wing.keep_ui
    for i in range(100):
        if not keep.token.is_empty():
            await get_tree().create_timer(.1).timeout
        else: break
    check(visible(keep.window) and keep.opened and keep.token.is_empty(),"native Keep opens with local cache worker")
    if visible(keep.window):
        keep.window.window_input.emit(event_for(KEY_F8))
        check(visible(keep.window),"F8 no longer closes Keep")
        keep.window.window_input.emit(event_for(KEY_F9))
        check(visible(keep.window),"previous shortcut no longer closes Keep")
        keep.window.window_input.emit(event_for(KEY_F10,true))
        check(not visible(keep.window) and visible(wing.sheet),"current shortcut closes Keep and returns to sheet")
    wing.sheet.window_input.emit(event_for(KEY_ESCAPE))
    check(not visible(wing.sheet),"Escape remains available to close sheet")
    finish()
