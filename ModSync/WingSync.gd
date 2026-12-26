extends Node
# NDIV 0.7.9. The normal menu remains the only code that starts a game connection.
const REQUEST = "NDIV_WING_REQUEST"
const RESUME = "NDIV_WING_RESUME"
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
var hide_after := 0
var resume_info := ""
var live
var sheet: Window
var rows: VBoxContainer
var message: Label
var following := false
var joined_at := 0
var share_dialog: ConfirmationDialog
var share_rows: VBoxContainer
var chinese := false

func _t(english: String, zh: String) -> String:
    return zh if chinese else english

func _switch_language():
    if not _idle(): return
    var settings := FileAccess.open(base.path_join("Data/language.txt"),FileAccess.WRITE)
    if not settings:
        message.text=_t("Could not save the language preference.","无法保存语言偏好。")
        return
    chinese=not chinese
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
    OS.unset_environment(RESUME)
    OS.unset_environment(REQUEST)
    call_deferred("_install")

func _install():
    mods = get_node_or_null("/root/Mods")
    net = get_node_or_null("/root/Net")
    if not mods or not net or not FileAccess.file_exists(worker):
        set_process(false)
        return
    if not mods.has_method("game_version") or not str(mods.game_version()).begins_with("0.7.9"):
        print("WingSync: unsupported game version, menu untouched")
        set_process(false)
        return
    var preference := base.path_join("Data/language.txt")
    if FileAccess.file_exists(preference):
        chinese=FileAccess.get_file_as_string(preference).strip_edges()=="zh_CN"
    var layer := CanvasLayer.new()
    layer.layer = 110
    add_child(layer)
    banner = Label.new()
    layer.add_child(banner)
    banner.set_anchors_and_offsets_preset(Control.PRESET_TOP_WIDE)
    banner.offset_top = 36
    banner.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
    banner.mouse_filter = Control.MOUSE_FILTER_IGNORE
    banner.add_theme_font_size_override("font_size",20)
    banner.add_theme_constant_override("outline_size",8)
    banner.add_theme_color_override("font_outline_color",Color("09171E"))
    banner.add_theme_color_override("font_color", Color("F9CB74"))
    banner.hide()
    var engine = load(base.path_join("LiveMods.gd"))
    if engine!=null:
        live=engine.new()
        live.chinese=chinese
        live.setup(get_tree())
    _bind_menu()

func _notice(message: String, seconds := 6):
    if not is_instance_valid(banner): return
    banner.text = "WING SYNC   /   "+message.left(175).replace("\n"," ")
    hide_after = Time.get_ticks_msec()+seconds*1000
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
    if not resume_info.is_empty():
        var data = JSON.parse_string(resume_info)
        resume_info = ""
        if data is Dictionary and data.get("v")==1 and data.get("host") is String and data.get("port")!=null:
            resumed = true
            _resume(data)

func _resume(data: Dictionary):
    await get_tree().create_timer(1.0).timeout
    if not is_instance_valid(browser) or not original.is_valid(): return
    if mods.safe_mode or str(mods.get("off_reason"))!="":
        _notice(_t("Mods failed to load. Rejoin canceled.","游戏未正常加载 MOD，已停止重连。"),12)
        return
    _notice(_t("Host mods applied. Rejoining…","已应用房主 MOD，正在重新加入 …"))
    print("WingSync: resuming original join")
    original.call(data.host,int(data.port),str(data.get("password","")),str(data.get("label","")),0,null)
    data.clear()

func _id() -> String:
    return Crypto.new().generate_random_bytes(16).hex_encode()

func _file(id: String, suffix: String) -> String:
    return base.path_join("Data/wing-"+id+"."+suffix)

func _flag(id: String, suffix: String) -> bool:
    var stream = FileAccess.open(_file(id,suffix),FileAccess.WRITE)
    if not stream: return false
    stream.store_string("1")
    stream.close()
    return true

func _reply(id: String) -> String:
    var path := _file(id,"reply")
    if not FileAccess.file_exists(path): return ""
    var line := FileAccess.get_file_as_string(path)
    DirAccess.remove_absolute(ProjectSettings.globalize_path(path))
    return line

func _before_join(host: String,port: int,password: String,label: String,local_port: int,via):
    if not token.is_empty() or not original.is_valid(): return
    var args := [host,port,password,label,local_port,via]
    if is_instance_valid(sheet): sheet.hide()
    # A relay object is bound to a particular process. Never substitute the relay endpoint for the room.
    if via!=null or resumed or mods.safe_mode or FileAccess.file_exists(base.path_join("Data/active.json")):
        original.callv(args)
        return
    if host.is_empty() or host.length()>255 or host.contains("/") or host.contains("\\") or host.contains('"'):
        original.callv(args)
        return
    token = _id()
    pending = args
    deadline = Time.get_ticks_msec()+90000
    _notice(_t("Checking host mods…","正在检查房主 MOD …"),90)
    # No passwords in URLs, process arguments, settings, packages or log messages.
    OS.set_environment(REQUEST,JSON.stringify({"v":1,"host":host,"port":port,"password":password,"label":label}))
    var ids := _active_ids(live.boot if live!=null else mods.active)
    var pid := OS.create_process(worker,["--join",str(OS.get_process_id()),token,host,DisplayServer.get_name(),ids],false)
    OS.unset_environment(REQUEST)
    if pid<=0: _continue_native("VANILLA")

func _continue_native(result: String):
    var args := pending
    pending = []
    token = ""
    if result=="MATCH": _notice(_t("Mods match. Joining…","MOD 已匹配，正在加入 …"),3)
    elif result=="LOADED": _notice(_t("Host mods loaded. Joining…","已实时加载房主 MOD，正在加入 …"),4)
    elif result=="VANILLA": banner.hide()
    else: _notice(result.trim_prefix("ERROR "),10)
    if is_instance_valid(browser) and original.is_valid(): original.callv(args)

func _active_ids(entries: Array) -> String:
    var ids := PackedStringArray()
    for m in entries:
        if not m is Dictionary: return "unsupported"
        for path in mods.files_of(m):
            if str(path).trim_prefix("res://").begins_with("data/"):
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
    var now := Time.get_ticks_msec()
    if now<tick or not is_instance_valid(banner): return
    tick = now+150
    if banner.visible and now>hide_after: banner.hide()
    if not is_instance_valid(browser): _bind_menu()
    if not token.is_empty():
        var result := _reply(token)
        if result.begins_with("LIVE "):
            var items = JSON.parse_string(result.substr(5))
            if live!=null and items is Array and _offline() and live.remote(items,token):
                _flag(token,"done")
                following = true
                joined_at = now
                _continue_native("LOADED")
                return
            result = "RESTART"
        if result=="MATCH" and live!=null and not live.layers.is_empty():
            if not live.reset():
                _continue_native("ERROR "+live.fault)
                return
        if result=="RESTART":
            if not is_instance_valid(browser) or not _flag(token,"go"):
                _continue_native(_t("ERROR Couldn't confirm the switch. Keeping your setup.","ERROR 未能确认切换，保留原配置。"))
                return
            token = ""
            pending.clear()
            _notice(_t("Applying host mods. NDIV will restart and rejoin automatically.","正在应用房主 MOD，游戏将自动重启并重新加入 …"))
            print("WingSync: staging verified, restarting")
            set_process(false)
            await get_tree().create_timer(0.7).timeout
            get_tree().quit()
            return
        if not result.is_empty(): _continue_native(result)
        elif now>=deadline: _continue_native(_t("ERROR Sync timed out. Keeping your setup.","ERROR 同步超时，使用原配置。"))
    if not is_instance_valid(net): return
    var hosting := not _offline() and bool(net.is_host())
    if following and _offline() and now-joined_at>8000 and is_instance_valid(browser):
        if live.reset():
            following=false
            _notice(_t("Session mods unloaded.","已卸载本次联机的临时 MOD。"),3)
        else:
            following=false
            _notice(live.fault)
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
            _notice(result.trim_prefix("ERROR "),10)

func _exit_tree():
    if not server_token.is_empty(): _stop_server()
    if live!=null: live.finish()

func _offline() -> bool:
    var peer = multiplayer.multiplayer_peer
    return peer==null or peer is OfflineMultiplayerPeer or peer.get_connection_status()==MultiplayerPeer.CONNECTION_DISCONNECTED

func _idle() -> bool:
    return _offline() and token.is_empty() and not following and not resumed and not mods.safe_mode and is_instance_valid(browser) and get_tree().current_scene==get_node_or_null("/root/Menu")

func _input(event):
    if not event is InputEventKey or not event.pressed or event.echo or event.keycode!=KEY_F8: return
    if live==null or not _idle(): return
    get_viewport().set_input_as_handled()
    if is_instance_valid(sheet) and sheet.visible: sheet.hide()
    else: _open_sheet()

func _button(text: String, action: Callable) -> Button:
    var button=Button.new()
    button.text=text
    button.custom_minimum_size=Vector2(120,38)
    button.pressed.connect(action)
    return button

func _open_sheet():
    if not is_instance_valid(sheet):
        sheet=Window.new()
        sheet.title=_t("Wing Sync   /   Live Mod Manager","Wing Sync   /   动态 MOD 加载器")
        sheet.size=Vector2i(780,480)
        sheet.exclusive=true
        sheet.transient=true
        add_child(sheet)
        sheet.close_requested.connect(sheet.hide)
        sheet.window_input.connect(func(e):
            if e is InputEventKey and e.pressed and e.keycode in [KEY_ESCAPE,KEY_F8]: sheet.hide())
        var backdrop=ColorRect.new()
        backdrop.color=Color("101C29")
        sheet.add_child(backdrop)
        backdrop.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
        var box=VBoxContainer.new()
        sheet.add_child(box)
        box.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT,Control.PRESET_MODE_MINSIZE,22)
        box.add_theme_constant_override("separation",12)
        var heading=HBoxContainer.new()
        box.add_child(heading)
        var title=Label.new()
        title.size_flags_horizontal=Control.SIZE_EXPAND_FILL
        title.text=_t("Session mods","本次游戏   /   动态 MOD")
        title.add_theme_font_size_override("font_size",24)
        title.add_theme_color_override("font_color",Color("F5C567"))
        heading.add_child(title)
        heading.add_child(_button("English" if chinese else "简体中文",_switch_language))
        var help=Label.new()
        help.text=_t("Load JSON-only callsigns, guns, shields and custom missions. If two mods change the same file, the last one in the list wins.","支持呼号、枪械、盾牌和自定义任务的纯 JSON 包。加载顺序以后加载的为准。")
        help.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
        box.add_child(help)
        var scroller=ScrollContainer.new()
        scroller.size_flags_vertical=Control.SIZE_EXPAND_FILL
        box.add_child(scroller)
        rows=VBoxContainer.new()
        rows.size_flags_horizontal=Control.SIZE_EXPAND_FILL
        scroller.add_child(rows)
        message=Label.new()
        message.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
        message.add_theme_color_override("font_color",Color("93DCD0"))
        box.add_child(message)
        var buttons=HBoxContainer.new()
        box.add_child(buttons)
        buttons.add_child(_button(_t("Refresh","刷新列表"),func():
            if _idle():
                mods.refresh()
                _list_mods()))
        buttons.add_child(_button(_t("Reset session","卸载本次加载"),func():
            if _idle():
                message.text=_t("Startup mods restored.","已恢复启动时的 MOD。") if live.reset() else live.fault
                _list_mods()))
        buttons.add_child(_button(_t("Host sharing…","房主分享 …"),_sharing_options))
        var spacer=Control.new()
        spacer.size_flags_horizontal=Control.SIZE_EXPAND_FILL
        buttons.add_child(spacer)
        buttons.add_child(_button(_t("Close","返回游戏"),sheet.hide))
    message.text=_t("Changes last for this session. Use the game's MODS menu to manage startup mods.","不修改启动配置。已随游戏启动的 MOD 请在原版 MODS 中管理。")
    _list_mods()
    if DisplayServer.get_name()=="headless": sheet.show()
    else: sheet.popup_centered()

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
    for item in ordered:
        var row=HBoxContainer.new()
        rows.add_child(row)
        var caption=Label.new()
        caption.size_flags_horizontal=Control.SIZE_EXPAND_FILL
        caption.clip_text=true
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
                shift.custom_minimum_size.x=66
                shift.disabled=index+delta<0 or index+delta>=live.layers.size()
                row.add_child(shift)
        var action=_button(_t("Unload","卸载") if is_loaded else _t("Load","加载"),_toggle.bind(item))
        if active.has(item.id) or not item.ok:
            action.text=_t("At startup","启动时已加载") if active.has(item.id) else _t("Unavailable","不可用")
            action.disabled=true
        row.add_child(action)

func _toggle(item: Dictionary):
    if not _idle(): return
    if live.toggle(item):
        message.text=(_t("Loaded   ","已加载   ") if live.index(item.id)!=-1 else _t("Unloaded   ","已卸载   "))+str(item.name)
    else: message.text=live.fault
    _list_mods()

func _shift(id: String, delta: int):
    if not _idle(): return
    message.text=_t("Order updated. Hover over a warning to see which mod takes priority.","顺序已更新。悬停在冲突项目上可查看生效的 MOD。") if live.move_layer(id,delta) else live.fault
    _list_mods()

func _sharing_options():
    if not _idle(): return
    if not is_instance_valid(share_dialog):
        share_dialog=ConfirmationDialog.new()
        share_dialog.title=_t("Host sharing   /   TCP 17779","房主分享   /   TCP 17779")
        share_dialog.transient=true
        share_dialog.exclusive=true
        share_dialog.ok_button_text=_t("Save","保存授权")
        share_dialog.cancel_button_text=_t("Cancel","取消")
        sheet.add_child(share_dialog)
        share_dialog.confirmed.connect(_save_sharing)
        var stack=VBoxContainer.new()
        stack.custom_minimum_size=Vector2(592,300)
        share_dialog.add_child(stack)
        var note=Label.new()
        note.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
        note.text=_t("While you host, anyone who can reach TCP port 17779 can see your active data mods and download the files you select. Your room password does not protect these downloads. Only share files you have permission to distribute.","开房时自动公开已加载的数据 MOD 清单。勾选的可分享文件可被能连到此端口的人下载，不受房间密码保护。请只勾选有权分发的内容。关闭服务请取消第一项。")
        stack.add_child(note)
        var scroll=ScrollContainer.new()
        scroll.size_flags_vertical=Control.SIZE_EXPAND_FILL
        stack.add_child(scroll)
        share_rows=VBoxContainer.new()
        scroll.add_child(share_rows)
    for child in share_rows.get_children():
        share_rows.remove_child(child)
        child.queue_free()
    var path=base.path_join("Data/share.txt")
    var enabled=FileAccess.file_exists(path)
    var allowed=FileAccess.get_file_as_string(path).split("\n") if enabled else PackedStringArray()
    var service=CheckBox.new()
    service.text=_t("Enable sharing while hosting","开房时启用同步服务")
    service.button_pressed=enabled
    share_rows.add_child(service)
    for item in mods.found:
        if not item.ok or item.id in ["example_callsigns","example_equipment"]: continue
        if _active_ids([item])=="ids:": continue
        var check=CheckBox.new()
        check.text=_t("Share   ","传输   ")+str(item.id)+"    "+str(item.version)
        check.set_meta("mod_id",item.id)
        check.button_pressed=allowed.has(item.id)
        share_rows.add_child(check)
    share_dialog.popup_centered()

func _save_sharing():
    if not _idle(): return
    var path=base.path_join("Data/share.txt")
    if not share_rows.get_child(0).button_pressed:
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
