extends Node
# NDIV 0.7.12. The normal menu remains the only code that starts a game connection.
const REQUEST = "NDIV_WING_REQUEST"
const RESUME = "NDIV_WING_RESUME"
# Plain F8 belongs to other main-menu mods (e.g. ResearchTree).
# Only these unassigned, explicitly matched keys can be selected.
const MENU_SHORTCUTS = ["F9","F10","Ctrl+F9","Ctrl+F10","Ctrl+Shift+F9","Ctrl+Shift+F10"]
var menu_shortcut := "F9"
var base := OS.get_executable_path().get_base_dir().path_join("ModSync")
var worker := base.path_join("NDIV-ModSync.exe")
var browser
var original: Callable
var net
var mods
var pending := []
var token := ""
var deadline := 0
var resumed := false
var server_token := ""
var sharing := false
var was_host := false
var tick := 0
var banner: Label
var notice_panel: PanelContainer
var transfer_panel: PanelContainer
var transfer_title: Label
var transfer_bar: ProgressBar
var transfer_detail: Label
var transfer_bytes := 0
var transfer_sample_at := 0
var hide_after := 0
var resume_info := ""
var expected := ""
var live
var sheet: Window
var rows: VBoxContainer
var message: Label
var following := false
var joined_at := 0
var share_dialog: Window
var share_enabled: CheckBox
var share_rows: VBoxContainer
var chinese := false
var shortcut_selector: OptionButton
var menu_entry: Button
var review: Window
var review_allowed := false
var sync_only := false
var prepared := []
var saved_layers := []
var joined_seen := false
var restore_failed := false
var resume_pending := false
var resume_controller := ""
var clean_restored := false
var recovery_dialog: Window
var keep_ui

func _t(english: String, zh: String) -> String:
    return zh if chinese else english

# A deliberately bounded native Window prevents Godot AcceptDialog sizing
# from expanding to the text's unconstrained minimum height.
func _surface(bg: String, edge: String, radius:=6, pad:=9) -> StyleBoxFlat:
    var s=StyleBoxFlat.new()
    s.bg_color=Color(bg)
    s.border_color=Color(edge)
    s.set_border_width_all(1)
    s.set_corner_radius_all(radius)
    for side in [SIDE_LEFT,SIDE_RIGHT,SIDE_TOP,SIDE_BOTTOM]: s.set_content_margin(side,pad)
    return s

func _ui_theme() -> Theme:
    var t=Theme.new()
    t.default_font_size=16
    var frame_style=_surface("172534","526B7A",4,6)
    frame_style.set_content_margin(SIDE_TOP,30)
    t.set_stylebox("embedded_border","Window",frame_style)
    t.set_stylebox("embedded_unfocused_border","Window",frame_style)
    t.set_color("title_color","Window",Color("DCEAF2"))
    t.set_color("font_color","Label",Color("E2EAF0"))
    t.set_color("font_color","RichTextLabel",Color("E2EAF0"))
    t.set_color("default_color","RichTextLabel",Color("E2EAF0"))
    for state in ["normal","hover","pressed","disabled","focus"]:
        var fill={"normal":"203244","hover":"30485C","pressed":"172534","disabled":"14202B","focus":"203244"}
        var edge={"normal":"425C70","hover":"88B5C7","pressed":"F5C567","disabled":"314351","focus":"F5C567"}
        t.set_stylebox(state,"Button",_surface(fill[state],edge[state],5,7))
    t.set_color("font_color","Button",Color("EAF2F7"))
    t.set_color("font_hover_color","Button",Color("FFFFFF"))
    t.set_color("font_pressed_color","Button",Color("F5C567"))
    t.set_color("font_disabled_color","Button",Color("8B9DAA"))
    t.set_color("font_color","CheckBox",Color("E2EAF0"))
    return t

func _frame(win: Window) -> VBoxContainer:
    win.wrap_controls=false
    win.unresizable=true
    win.theme=_ui_theme()
    var panel=PanelContainer.new()
    panel.add_theme_stylebox_override("panel",_surface("101C29","526B7A",0,16))
    win.add_child(panel)
    panel.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
    var stack=VBoxContainer.new()
    stack.add_theme_constant_override("separation",10)
    panel.add_child(stack)
    return stack

func _fit(win: Window, ideal: Vector2i, launch:=false):
    if not is_instance_valid(win): return
    var vp:=get_tree().root.size
    var target:=Vector2i(mini(ideal.x,maxi(360,vp.x-48)),mini(ideal.y,maxi(320,vp.y-64)))
    win.size=target
    if launch:
        if DisplayServer.get_name()=="headless": win.show()
        else: win.popup_centered(target)

func _relayout():
    var available:=get_tree().root.size.x
    if is_instance_valid(transfer_panel):
        var width:=minf(600.0,maxf(300.0,float(available)-36.0))
        transfer_panel.offset_left=-width/2.0
        transfer_panel.offset_right=width/2.0
    if is_instance_valid(sheet) and sheet.visible: _fit(sheet,Vector2i(860,600))
    if is_instance_valid(review) and review.visible: _fit(review,Vector2i(760,540))
    if is_instance_valid(share_dialog) and share_dialog.visible: _fit(share_dialog,Vector2i(760,540))
    if is_instance_valid(recovery_dialog) and recovery_dialog.visible: _fit(recovery_dialog,Vector2i(680,430))
    if is_instance_valid(keep_ui): keep_ui.relayout()

func _label(text: String, size:=16, color:="E2EAF0") -> Label:
    var l=Label.new()
    l.text=text
    l.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
    l.add_theme_font_size_override("font_size",size)
    l.add_theme_color_override("font_color",Color(color))
    return l

func _scroll(stack: VBoxContainer) -> VBoxContainer:
    var scroll=ScrollContainer.new()
    scroll.size_flags_vertical=Control.SIZE_EXPAND_FILL
    scroll.horizontal_scroll_mode=ScrollContainer.SCROLL_MODE_DISABLED
    scroll.custom_minimum_size.y=40
    stack.add_child(scroll)
    var content=VBoxContainer.new()
    content.size_flags_horizontal=Control.SIZE_EXPAND_FILL
    content.add_theme_constant_override("separation",6)
    scroll.add_child(content)
    return content

func _primary(b: Button):
    b.add_theme_stylebox_override("normal",_surface("F5C567","F5C567",5,7))
    b.add_theme_stylebox_override("hover",_surface("FFE1A0","FFE1A0",5,7))
    b.add_theme_stylebox_override("pressed",_surface("D4A34B","F5C567",5,7))
    for state in ["font_color","font_hover_color","font_pressed_color","font_focus_color"]:
        b.add_theme_color_override(state,Color("101C29"))

func _footer(stack: VBoxContainer, action: String, yes: Callable, no: Callable, blocked:=false) -> Button:
    var foot=HBoxContainer.new()
    foot.add_theme_constant_override("separation",10)
    stack.add_child(foot)
    var cancel=_button(_t("Cancel","取消"),no)
    cancel.name="CancelAction"
    cancel.size_flags_horizontal=Control.SIZE_EXPAND_FILL
    foot.add_child(cancel)
    var accept=_button(action,yes)
    accept.name="ConfirmAction"
    accept.size_flags_horizontal=Control.SIZE_EXPAND_FILL
    accept.disabled=blocked
    _primary(accept)
    foot.add_child(accept)
    cancel.call_deferred("grab_focus")
    return accept

func _switch_language():
    if not _idle(): return
    var settings := FileAccess.open(base.path_join("Data/language.txt"),FileAccess.WRITE)
    if not settings:
        message.text=_t("Could not save the language preference.","无法保存语言偏好。")
        return
    chinese=not chinese
    _refresh_menu_entry_hint()
    settings.store_string("zh_CN" if chinese else "en")
    settings.close()
    live.chinese=chinese
    sheet.hide()
    sheet.queue_free()
    sheet=null
    share_dialog=null
    call_deferred("_open_sheet")

func _ready():
    process_mode = Node.PROCESS_MODE_ALWAYS
    resume_info = OS.get_environment(RESUME)
    resume_controller = OS.get_environment("NDIV_WING_RESTORE")
    clean_restored = OS.get_environment("NDIV_WING_CLEAN_RESTORED")=="1"
    OS.unset_environment("NDIV_WING_RESTORE")
    OS.unset_environment("NDIV_WING_CLEAN_RESTORED")
    expected = OS.get_environment("NDIV_WING_EXPECT")
    OS.unset_environment("NDIV_WING_EXPECT")
    OS.unset_environment(RESUME)
    OS.unset_environment(REQUEST)
    call_deferred("_install")

func _install():
    mods = get_node_or_null("/root/Mods")
    net = get_node_or_null("/root/Net")
    if not mods or not net or not FileAccess.file_exists(worker):
        set_process(false)
        return
    if not mods.has_method("game_version") or str(mods.game_version()).split("-")[0]!="0.7.12":
        print("WingSync: unsupported game version, menu untouched")
        set_process(false)
        return
    _load_menu_shortcut()
    var preference := base.path_join("Data/language.txt")
    if FileAccess.file_exists(preference):
        chinese=FileAccess.get_file_as_string(preference).strip_edges()=="zh_CN"
    var layer := CanvasLayer.new()
    layer.layer = 110
    add_child(layer)
    notice_panel=PanelContainer.new()
    notice_panel.mouse_filter=Control.MOUSE_FILTER_IGNORE
    notice_panel.add_theme_stylebox_override("panel",_surface("101C29","526B7A",5,10))
    layer.add_child(notice_panel)
    notice_panel.set_anchors_and_offsets_preset(Control.PRESET_TOP_WIDE)
    notice_panel.offset_left=22
    notice_panel.offset_right=-22
    notice_panel.offset_top=24
    banner=_label("",18,"F5C567")
    notice_panel.add_child(banner)
    banner.horizontal_alignment=HORIZONTAL_ALIGNMENT_CENTER
    banner.mouse_filter=Control.MOUSE_FILTER_IGNORE
    _hide_notice()

    _build_transfer_panel(layer)
    _build_menu_entry(layer)
    get_tree().root.size_changed.connect(_relayout)
    _relayout()
    var engine = load(base.path_join("LiveMods.gd"))
    if engine!=null:
        live=engine.new()
        live.chinese=chinese
        live.setup(get_tree())
    _bind_menu()
    var keep_script=load(base.path_join("KeepUI.gd"))
    if keep_script!=null:
        keep_ui=keep_script.new()
        add_child(keep_ui)
        keep_ui.setup(self)
    if clean_restored:
        _notice(_t("Previous setup restored. Select your next room to review its mods.","已恢复之前的 MOD。请选择新房间并确认其 MOD。"),14)

# A single compact, mouse-only launcher on the same native menu canvas. It
# never adds a screen-sized input target or changes another mod's key bindings.
func _build_menu_entry(layer: CanvasLayer):
    if is_instance_valid(menu_entry): return
    menu_entry=Button.new()
    menu_entry.name="WingSyncMenuButton"
    menu_entry.text="WING SYNC"
    menu_entry.theme=_ui_theme()
    menu_entry.add_theme_font_size_override("font_size",16)
    menu_entry.add_theme_color_override("font_color",Color("F5C567"))
    menu_entry.add_theme_stylebox_override("normal",_surface("172534","B48B4B",4,8))
    menu_entry.add_theme_stylebox_override("hover",_surface("30485C","F5C567",4,8))
    menu_entry.focus_mode=Control.FOCUS_NONE
    menu_entry.mouse_filter=Control.MOUSE_FILTER_STOP
    menu_entry.mouse_default_cursor_shape=Control.CURSOR_POINTING_HAND
    menu_entry.custom_minimum_size=Vector2(150,40)
    layer.add_child(menu_entry)
    menu_entry.set_anchors_and_offsets_preset(Control.PRESET_TOP_LEFT)
    menu_entry.pressed.connect(func():
        if _menu_entry_available(): _open_sheet())
    _refresh_menu_entry_hint()
    menu_entry.hide()

func _refresh_menu_entry_hint():
    if is_instance_valid(menu_entry):
        menu_entry.tooltip_text=_t("Open Wing Sync mod manager (", "打开 Wing Sync MOD 管理器（")+menu_shortcut+_t(")","）")

func _menu_entry_available() -> bool:
    var scene=get_tree().current_scene
    return scene!=null and scene==get_node_or_null("/root/Menu") and live!=null and _idle() \
        and (not is_instance_valid(sheet) or not sheet.visible) \
        and (not is_instance_valid(share_dialog) or not share_dialog.visible) \
        and (not is_instance_valid(review) or not review.visible)

func _update_menu_entry():
    if not is_instance_valid(menu_entry): return
    if not _menu_entry_available():
        if menu_entry.visible: menu_entry.hide()
        return
    var bounds: Rect2=get_viewport().get_visible_rect()
    # Main-menu options are on the right. The native room selector instead
    # has its title top-left and toolbar bottom-left, so use its free lower-right.
    var at: Vector2=bounds.position+Vector2(18,18)
    if is_instance_valid(browser) and browser.visible:
        at=bounds.end-Vector2(168,58)
    elif is_instance_valid(notice_panel) and notice_panel.visible:
        at.y=maxf(at.y,notice_panel.get_rect().end.y+8)
    menu_entry.position=at
    menu_entry.size=Vector2(150,40)
    menu_entry.visible=bounds.encloses(menu_entry.get_rect())

func _build_transfer_panel(layer: CanvasLayer):
    transfer_panel=PanelContainer.new()
    transfer_panel.name="WingSyncTransfer"
    transfer_panel.mouse_filter=Control.MOUSE_FILTER_IGNORE
    layer.add_child(transfer_panel)
    transfer_panel.set_anchors_and_offsets_preset(Control.PRESET_CENTER_TOP)
    transfer_panel.offset_left=-285
    transfer_panel.offset_right=285
    transfer_panel.offset_top=74
    var style=StyleBoxFlat.new()
    style.bg_color=Color("101C29")
    style.border_color=Color("51697B")
    style.set_border_width_all(1)
    style.set_corner_radius_all(7)
    for side in [SIDE_LEFT,SIDE_RIGHT,SIDE_TOP,SIDE_BOTTOM]: style.set_content_margin(side,14)
    transfer_panel.add_theme_stylebox_override("panel",style)
    var stack=VBoxContainer.new()
    stack.mouse_filter=Control.MOUSE_FILTER_IGNORE
    stack.add_theme_constant_override("separation",8)
    transfer_panel.add_child(stack)
    transfer_title=_label("",18,"F5C567")
    transfer_title.horizontal_alignment=HORIZONTAL_ALIGNMENT_CENTER
    transfer_title.add_theme_color_override("font_color",Color("F5C567"))
    stack.add_child(transfer_title)
    transfer_bar=ProgressBar.new()
    transfer_bar.custom_minimum_size.y=23
    transfer_bar.add_theme_stylebox_override("background",_surface("182939","435C70",5,0))
    transfer_bar.add_theme_stylebox_override("fill",_surface("F5C567","F5C567",5,0))
    transfer_bar.add_theme_color_override("font_color",Color("FFFFFF"))
    transfer_bar.add_theme_color_override("font_outline_color",Color("101C29"))
    transfer_bar.add_theme_constant_override("outline_size",5)
    transfer_bar.mouse_filter=Control.MOUSE_FILTER_IGNORE
    stack.add_child(transfer_bar)
    transfer_detail=_label("",16,"E2EAF0")
    transfer_detail.horizontal_alignment=HORIZONTAL_ALIGNMENT_CENTER
    stack.add_child(transfer_detail)
    transfer_panel.hide()

func _transfer_started():
    _hide_notice()
    transfer_bytes=0
    transfer_sample_at=Time.get_ticks_msec()
    transfer_title.text=_t("WING SYNC   /   Preparing transfer","WING SYNC   /   正在准备传输")
    transfer_bar.value=0
    transfer_bar.show_percentage=false
    transfer_detail.text=_t("Waiting for the host…","正在等待房主 …")
    transfer_panel.show()

func _transfer_update(now: int):
    if not transfer_panel.visible: return
    var path:=_file(token,"progress")
    if not FileAccess.file_exists(path): return
    var data=JSON.parse_string(FileAccess.get_file_as_string(path))
    if not data is Dictionary: return
    var stage: String=str(data.get("stage",""))
    var received: int=int(data.get("received",0))
    var total: int=int(data.get("total",0))
    if total<0 or received<transfer_bytes or received>total: return
    if received>transfer_bytes:
        transfer_bytes=received
        transfer_sample_at=now
    transfer_bar.show_percentage=total>0
    transfer_bar.value=100.0*received/total if total>0 else 0.0
    var bytes: String=_size(received)+" / "+_size(total) if total>0 else ""
    if stage=="download":
        transfer_title.text=_t("WING SYNC   /   Downloading mods","WING SYNC   /   正在下载 MOD")
        var rate: float=maxf(0.0,float(data.get("rate",0)))
        if now-transfer_sample_at>2500: rate=0.0
        var speed: String="%.2f MiB/s" % (rate/1048576.0) if rate>0 else "— MiB/s"
        var eta: String=str(ceili((total-received)/rate))+" s" if rate>0 else "—"
        transfer_detail.text=bytes+"   ·   "+speed+"   ·   "+_t("ETA ","剩余 ")+eta
    elif stage=="verify":
        transfer_title.text=_t("WING SYNC   /   Verifying files","WING SYNC   /   正在校验文件")
        transfer_detail.text=bytes
    elif stage=="prepare":
        transfer_title.text=_t("WING SYNC   /   Preparing mods","WING SYNC   /   正在准备 MOD")
        transfer_detail.text=bytes

func _hide_notice():
    if is_instance_valid(banner): banner.hide()
    if is_instance_valid(notice_panel): notice_panel.hide()

func _error_text(value: String) -> String:
    if not chinese: return value
    var known={
        "Transfer incomplete. Try syncing again.":"传输未完成。请重试同步。",
        "Host disconnected. Sync canceled.":"房主已断开连接，同步已取消。",
        "Host mods changed. Review the list again.":"房主 MOD 已更改，请重新查看清单。",
        "Package changed. Review the list again.":"文件包已更改，请重新查看清单。",
        "Local mods changed. Review again.":"本地 MOD 已更改，请重新查看。"
    }
    if known.has(value): return known[value]
    if value.begins_with("Files differ from the host manifest for "):
        return "与房主清单校验不一致："+value.trim_prefix("Files differ from the host manifest for ")
    return value

func _notice(message: String, seconds := 6, is_error:=false):
    if not is_instance_valid(banner): return
    banner.text = "WING SYNC   /   "+message.left(320).replace("\n"," ")
    banner.add_theme_color_override("font_color",Color("FFB0A2" if is_error else "F5C567"))
    notice_panel.add_theme_stylebox_override("panel",_surface("301D24" if is_error else "101C29","D97768" if is_error else "526B7A",6,10))
    hide_after = Time.get_ticks_msec()+seconds*1000
    notice_panel.show()
    banner.show()

func _bind_menu():
    var menu = get_node_or_null("/root/Menu")
    if not menu: return
    var b = menu.get("browser")
    if not is_instance_valid(b) or not b.has_signal("join_requested"): return
    if b.is_connected("join_requested",_before_join): return
    var connections = b.get_signal_connection_list("join_requested")
    if connections.size()!=1 or connections[0].flags!=0: return
    var callback: Callable = connections[0].callable
    if not callback.is_valid(): return
    browser = b
    original = callback
    browser.disconnect("join_requested",original)
    if browser.connect("join_requested",_before_join)!=OK:
        browser.connect("join_requested",original)
        return
    print("WingSync: JOIN WING ready")
    _decorate()
    if not resume_info.is_empty():
        var data = JSON.parse_string(resume_info)
        resume_info = ""
        if data is Dictionary and data.get("v")==1 and data.get("host") is String and data.get("port")!=null:
            resumed = true
            resume_pending = true
            _resume(data)

func _resume(data: Dictionary):
    await get_tree().create_timer(1.0).timeout
    resume_pending=false
    if not is_instance_valid(browser) or not original.is_valid(): return
    if mods.safe_mode or str(mods.get("off_reason"))!="" or not _check_startup():
        _notice(_t("Mods failed to load. Rejoin canceled.","游戏未正常加载 MOD，已停止重连。"),12)
        return
    if data.get("prepare",false):
        prepared=[data.host,int(data.port)]
        data.clear()
        _ready_to_choose()
        return
    _notice(_t("Host mods applied. Rejoining…","已应用房主 MOD，正在重新加入 …"))
    print("WingSync: resuming original join")
    original.call(data.host,int(data.port),str(data.get("password","")),str(data.get("label","")),0,null)
    data.clear()

func _check_startup() -> bool:
    if _active_ids(mods.active)!="ids:"+expected: return false
    var required:=expected.split(",",false)
    var loaded:=PackedStringArray()
    var machines:=PackedStringArray()
    for item in mods.active:
        if not required.has(item.id): continue
        loaded.append(item.id)
        for path in mods.files_of(item):
            var file:=str(path).trim_prefix("res://")
            if file.begins_with("tsf/") and file.ends_with("/tsf.json"):
                machines.append(file.get_base_dir().get_file())
    if loaded!=required: return false
    if machines.is_empty(): return true
    for info in ProjectSettings.get_global_class_list():
        if str(info.get("class"))=="TsfCustom":
            var available=load(info.path).ids()
            for id in machines:
                if not available.has(id): return false
            return true
    return false

func _id() -> String:
    return Crypto.new().generate_random_bytes(16).hex_encode()

func _file(id: String, suffix: String) -> String:
    return base.path_join("Data/wing-"+id+"."+suffix)

func _flag(id: String, suffix: String, value:="1") -> bool:
    var path:=_file(id,suffix)
    var part:=path+".writing"
    var stream = FileAccess.open(part,FileAccess.WRITE)
    if not stream: return false
    stream.store_string(value)
    stream.close()
    return DirAccess.rename_absolute(part,path)==OK

func _reply(id: String,suffix:="reply") -> String:
    var path := _file(id,suffix)
    if not FileAccess.file_exists(path): return ""
    var line := FileAccess.get_file_as_string(path)
    DirAccess.remove_absolute(ProjectSettings.globalize_path(path))
    return line

func _decorate():
    var room_rows=browser.get("_rows")
    if is_instance_valid(room_rows):
        for row in room_rows.get_children():
            if row is HBoxContainer and not row.is_queued_for_deletion(): _add_sync(row,false)
    var direct=browser.get("_direct_box")
    if is_instance_valid(direct): _add_sync(direct,true)

func _add_sync(row: HBoxContainer,direct: bool):
    var button=row.get_node_or_null("WingSyncPreview")
    if button==null:
        for native in row.get_children():
            if not native is Button or native.text in ["","X","×"]: continue
            var entry: Dictionary={}
            if not direct:
                for connection in native.pressed.get_connections():
                    var bound=connection.callable.get_bound_arguments()
                    if bound.size()==1 and bound[0] is Dictionary and bound[0].has("host") and bound[0].has("port"):
                        entry=bound[0]
                        break
                if entry.is_empty(): continue
            button=_button("",_prepare.bind(row,entry))
            button.name="WingSyncPreview"
            # Reuse the room name's spare space so the join controls still fit at 1280px.
            if not direct:
                for cell in row.get_children():
                    if cell is VBoxContainer and cell.custom_minimum_size.x>=300:
                        cell.custom_minimum_size.x-=92
                        break
            button.custom_minimum_size=Vector2(86,0)
            button.add_theme_font_size_override("font_size",15)
            row.add_child(button)
            row.move_child(button,native.get_index())
            break
    if button==null: return
    button.text=_t("Sync Mod","同步 MOD")
    button.tooltip_text=_t("Review the host's mods and prepare your loadout before joining.","先查看房主 MOD，准备好机甲后再加入。")
    button.disabled=not token.is_empty() or resume_pending or not _offline() or is_instance_valid(recovery_dialog) or (is_instance_valid(keep_ui) and keep_ui.active())

func _prepare(row: HBoxContainer,entry: Dictionary):
    if not _offline() or not token.is_empty() or resume_pending or is_instance_valid(recovery_dialog): return
    var host: String=str(entry.get("host","")).strip_edges()
    var port: int=int(entry.get("port",0))
    if entry.is_empty():
        var fields=[]
        for field in row.get_children():
            if field is LineEdit: fields.append(field.text.strip_edges())
        if fields.size()!=2: return
        host=fields[0]
        port=int(fields[1])
    elif not str(entry.get("via","")).is_empty():
        _notice(_t("Sync Mod needs a direct host address.","同步需要房主的直连地址。"))
        return
    if host.is_empty() or port<1 or port>65535:
        _notice(_t("Enter the host address and game port first.","请先填写房主地址和游戏端口。"))
        return
    _before_join(host,port,"",str(entry.get("name","")),0,null,true)

func _ready_to_choose():
    if is_instance_valid(browser) and browser.visible and browser.has_method("close"): browser.close()
    _notice(_t("Mods ready. Choose SETTINGS → TSF MODEL or HANGAR → LOADOUT → MACHINE, then JOIN.","同步完成。可前往设置或机库选择机甲，选好后再加入房间。"),14)

func _before_join(host: String,port: int,password: String,label: String,local_port: int,via,prepare:=false):
    if is_instance_valid(keep_ui) and keep_ui.active():
        _notice(_t("Finish Keep downloads first.","请先完成保留下载操作。"))
        return
    if not token.is_empty() or not original.is_valid() or is_instance_valid(recovery_dialog): return
    if not _offline() or resume_pending:
        _notice(_t("Wait for the current connection or leave the room first.","请等待当前连接结束或先退出房间。"),8)
        return
    var args := [host,port,password,label,local_port,via]
    if is_instance_valid(sheet): sheet.hide()
    # A restart session was applied on disk. Do not bypass review for another host.
    if resumed or FileAccess.file_exists(base.path_join("Data/active.json")):
        if resumed and not prepare and via==null and prepared==[host,port] and not mods.safe_mode and str(mods.get("off_reason"))=="" and _check_startup():
            prepared=[]
            original.callv(args) # The player already approved this exact direct destination; native checks still run.
        else: _offer_recovery()
        return
    # Never race an unresolved native connection attempt, even if the peer is not set yet.
    if following and not joined_seen and Time.get_ticks_msec()-joined_at<=8000:
        _notice(_t("Wait for the previous room's connection to finish.","请等待上一房间的连接结束。"),8)
        return
    if not prepare and not restore_failed and not following and via==null and prepared==[host,port]:
        following=true
        joined_seen=false
        joined_at=Time.get_ticks_msec()
        prepared=[]
        original.callv(args)
        return
    # Restore the player's pre-sync live stack before any new direct/relay/fallback request.
    if following or restore_failed or not prepared.is_empty():
        if not _restore_layers():
            _notice(_t("Could not restore your previous mods. Exit and restart NDIV before joining.","无法恢复之前的 MOD。请退出并重启游戏后再加入。"),15,true)
            return
    # Never turn a request for the list into a gameplay connection.
    if via!=null or mods.safe_mode:
        if prepare: _notice(_t("Sync unavailable for this session.","当前会话暂无法同步。"))
        else: original.callv(args)
        return
    if host.is_empty() or host.length()>255 or host.contains("/") or host.contains("\\") or host.contains('"'):
        if prepare: _notice(_t("Invalid host address.","房主地址无效。"))
        else: original.callv(args)
        return
    token = _id()
    sync_only=prepare
    pending = args
    deadline = Time.get_ticks_msec()+60000
    _notice(_t("Reading the host's mod list…","正在读取房主的 MOD 清单 …"),60)
    OS.set_environment(REQUEST,JSON.stringify({"v":1,"host":host,"port":port,"prepare":prepare,"password":"" if prepare else password,"label":label}))
    var ids := _active_ids(live.boot if live!=null else mods.active)
    var overlays: bool = live!=null and not live.layers.is_empty()
    var pid := OS.create_process(worker,["--join",str(OS.get_process_id()),token,host,DisplayServer.get_name(),ids,"prepare" if prepare else "join","live" if overlays else "clean"],false)
    OS.unset_environment(REQUEST)
    if pid<=0: _continue_native(_t("ERROR Could not start Wing Sync.","ERROR 无法启动 Wing Sync。"))

func _size(bytes: int) -> String:
    if bytes>=1048576: return "%.2f MiB" % (bytes/1048576.0)
    if bytes>=1024: return "%.1f KiB" % (bytes/1024.0)
    return str(bytes)+" B"

func _preview_text(data: Dictionary) -> String:
    var lines:=PackedStringArray()
    var sizes: Array=data.sizes
    if sizes.is_empty(): lines.append(_t("The host has no shared mods.","房主没有需要同步的 MOD。"))
    for i in data.lines.size():
        var line: String=data.lines[i]
        if chinese:
            for pair in [["Match","已匹配"],["Enable","启用"],["Install","下载"],["Use cache","使用缓存"],["Missing local copy","缺少本地版本"],["Temporarily disable","临时停用"],["Use the host's load order.","按房主顺序加载。"]]:
                if line.begins_with(pair[0]):
                    line=pair[1]+line.trim_prefix(pair[0])
                    break
            line=line.replace("    Back up and replace local v","    备份并替换本地 v")
        if i<sizes.size():
            line=str(i+1)+".  "+line+"    ·    "+(_size(int(sizes[i])) if sizes[i]>0 else _t("Local only","仅本地匹配"))
        lines.append(line)
    if live!=null and not live.layers.is_empty():
        lines.append(_t("Replace current session layers","将替换当前热加载的 MOD"))
        for layer in live.layers: lines.append("    "+str(layer.meta.id)+"  v"+str(layer.meta.version))
    return "\n\n".join(lines)

func _preview(data: Dictionary):
    _hide_notice()
    deadline=Time.get_ticks_msec()+155000
    review_allowed=not bool(data.blocked)
    review=Window.new()
    review.title=_t("Wing Sync   /   Review host mods","Wing Sync   /   查看房主 MOD")
    review.transient=true
    review.exclusive=true
    add_child(review)
    review.close_requested.connect(_decide.bind(false))
    review.window_input.connect(func(e):
        if e is InputEventKey and e.pressed and not e.echo and e.keycode==KEY_ESCAPE: _decide(false))
    var box=_frame(review)
    var count: int=data.sizes.size()
    var heading=_label(str(count)+_t(" host mod" if count==1 else " host mods"," 个房主 MOD")+_t("   /   Download ","   /   下载量 ")+_size(int(data.download)),22,"F5C567")
    box.add_child(heading)
    var list=RichTextLabel.new()
    list.name="ModList"
    list.bbcode_enabled=false
    list.selection_enabled=true
    list.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
    list.size_flags_vertical=Control.SIZE_EXPAND_FILL
    list.custom_minimum_size.y=48
    list.text=_preview_text(data)
    box.add_child(list)
    var hint:=_label("",16,"FFB0A2" if data.blocked else "F5C567")
    if data.blocked:
        hint.text=_t("A local-only mod is missing or has a different version. Install the matching files before syncing.","仅限本地匹配的 MOD 缺失或版本不同。请先安装对应版本。")
    else:
        hint.text=_t("Continue only if you trust this host. ","请仅继续您信任的房主文件。")
        hint.text+=_t("NDIV will restart automatically. ","游戏将自动重启。") if data.restart else _t("NDIV restarts automatically if needed. ","需要时游戏会自动重启。")
        hint.text+=_t("Stay in the menu to choose a machine.","同步后留在菜单选择机体。") if sync_only else _t("Then join this room.","随后加入房间。")
        hint.text+="\n"+_t("Installed mods and their prior order will be restored when the temporary setup ends.","临时配置结束后将恢复已安装的 MOD 与原加载顺序。")
    box.add_child(hint)
    _footer(box,(_t("Sync Mod","同步 MOD") if sync_only else _t("Sync & Join","同步并加入")),_decide.bind(true),_decide.bind(false),data.blocked)
    _fit(review,Vector2i(760,540),true)

func _dismiss():
    if is_instance_valid(review):
        review.hide()
        review.queue_free()
        review=null

func _decide(accept: bool):
    if not is_instance_valid(review) or token.is_empty(): return
    if accept and not review_allowed: return
    _dismiss()
    if not _flag(token,"allow" if accept else "cancel"):
        _continue_native(_t("ERROR Cannot save the decision. Sync canceled.","ERROR 无法保存确认结果，已取消。"))
        return
    deadline=Time.get_ticks_msec()+(300000 if accept else 5000)
    if accept: _transfer_started()

func _continue_native(result: String):
    var args := pending
    pending = []
    token = ""
    if is_instance_valid(transfer_panel): transfer_panel.hide()
    _dismiss()
    if result=="CANCEL":
        _notice(_t("Sync canceled. No changes made.","已取消同步，未进行更改。"),3)
        return
    if result=="VANILLA":
        if sync_only:
            _notice(_t("Host sharing unavailable. Check TCP 17779 and the host's Wing Sync version.","房主未开启同步或无法连接，请检查版本和 TCP 17779。"))
            return
        _hide_notice()
    elif result in ["MATCH","LOADED"]:
        if sync_only:
            prepared=[args[0],args[1]]
            _ready_to_choose()
            return
        prepared=[]
        following=true
        joined_seen=false
        joined_at=Time.get_ticks_msec()
        _notice(_t("Mods ready. Joining…","MOD 已就绪，正在加入 …"),4)
    else:
        _notice(_error_text(result.trim_prefix("ERROR ")),12,true)
        return
    if is_instance_valid(browser) and original.is_valid(): original.callv(args)

func _restore_layers() -> bool:
    if live!=null and not live.apply(saved_layers):
        # Keep the snapshot and destination state and refuse further joins.
        following=false
        restore_failed=true
        return false
    saved_layers=[]
    prepared=[]
    following=false
    joined_seen=false
    restore_failed=false
    return true

func _can_auto_restore() -> bool:
    return resumed and resume_controller.length()==32 and resume_controller.is_valid_hex_number(false) and FileAccess.file_exists(base.path_join("Data/active.json"))

func _offer_recovery():
    if is_instance_valid(recovery_dialog): return
    var automatic:=_can_auto_restore()
    recovery_dialog=Window.new()
    recovery_dialog.title=_t("Wing Sync   /   Restore previous setup","Wing Sync   /   恢复之前的 MOD")
    recovery_dialog.transient=true
    recovery_dialog.exclusive=true
    add_child(recovery_dialog)
    recovery_dialog.close_requested.connect(_dismiss_recovery)
    recovery_dialog.window_input.connect(func(e):
        if e is InputEventKey and e.pressed and e.keycode==KEY_ESCAPE: _dismiss_recovery())
    var box=_frame(recovery_dialog)
    var text=_scroll(box)
    text.add_child(_label(_t("Restore before changing rooms","换房前恢复之前的 MOD"),22,"F5C567"))
    text.add_child(_label(_t("The previous room's temporary startup mods are still active. Restore your original files and load order before syncing another room. Nothing from the next room has been downloaded.","上一房间的临时启动 MOD 仍在使用。请先恢复原文件与加载顺序，再同步新房间。尚未下载新房间的文件。"),16))
    text.add_child(_label(_t("NDIV will exit, restore your setup, and reopen the main menu. Select the new room again and review its mods. If the game does not reopen, use Restore setup in NDIV-ModSync.exe.","游戏将退出、恢复原配置并回到主菜单。请重新选择新房间并确认其 MOD。如未重新启动，请打开 NDIV-ModSync.exe 恢复配置。") if automatic else _t("Exit NDIV and open NDIV-ModSync.exe > Restore setup, then start NDIV and select the new room again.","请退出游戏，打开 NDIV-ModSync.exe > Restore setup 恢复原配置，再启动游戏选择新房间。"),15,"B9CBD8"))
    _footer(box,_t("Restore & restart","恢复并重启") if automatic else _t("Exit NDIV","退出游戏"),_confirm_recovery,_dismiss_recovery)
    _fit(recovery_dialog,Vector2i(680,430),true)

func _dismiss_recovery():
    if is_instance_valid(recovery_dialog):
        recovery_dialog.hide()
        recovery_dialog.queue_free()
        recovery_dialog=null

func _confirm_recovery():
    if not is_instance_valid(recovery_dialog) or not _offline() or not token.is_empty(): return
    if _can_auto_restore() and not _flag(resume_controller,"restore"):
        _dismiss_recovery()
        _notice(_t("Could not request restoration. Exit NDIV and use Restore setup.","无法请求恢复。请退出游戏并使用 Restore setup。"),15,true)
        return
    _dismiss_recovery()
    set_process(false)
    get_tree().quit()

func _active_ids(entries: Array) -> String:
    var ids := PackedStringArray()
    # Match the helper's Mods.Inspect data / NativePatch / TSF classification.
    # Cosmetic-only IDs must not participate in the strict startup comparison.
    var tsf_path:=RegEx.new()
    tsf_path.compile("^tsf/[a-z0-9_]{1,96}/tsf[.]json$")
    for m in entries:
        if not m is Dictionary: return "unsupported"
        for path in mods.files_of(m):
            var relative:=str(path).trim_prefix("res://")
            if relative.ends_with("/"): continue
            if relative.to_lower().begins_with("data/") or (relative.begins_with("patches/"+str(m.id)+"/data/") and relative.ends_with(".json")) or tsf_path.search(relative)!=null:
                ids.append(str(m.id))
                break
    return "ids:"+",".join(ids)

func _start_server():
    if not FileAccess.file_exists(base.path_join("Data/share.txt")) or mods.safe_mode or following: return
    server_token = _id()
    var pid := OS.create_process(worker,["--serve",str(OS.get_process_id()),server_token,_active_ids(mods.active)],false)
    if pid<=0:
        server_token = ""
        _notice(_t("Could not start mod sharing.","无法启动分享服务。"))

func _stop_server():
    if not server_token.is_empty(): _flag(server_token,"stop")
    server_token = ""
    sharing = false

func _process(_dt):
    _update_menu_entry()
    var now := Time.get_ticks_msec()
    if now<tick or not is_instance_valid(banner): return
    tick = now+150
    if banner.visible and now>hide_after: _hide_notice()
    if not is_instance_valid(browser): _bind_menu()
    if is_instance_valid(browser) and browser.visible: _decorate()
    if not token.is_empty():
        var result := _reply(token)
        if result.is_empty(): _transfer_update(now)
        if result.is_empty() and not is_instance_valid(review):
            var prompt:=_reply(token,"preview")
            if not prompt.is_empty():
                var data=JSON.parse_string(prompt)
                if data is Dictionary: _preview(data)
                else: _flag(token,"cancel")
                return
        if (result=="MATCH" or result=="RESTART" or result.begins_with("LIVE ")) and not _offline():
            _flag(token,"done")
            _continue_native(_t("ERROR Leave the current session before syncing.","ERROR 请先退出当前房间。"))
            return
        if live!=null and prepared.is_empty() and not following and (result=="MATCH" or result.begins_with("LIVE ")):
            saved_layers=live.layers.duplicate()
        if result.begins_with("LIVE "):
            var items = JSON.parse_string(result.substr(5))
            if live!=null and items is Array and _offline() and live.remote(items,token):
                _flag(token,"done","applied")
                _continue_native("LOADED")
                return
            restore_failed=true
            result = "RESTART"
        if result=="MATCH" and live!=null and not live.layers.is_empty():
            if not live.reset():
                restore_failed=true
                _continue_native("ERROR "+live.fault)
                return
        if result=="RESTART":
            if not is_instance_valid(browser) or not _flag(token,"go"):
                _continue_native(_t("ERROR Couldn't confirm the switch. Keeping your setup.","ERROR 未能确认切换，保留原配置。"))
                return
            token = ""
            transfer_panel.hide()
            pending.clear()
            _notice(_t("Restarting NDIV to apply mods. Choose your machine after restart.","游戏将自动重启，请在重启后选择机甲。") if sync_only else _t("Applying host mods. NDIV will restart and rejoin automatically.","正在应用房主 MOD，游戏将自动重启并重新加入 …"))
            print("WingSync: staging verified, restarting")
            set_process(false)
            await get_tree().create_timer(0.7).timeout
            get_tree().quit()
            return
        if not result.is_empty(): _continue_native(result)
        elif now>=deadline: _continue_native(_t("ERROR Sync timed out. Keeping your setup.","ERROR 同步超时，使用原配置。"))
    if not is_instance_valid(net): return
    var hosting := not _offline() and bool(net.is_host())
    if following and not _offline(): joined_seen=true
    if following and token.is_empty() and _offline() and (joined_seen or now-joined_at>8000) and is_instance_valid(browser) and get_tree().current_scene==get_node_or_null("/root/Menu"):
        if _restore_layers():
            _notice(_t("Session mods unloaded.","已卸载本次联机的临时 MOD。"),3)
        else:
            _notice(live.fault,12,true)
    if hosting!=was_host:
        was_host = hosting
        if hosting: _start_server()
        else: _stop_server()
    if not server_token.is_empty() and not sharing:
        var result := _reply(server_token)
        if result=="SERVING":
            sharing = true
            _notice(_t("Sharing mods on TCP port 17779","已开启 MOD 同步 · TCP 17779"))
        elif not result.is_empty():
            server_token = ""
            _notice(_error_text(result.trim_prefix("ERROR ")),12,true)

func _exit_tree():
    if not server_token.is_empty(): _stop_server()
    if live!=null: live.finish()

func _offline() -> bool:
    var peer = multiplayer.multiplayer_peer
    return peer==null or peer is OfflineMultiplayerPeer or peer.get_connection_status()==MultiplayerPeer.CONNECTION_DISCONNECTED

func _idle() -> bool:
    return _offline() and token.is_empty() and (not is_instance_valid(keep_ui) or not keep_ui.active()) and not following and not resumed and not FileAccess.file_exists(base.path_join("Data/active.json")) and not is_instance_valid(recovery_dialog) and not mods.safe_mode and is_instance_valid(browser) and get_tree().current_scene==get_node_or_null("/root/Menu")

func _load_menu_shortcut():
    menu_shortcut=MENU_SHORTCUTS[0]
    var f=FileAccess.open(base.path_join("Data/menu-shortcut.txt"),FileAccess.READ)
    if not f: return
    if f.get_length()<=32:
        var choice=f.get_as_text().strip_edges()
        if choice in MENU_SHORTCUTS: menu_shortcut=choice
    f.close()

func _set_menu_shortcut(index: int):
    if not _idle() or index<0 or index>=MENU_SHORTCUTS.size(): return
    var choice: String=MENU_SHORTCUTS[index]
    if choice==menu_shortcut: return
    var path=base.path_join("Data/menu-shortcut.txt")
    var dir=path.get_base_dir()
    if not DirAccess.dir_exists_absolute(dir):
        DirAccess.make_dir_recursive_absolute(dir)
    # Persist only a known short preference. A failed write leaves the current binding active.
    var pending_path=path+".writing"
    var out=FileAccess.open(pending_path,FileAccess.WRITE)
    var saved:=false
    if out:
        out.store_string(choice)
        out.flush()
        var complete: bool=out.get_error()==OK
        out.close()
        if complete and DirAccess.rename_absolute(pending_path,path)==OK: saved=true
        else: DirAccess.remove_absolute(pending_path)
    if not saved:
        if is_instance_valid(shortcut_selector): shortcut_selector.select(MENU_SHORTCUTS.find(menu_shortcut))
        message.text=_t("Could not save the menu shortcut. The previous shortcut is still active.","无法保存菜单快捷键，仍使用原快捷键。")
        return
    menu_shortcut=choice
    _refresh_menu_entry_hint()
    message.text=_t("Menu shortcut saved: ","已保存菜单快捷键：")+menu_shortcut

func _menu_key(event) -> bool:
    if not event is InputEventKey or not event.pressed or event.echo: return false
    var key=KEY_F10 if menu_shortcut.ends_with("F10") else KEY_F9
    return event.keycode==key and event.ctrl_pressed==menu_shortcut.begins_with("Ctrl+") \
        and event.shift_pressed==menu_shortcut.contains("Shift+") and not event.alt_pressed and not event.meta_pressed

func _menu_close_key(event) -> bool:
    return _menu_key(event) or (event is InputEventKey and event.pressed and not event.echo and event.keycode==KEY_ESCAPE)

func _input(event):
    if not _menu_key(event): return
    if live==null or not _idle(): return
    get_viewport().set_input_as_handled()
    if is_instance_valid(sheet) and sheet.visible: sheet.hide()
    else: _open_sheet()

func _button(text: String, action: Callable) -> Button:
    var button=Button.new()
    button.text=text
    button.custom_minimum_size=Vector2(0,38)
    button.pressed.connect(action)
    return button

func _open_sheet():
    if not is_instance_valid(sheet):
        sheet=Window.new()
        sheet.title=_t("Wing Sync   /   Live Mod Manager","Wing Sync   /   动态 MOD 管理器")
        sheet.exclusive=true
        sheet.transient=true
        add_child(sheet)
        sheet.close_requested.connect(sheet.hide)
        sheet.window_input.connect(func(e):
            if _menu_close_key(e): sheet.hide())
        var box=_frame(sheet)
        var heading=HBoxContainer.new()
        box.add_child(heading)
        var title=_label(_t("Session mods","本次游戏 / 动态 MOD"),24,"F5C567")
        title.size_flags_horizontal=Control.SIZE_EXPAND_FILL
        heading.add_child(title)
        var shortcut_caption=_label(_t("Menu key","菜单键"),15,"B9CBD8")
        heading.add_child(shortcut_caption)
        shortcut_selector=OptionButton.new()
        shortcut_selector.name="MenuShortcutSelect"
        shortcut_selector.custom_minimum_size=Vector2(145,38)
        shortcut_selector.tooltip_text=_t("Choose the Wing Sync menu shortcut. F8 stays available to other mods.","选择 Wing Sync 菜单快捷键。F8 保留给其他 MOD。")
        for choice in MENU_SHORTCUTS: shortcut_selector.add_item(choice)
        shortcut_selector.select(MENU_SHORTCUTS.find(menu_shortcut))
        shortcut_selector.item_selected.connect(_set_menu_shortcut)
        heading.add_child(shortcut_selector)
        var language=_button("English" if chinese else "简体中文",_switch_language)
        language.custom_minimum_size.x=100
        heading.add_child(language)
        box.add_child(_label(_t("Load JSON-only callsigns, guns, shields and custom missions. If two mods change the same file, the last one wins.","支持呼号、枪械、盾牌和自定义任务的纯 JSON 数据。冲突时以后加载的为准。"),15,"B9CBD8"))
        rows=_scroll(box)
        message=_label("",15,"93DCD0")
        box.add_child(message)
        var buttons=GridContainer.new()
        buttons.columns=3
        buttons.add_theme_constant_override("h_separation",8)
        buttons.add_theme_constant_override("v_separation",8)
        box.add_child(buttons)
        buttons.add_child(_button(_t("Refresh","刷新列表"),func():
            if _idle():
                mods.refresh()
                _list_mods()))
        buttons.add_child(_button(_t("Reset session","卸载本次加载"),func():
            if _idle():
                if not prepared.is_empty() or restore_failed:
                    message.text=_t("Previous session mods restored.","已恢复同步前的 MOD。") if _restore_layers() else live.fault
                else: message.text=_t("Startup mods restored.","已恢复启动时的 MOD。") if live.reset() else live.fault
                _list_mods()))
        buttons.add_child(_button(_t("Host sharing…","房主分享 …"),_sharing_options))
        buttons.add_child(_button(_t("Keep downloads","保留下载"),func():
            if not _idle(): return
            if not is_instance_valid(keep_ui):
                message.text=_t("Native Keep interface unavailable. Reinstall the matching preview.","原生保留界面不可用，请重新安装匹配预览版。")
            else: keep_ui.open()))
        buttons.add_child(_button(_t("Copy support log","复制诊断日志"),_copy_diagnostics))
        buttons.add_child(_button(_t("Close","返回游戏"),sheet.hide))
        for b in buttons.get_children(): b.size_flags_horizontal=Control.SIZE_EXPAND_FILL
    message.text=_t("Changes last for this session. Use the game's MODS menu for startup mods.","热加载仅本次有效。启动 MOD 请到原版 MODS 菜单管理。")
    _list_mods()
    _fit(sheet,Vector2i(860,600),true)
    _update_menu_entry()

func _list_mods():
    for child in rows.get_children():
        rows.remove_child(child)
        child.queue_free()
    var active=[]
    for m in live.boot: active.append(m.id)
    var conflicts: Dictionary=live.conflicts()
    var ordered: Array=[]
    for layer in live.layers: ordered.append(layer.meta)
    for m in mods.found:
        if live.index(m.id)==-1: ordered.append(m)
    if ordered.is_empty():
        rows.add_child(_label(_t("No mods found. Add a trusted ZIP or folder in the game mods directory, then refresh.","未找到 MOD。将信任的 ZIP 或目录放入游戏 mods 目录后刷新。"),16,"B9CBD8"))
    for item in ordered:
        var row=HBoxContainer.new()
        rows.add_child(row)
        var caption=Label.new()
        caption.size_flags_horizontal=Control.SIZE_EXPAND_FILL
        caption.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
        var index: int=live.index(item.id)
        caption.text=(str(index+1)+".   " if index>=0 else "")+str(item.name)+"   "+str(item.version)
        caption.tooltip_text=str(item.id)
        if conflicts.has(item.id):
            caption.text="⚠  "+caption.text
            caption.add_theme_color_override("font_color",Color("F5C567"))
            caption.tooltip_text=_t("Conflicts · The last mod in the list wins.\n","同一文件由最后加载的 MOD 覆盖\n")+str(conflicts[item.id])
        row.add_child(caption)
        var is_loaded: bool = index!=-1
        if is_loaded:
            for delta in [-1,1]:
                var shift=_button(_t("Up","上移") if delta<0 else _t("Down","下移"),_shift.bind(item.id,delta))
                shift.custom_minimum_size.x=58
                shift.disabled=index+delta<0 or index+delta>=live.layers.size()
                row.add_child(shift)
        var action=_button(_t("Unload","卸载") if is_loaded else _t("Load","加载"),_toggle.bind(item))
        action.custom_minimum_size.x=122
        if active.has(item.id) or not item.ok:
            action.text=_t("At startup","启动时已加载") if active.has(item.id) else _t("Unavailable","不可用")
            action.disabled=true
        row.add_child(action)

func _toggle(item: Dictionary):
    if not _idle(): return
    if not prepared.is_empty() or restore_failed:
        message.text=_t("Reset session before changing the prepared host's mods.","请先重置会话，再修改已同步的房间 MOD。")
        return
    if live.toggle(item):
        prepared=[]
        saved_layers=[]
        message.text=(_t("Loaded   ","已加载   ") if live.index(item.id)!=-1 else _t("Unloaded   ","已卸载   "))+str(item.name)
    else: message.text=live.fault
    _list_mods()

func _shift(id: String, delta: int):
    if not _idle(): return
    if not prepared.is_empty() or restore_failed:
        message.text=_t("Reset session before changing the prepared host's load order.","请先重置会话，再修改已同步房间的加载顺序。")
        return
    prepared=[]
    saved_layers=[]
    message.text=_t("Order updated. Hover over a warning to see which mod takes priority.","顺序已更新。悬停在冲突项目上可查看生效的 MOD。") if live.move_layer(id,delta) else live.fault
    _list_mods()

func _copy_diagnostics():
    var parts:=PackedStringArray()
    for name in ["diagnostics.previous.log","diagnostics.log"]:
        var f:=FileAccess.open(base.path_join("Data").path_join(name),FileAccess.READ)
        if not f: continue
        if f.get_length()<=131072: parts.append(f.get_as_text())
        f.close()
    if parts.is_empty():
        message.text=_t("No support log yet. Run a sync first.","暂无诊断日志，请先执行一次同步。")
        return
    DisplayServer.clipboard_set("\n".join(parts))
    message.text=_t("Support log copied. Review it before you paste it into a report.","已复制诊断日志，请检查后再粘贴到问题反馈中。")

func _sharing_options():
    if not _idle(): return
    if is_instance_valid(share_dialog):
        share_dialog.hide()
        share_dialog.queue_free()
    share_dialog=Window.new()
    share_dialog.title=_t("Host sharing   /   TCP 17779","房主分享   /   TCP 17779")
    share_dialog.transient=true
    share_dialog.exclusive=true
    sheet.add_child(share_dialog)
    share_dialog.close_requested.connect(share_dialog.hide)
    share_dialog.window_input.connect(func(e):
        if e is InputEventKey and e.pressed and not e.echo and e.keycode==KEY_ESCAPE: share_dialog.hide())
    var stack=_frame(share_dialog)
    stack.add_child(_label(_t("Sharing permissions","MOD 分享授权"),22,"F5C567"))
    stack.add_child(_label(_t("Anyone who can reach TCP 17779 can download the files you select. Room passwords do not protect this service. Share only files you have permission to distribute.","能访问 TCP 17779 的人均可下载已授权文件，此服务不受房间密码保护。只分享您有权分发的文件。"),15,"F5C567"))
    var path=base.path_join("Data/share.txt")
    var enabled=FileAccess.file_exists(path)
    var allowed=FileAccess.get_file_as_string(path).split("\n") if enabled else PackedStringArray()
    share_enabled=CheckBox.new()
    share_enabled.text=_t("Enable sharing while hosting","开房时启用同步服务")
    share_enabled.button_pressed=enabled
    stack.add_child(share_enabled)
    share_rows=_scroll(stack)
    for item in mods.found:
        if not item.ok or item.id in ["example_callsigns","example_equipment"]: continue
        if _active_ids([item])=="ids:": continue
        var check=CheckBox.new()
        check.text=str(item.id)+"  v"+str(item.version)
        check.tooltip_text=check.text
        check.clip_text=true
        check.set_meta("mod_id",item.id)
        check.button_pressed=allowed.has(item.id)
        share_rows.add_child(check)
    if share_rows.get_child_count()==0:
        share_rows.add_child(_label(_t("No eligible installed mods to share.","没有符合分享条件的本地 MOD。"),15,"B9CBD8"))
    stack.add_child(_label(_t("Only the checked files may be downloaded. Save to apply your choices.","只有勾选的文件允许下载。保存后才会应用。"),15,"B9CBD8"))
    _footer(stack,_t("Save","保存授权"),func():
        _save_sharing()
        share_dialog.hide(),share_dialog.hide)
    _fit(share_dialog,Vector2i(760,540),true)

func _save_sharing():
    if not _idle(): return
    var path=base.path_join("Data/share.txt")
    if not is_instance_valid(share_enabled) or not share_enabled.button_pressed:
        if FileAccess.file_exists(path) and DirAccess.remove_absolute(path)!=OK:
            message.text=_t("Could not turn off sharing. Check file permissions.","未能关闭分享，请检查文件权限。")
        else: message.text=_t("Host sharing disabled.","房主分享已关闭。")
        return
    var ids=PackedStringArray()
    for check in share_rows.get_children():
        if check.has_meta("mod_id") and check.button_pressed: ids.append(check.get_meta("mod_id"))
    var f=FileAccess.open(path,FileAccess.WRITE)
    if not f:
        message.text=_t("Could not save sharing preferences. Check folder permissions.","无法保存授权，请检查目录权限。")
        return
    f.store_string("\n".join(ids))
    f.close()
    message.text=_t("Sharing enabled while hosting. Approved mod IDs · ","已启用分享，授权 ")+str(ids.size())+_t(""," 个 ID。仅在开房期间提供服务。")
