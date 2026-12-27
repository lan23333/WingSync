extends Node

var failures: Array[String]=[]
var checks:=0
var capture:=""

func _ready():
    get_tree().root.gui_embed_subwindows=true
    capture=OS.get_environment("WING_MENU_CAPTURE")
    call_deferred("run")

func check(ok: bool, label: String):
    checks+=1
    print("MENU ENTRY ", "PASS " if ok else "FAIL ",label)
    if not ok: failures.append(label)

func find_named(n: Node,wanted:String):
    if n.name==wanted: return n
    for c in n.get_children(true):
        var found=find_named(c,wanted)
        if found!=null: return found
    return null

func find_button(n: Node,labels:Array):
    if n is Button and n.is_visible_in_tree() and n.text.strip_edges() in labels: return n
    for c in n.get_children(true):
        var found=find_button(c,labels)
        if found!=null: return found
    return null

func find_room_title(n: Node):
    if n is Label and n.is_visible_in_tree() and n.text.to_upper().contains("SERVER LIST"): return n
    for c in n.get_children(true):
        var found=find_room_title(c)
        if found!=null: return found
    return null

func count_named(n: Node,wanted:String) -> int:
    var result=1 if n.name==wanted else 0
    for c in n.get_children(true): result+=count_named(c,wanted)
    return result

func visible_button_list(n: Node):
    if n is Button and n.is_visible_in_tree() and not n.text.strip_edges().is_empty():
        print("NATIVE BUTTON ",n.get_path()," text=",n.text.strip_edges().left(75)," rect=",n.get_global_rect())
    for c in n.get_children(true): visible_button_list(c)

func visible(n) -> bool:
    if not is_instance_valid(n): return false
    if n is Window: return n.visible
    return n.is_visible_in_tree()

func screenshot(name:String):
    await get_tree().process_frame
    if capture.is_empty(): return
    await RenderingServer.frame_post_draw
    var texture=get_tree().root.get_texture()
    if texture==null: return
    var img=texture.get_image()
    if img!=null and not img.is_empty():
        var result=img.save_png(capture.path_join(name+".png"))
        print("MENU CAPTURE ",name," ",img.get_size()," status=",result)

func entry_rect_ok(entry: Button) -> bool:
    var r=entry.get_global_rect()
    var viewport:=entry.get_viewport_rect()
    return r.position.x>=viewport.position.x and r.position.y>=viewport.position.y \
        and r.end.x<=viewport.end.x+1 and r.end.y<=viewport.end.y+1 and r.size.x>=92 and r.size.y>=32

func no_other_overlap(entry: Button,n:Node) -> bool:
    if n is Button and n!=entry and n.is_visible_in_tree() and not n.text.strip_edges().is_empty():
        if n.get_viewport()==entry.get_viewport() and entry.get_global_rect().intersects(n.get_global_rect()):
            print("MENU OVERLAP ",n.get_path()," ",n.text.left(48))
            return false
    for c in n.get_children(true):
        if not no_other_overlap(entry,c): return false
    return true

func click_and_close(entry: Button,wing,where: String):
    if not visible(entry): return
    var click=InputEventMouseButton.new()
    click.button_index=MOUSE_BUTTON_LEFT
    click.position=entry.get_global_rect().get_center()
    click.global_position=click.position
    click.pressed=true
    Input.parse_input_event(click)
    await get_tree().process_frame
    var release=click.duplicate()
    release.pressed=false
    Input.parse_input_event(release)
    await get_tree().create_timer(.25).timeout
    check(visible(wing.sheet),where+" click opens actual Wing Sync menu")
    check(not visible(entry),where+" launcher does not overlay its own sheet")
    if visible(wing.sheet):
        var close=find_button(wing.sheet,["Close","返回游戏"])
        check(is_instance_valid(close),where+" native close button exists")
        if close!=null: close.pressed.emit()
    await get_tree().create_timer(.25).timeout
    check(visible(entry),where+" Close returns launcher")

func finish():
    print("MENU ENTRY COMPLETE ",checks," checks, ",failures.size()," failures")
    get_tree().quit(0 if failures.is_empty() else 1)

func run():
    var wing=get_node_or_null("/root/WingSync")
    for i in range(100):
        if wing!=null and is_instance_valid(wing.browser): break
        await get_tree().create_timer(.1).timeout
    if wing==null or not is_instance_valid(wing.browser):
        check(false,"native hooks available")
        finish()
        return
    await get_tree().create_timer(.5).timeout
    var current=get_tree().current_scene
    print("MENU SCENE before intro: ",current.get_path() if current!=null else "none")
    visible_button_list(get_tree().root)
    var entry=find_named(wing,"WingSyncMenuButton")
    check(visible(entry),"title/menu launcher is visible")
    if visible(entry):
        check(entry_rect_ok(entry),"title launcher inside viewport")
        check(no_other_overlap(entry,get_tree().root),"title launcher does not overlap native buttons")
    await screenshot("01-title")
    await click_and_close(entry,wing,"title")
    var intro=find_button(get_tree().root,["MAIN MENU"])
    if intro!=null: intro.pressed.emit()
    var crash=find_button(get_tree().root,["NO THANKS"])
    if crash!=null: crash.pressed.emit()
    await get_tree().create_timer(.7).timeout
    print("MENU SCENE after intro: ",get_tree().current_scene.get_path() if get_tree().current_scene!=null else "none")
    visible_button_list(get_tree().root)
    entry=find_named(wing,"WingSyncMenuButton")
    check(visible(entry),"main menu launcher is visible")
    await screenshot("02-main-menu")
    if not visible(entry):
        finish()
        return
    check(entry_rect_ok(entry),"main launcher inside viewport")
    check(count_named(get_tree().root,"WingSyncMenuButton")==1,"single launcher instance")
    check(no_other_overlap(entry,get_tree().root),"main launcher does not overlap native buttons")
    check(entry.tooltip_text.contains(wing.menu_shortcut),"entry tooltip shows the current optional hotkey")
    await click_and_close(entry,wing,"main")
    # Check the actual separate native settings page. The launcher may hide
    # in occupied or non-menu states, but must not overlap a native action.
    var settings=find_button(get_tree().root,["SETTINGS"])
    if settings!=null:
        settings.pressed.emit()
        await get_tree().create_timer(.6).timeout
        check(not visible(entry) or (entry_rect_ok(entry) and no_other_overlap(entry,get_tree().root)),"native settings page is not blocked by launcher")
        await screenshot("02-settings")
        var back=find_button(get_tree().root,["MAIN MENU","BACK","CLOSE","RETURN"])
        if back!=null: back.pressed.emit()
        else:
            var esc=InputEventKey.new()
            esc.keycode=KEY_ESCAPE
            esc.pressed=true
            Input.parse_input_event(esc)
        await get_tree().create_timer(.6).timeout
    check(visible(entry),"launcher still available after native menu navigation")
    var multiplayer_button=find_button(get_tree().root,["MULTIPLAYER"])
    check(is_instance_valid(multiplayer_button),"native multiplayer menu action remains present")
    if multiplayer_button!=null:
        multiplayer_button.pressed.emit()
        await get_tree().create_timer(.4).timeout
        check(visible(entry),"launcher available in offline multiplayer menu")
        var join=find_button(get_tree().root,["JOIN WING"])
        check(is_instance_valid(join),"native Join Wing action remains present")
        # Render the existing room browser without invoking browsing/discovery
        # or connecting to a real host. Its isolated profile has no direct IPs.
        var browser=wing.browser
        var original=wing.original
        var original_connections=browser.get_signal_connection_list("join_requested").size()
        browser.show()
        await get_tree().create_timer(.6).timeout
        check(visible(browser) and visible(entry) and wing._offline(),"launcher visible in an offline native room selector")
        check(entry_rect_ok(entry) and no_other_overlap(entry,get_tree().root),"room selector launcher does not overlap native actions")
        var title=find_room_title(browser)
        check(is_instance_valid(title) and not entry.get_global_rect().intersects(title.get_global_rect()),"room list heading remains unobstructed")
        check(entry.get_global_rect().get_center().x>entry.get_viewport_rect().get_center().x and
            entry.get_global_rect().get_center().y>entry.get_viewport_rect().get_center().y,"idle room launcher uses spare lower-right corner")
        var rows=browser.get("_rows")
        if is_instance_valid(rows):
            for row in rows.get_children():
                row.hide()
        var direct=browser.get("_direct_box")
        check(is_instance_valid(direct) and direct.has_node("WingSyncPreview"),"native direct Join controls still include Sync Mod")
        await screenshot("03-room-selection")
        await click_and_close(entry,wing,"idle room selection")
        check(visible(browser) and wing.browser==browser and wing.original==original and browser.get_signal_connection_list("join_requested").size()==original_connections,
            "launcher closes back to same native browser without changing Join signal")
        check(wing._offline() and wing.token.is_empty() and wing.pending.is_empty(),"manager never initiated a connection")
        # Exercise busy visibility guards directly without starting workers or network transfers.
        wing.token="00000000000000000000000000000000"
        wing._update_menu_entry()
        check(not visible(entry),"launcher excluded while sync token is active")
        wing.token=""
        wing.following=true
        wing._update_menu_entry()
        check(not visible(entry),"launcher excluded in joined/following state")
        wing.following=false
        wing._update_menu_entry()
        check(visible(entry),"idle room selection restores launcher")
        get_tree().root.size=Vector2i(960,540)
        await get_tree().create_timer(.6).timeout
        check(visible(entry) and entry_rect_ok(entry) and no_other_overlap(entry,get_tree().root),"room launcher remains unobstructed at 960x540")
        check(is_instance_valid(title) and not entry.get_global_rect().intersects(title.get_global_rect()),"room heading still clear at small resolution")
        await screenshot("04-room-small")
        if browser.has_method("close"): browser.close()
        else: browser.hide()
        await get_tree().create_timer(.25).timeout
        var leave=find_button(get_tree().root,["BACK","MAIN MENU","RETURN"])
        if leave!=null: leave.pressed.emit()
        await get_tree().create_timer(.3).timeout
    # Resize the actual root window, not the mod sheet.
    get_tree().root.size=Vector2i(960,540)
    await get_tree().create_timer(.7).timeout
    print("MENU RESIZED ",get_tree().root.size)
    check(visible(entry) and entry_rect_ok(entry),"launcher visible at small resolution")
    check(no_other_overlap(entry,get_tree().root),"small-resolution launcher does not overlap native buttons")
    await screenshot("03-small")
    await click_and_close(entry,wing,"small")
    # Simulate a scene change without launching an actual battle or changing player saves.
    var menu=get_tree().current_scene
    var simulation=Node.new()
    simulation.name="DisposableGameplayScene"
    get_tree().root.add_child(simulation)
    get_tree().current_scene=simulation
    await get_tree().create_timer(.4).timeout
    check(not visible(entry),"launcher hidden outside menu scene")
    get_tree().current_scene=menu
    simulation.queue_free()
    await get_tree().create_timer(.4).timeout
    check(visible(entry) and count_named(get_tree().root,"WingSyncMenuButton")==1,"return to menu restores same single launcher")
    finish()
