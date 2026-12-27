extends Node
# Native in-game Keep manager. The local C# worker owns inspection, dependency
# resolution, confirmation binding and installation. This UI never writes ZIPs.
const LIMIT_REQUEST:=65536
const LIMIT_REPLY:=2097152
var wing
var base: String
var window: Window
var opened:=false
var built_chinese:=false
var review: Window
var picker: FileDialog
var rows: VBoxContainer
var status: Label
var receipt_label: Label
var mode: OptionButton
var folder_row: HBoxContainer
var folder: LineEdit
var destination_hint: Label
var browse_button: Button
var review_button: Button
var refresh_button: Button
var close_button: Button
var checkboxes: Array[CheckBox]=[]
var token := ""
var phase := ""
var pid := 0
var deadline := 0
var poll_at := 0
var last_receipt := ""
var last_receipt_name := ""
var receipt_regex:=RegEx.new()

func setup(owner):
    wing=owner
    base=wing.base.path_join("Data")
    receipt_regex.compile("^keep-[0-9a-f]{32}\\.receipt$")
    _read_receipt(false)
    if not last_receipt.is_empty():
        wing._notice(last_receipt,16,last_receipt.begins_with(_t("Keep failed:","保留失败：")))

func _t(en: String,zh: String) -> String:
    return wing._t(en,zh)

func active() -> bool:
    return not token.is_empty() or opened

func relayout():
    if is_instance_valid(window) and window.visible: wing._fit(window,Vector2i(860,620))
    if is_instance_valid(review) and review.visible: wing._fit(review,Vector2i(760,540))
    if is_instance_valid(picker) and picker.visible: wing._fit(picker,Vector2i(760,540))

func _address(key: String, suffix: String) -> String:
    return base.path_join("keep-"+key+"."+suffix)

func _write(suffix: String, value: String) -> bool:
    var path:=_address(token,suffix)
    var part:=path+".writing"
    if FileAccess.file_exists(path) or FileAccess.file_exists(part): return false
    if value.to_utf8_buffer().size()>LIMIT_REQUEST: return false
    var out=FileAccess.open(part,FileAccess.WRITE)
    if not out: return false
    out.store_string(value)
    out.close()
    if DirAccess.rename_absolute(part,path)==OK: return true
    DirAccess.remove_absolute(part)
    return false

func _read(key: String,suffix: String,consume:=true):
    var path:=_address(key,suffix)
    if not FileAccess.file_exists(path): return null
    var f=FileAccess.open(path,FileAccess.READ)
    var parsed=null
    if f:
        if f.get_length()<=LIMIT_REPLY: parsed=JSON.parse_string(f.get_as_text())
        f.close()
    if consume: DirAccess.remove_absolute(path)
    if not parsed is Dictionary:
        return {"status":"error","error":_t("Invalid local helper response.","本地辅助程序响应无效。")}
    return parsed

func _outcome(data: Dictionary) -> String:
    match str(data.get("status","")):
        "saved":
            var text:=_t("Saved ","已保存 ")+str(int(data.get("written",0)))+_t(", identical already present "," 个，已有相同内容 ")+str(int(data.get("existing",0)))+_t(". No settings changed."," 个。未更改设置。")
            if data.get("mode","")=="game": text+=" "+_t("Enable them manually in the game's MODS menu.","请在游戏 MODS 菜单手动启用。")
            return text
        "canceled": return _t("Canceled. Nothing changed.","已取消。没有进行更改。")
        _: return _t("Keep failed: ","保留失败：")+str(data.get("error",_t("Unknown local helper error.","未知本地辅助程序错误。"))).left(800)

func _read_receipt(consume: bool):
    var dir=DirAccess.open(base)
    if not dir: return
    var latest:=""
    var stamp:=0
    for name in dir.get_files():
        if receipt_regex.search(name)==null: continue
        var timestamp:=int(FileAccess.get_modified_time(base.path_join(name)))
        if latest.is_empty() or timestamp>stamp:
            latest=name
            stamp=timestamp
    if latest.is_empty(): return
    var key:=latest.trim_prefix("keep-").trim_suffix(".receipt")
    var data=_read(key,"receipt",consume)
    if data is Dictionary:
        last_receipt=_outcome(data)
        last_receipt_name=latest
        if consume: DirAccess.remove_absolute(_address(key,"result"))

func open():
    if not wing._idle(): return
    if is_instance_valid(window) and built_chinese!=wing.chinese:
        window.queue_free()
        window=null
    if not is_instance_valid(window):
        _build()
    opened=true
    if is_instance_valid(wing.sheet):
        wing.sheet.exclusive=false
        wing.sheet.hide()
    window.exclusive=true
    _read_receipt(true)
    receipt_label.text=last_receipt
    receipt_label.tooltip_text=last_receipt
    receipt_label.visible=not last_receipt.is_empty()
    wing._fit(window,Vector2i(860,620),true)
    _refresh()

func _build():
    window=Window.new()
    window.title=_t("Wing Sync   /   Keep downloads","Wing Sync   /   保留下载")
    window.transient=true
    window.exclusive=false
    wing.add_child(window)
    built_chinese=wing.chinese
    window.close_requested.connect(_close)
    window.window_input.connect(func(e):
        if e is InputEventKey and e.pressed and not e.echo and e.keycode in [KEY_ESCAPE,KEY_F8]: _close())
    var box=wing._frame(window)
    box.add_child(wing._label(_t("Keep downloaded mods","保留下载的 MOD"),22,"F5C567"))
    box.add_child(wing._label(_t("Select verified downloads. Nothing is enabled or added to the load order automatically.","选择已验证的下载。不会自动启用 MOD 或修改加载顺序。"),15,"B9CBD8"))
    receipt_label=wing._label("",15,"93DCD0")
    receipt_label.max_lines_visible=2
    box.add_child(receipt_label)
    receipt_label.hide()
    rows=wing._scroll(box)
    var destination=HBoxContainer.new()
    destination.add_theme_constant_override("separation",8)
    box.add_child(destination)
    var caption=wing._label(_t("Destination","保存位置"),16,"B9CBD8")
    caption.custom_minimum_size.x=92
    destination.add_child(caption)
    mode=OptionButton.new()
    mode.add_item(_t("Install to NDIV (after exit)","安装到 NDIV（退出后）"),0)
    mode.add_item(_t("Add to Mod Manager store","加入 MOD 管理器仓库"),1)
    mode.add_item(_t("Export ZIPs","导出 ZIP"),2)
    mode.size_flags_horizontal=Control.SIZE_EXPAND_FILL
    mode.custom_minimum_size.y=38
    destination.add_child(mode)
    mode.item_selected.connect(func(_i): _choose_mode())
    folder_row=HBoxContainer.new()
    box.add_child(folder_row)
    folder=LineEdit.new()
    folder.placeholder_text=_t("Choose an existing folder outside the game","选择游戏目录之外的已有文件夹")
    folder.size_flags_horizontal=Control.SIZE_EXPAND_FILL
    folder_row.add_child(folder)
    folder.text_changed.connect(func(_text): _buttons())
    browse_button=wing._button(_t("Browse…","浏览…"),_browse)
    browse_button.custom_minimum_size.x=104
    folder_row.add_child(browse_button)
    destination_hint=wing._label("",15,"F5C567")
    box.add_child(destination_hint)
    status=wing._label("",15,"93DCD0")
    status.max_lines_visible=3
    box.add_child(status)
    var actions=GridContainer.new()
    actions.columns=3
    actions.add_theme_constant_override("h_separation",8)
    box.add_child(actions)
    refresh_button=wing._button(_t("Refresh","刷新"),_refresh)
    review_button=wing._button(_t("Review selected","复核所选 MOD"),_begin_review)
    close_button=wing._button(_t("Close","关闭"),_close)
    wing._primary(review_button)
    for b in [refresh_button,review_button,close_button]:
        b.size_flags_horizontal=Control.SIZE_EXPAND_FILL
        actions.add_child(b)
    _choose_mode()

func _choose_mode():
    var external=mode.get_selected_id()!=0
    folder_row.visible=external
    if mode.get_selected_id()==0:
        destination_hint.text=_t("After you confirm, NDIV will exit normally. ZIPs are saved only after the game is closed.","确认后 NDIV 将正常退出。只在游戏关闭后才会保存 ZIP。")
    elif mode.get_selected_id()==1:
        destination_hint.text=_t("Choose the manager's configured Mods store, not the game's mods folder.","选择管理器配置的 Mods 仓库，不是游戏的 mods 目录。")
    else:
        destination_hint.text=_t("Choose a separate export folder. ZIPs can then be imported manually.","选择独立导出目录，稍后可以手动导入 ZIP。")
    _buttons()

func _browse():
    if not token.is_empty(): return
    if is_instance_valid(picker):
        picker.exclusive=false
        picker.hide()
        picker.queue_free()
    picker=FileDialog.new()
    picker.title=_t("Choose an existing folder","选择已有文件夹")
    picker.access=FileDialog.ACCESS_FILESYSTEM
    picker.file_mode=FileDialog.FILE_MODE_OPEN_DIR
    picker.use_native_dialog=false
    picker.transient=true
    picker.exclusive=true
    picker.wrap_controls=false
    picker.theme=wing._ui_theme()
    window.add_child(picker)
    picker.current_dir=folder.text if DirAccess.dir_exists_absolute(folder.text) else OS.get_system_dir(OS.SYSTEM_DIR_DOCUMENTS)
    picker.dir_selected.connect(func(path):
        folder.text=path
        picker.exclusive=false
        picker.hide()
        _buttons())
    picker.canceled.connect(func(): picker.exclusive=false; picker.hide())
    picker.close_requested.connect(func(): picker.exclusive=false; picker.hide())
    wing._fit(picker,Vector2i(760,540),true)

func _set_status(text: String,error:=false):
    if not is_instance_valid(status): return
    status.text=text
    status.tooltip_text=text
    status.add_theme_color_override("font_color",Color("FFB0A2" if error else "93DCD0"))

func _selected() -> Array[String]:
    var selected: Array[String]=[]
    for cb in checkboxes:
        if is_instance_valid(cb) and cb.button_pressed:
            selected.append(str(cb.get_meta("digest")))
    return selected

func _buttons():
    if not is_instance_valid(review_button): return
    var busy:=not token.is_empty()
    refresh_button.disabled=busy
    mode.disabled=busy
    folder.editable=not busy
    browse_button.disabled=busy
    close_button.disabled=phase in ["approved","queued"]
    review_button.disabled=busy or _selected().is_empty() or (mode.get_selected_id()!=0 and folder.text.strip_edges().is_empty())
    for cb in checkboxes:
        if is_instance_valid(cb): cb.disabled=busy

func _start(action: String, request: Dictionary={}) -> bool:
    if not token.is_empty(): return false
    token=wing._id()
    phase=action
    deadline=Time.get_ticks_msec()+155000
    if action=="review" and not _write("request",JSON.stringify(request)):
        token=""; phase=""
        _set_status(_t("Could not save the local review request.","无法保存本地复核请求。"),true)
        _buttons()
        return false
    pid=OS.create_process(wing.worker,["--keep-"+action,str(OS.get_process_id()),token],false)
    if pid<1:
        if action=="review": DirAccess.remove_absolute(_address(token,"request"))
        token=""; phase=""
        _set_status(_t("Could not start the Keep helper.","无法启动保留辅助程序。"),true)
        _buttons()
        return false
    _buttons()
    return true

func _refresh():
    if not token.is_empty(): return
    for child in rows.get_children():
        rows.remove_child(child)
        child.queue_free()
    checkboxes.clear()
    _set_status(_t("Reading your verified download cache…","正在读取已验证下载的缓存…"))
    _start("list")

func _show_list(data: Dictionary):
    if not is_instance_valid(rows): return
    var choices=data.get("mods",[])
    if not choices is Array: choices=[]
    for item in choices:
        if not item is Dictionary: continue
        var hash:=str(item.get("digest",""))
        if hash.length()!=64: continue
        var card=PanelContainer.new()
        card.add_theme_stylebox_override("panel",wing._surface("172534","40596B",5,7))
        rows.add_child(card)
        var content=VBoxContainer.new()
        card.add_child(content)
        var cb=CheckBox.new()
        cb.text=str(item.get("title",""))+"  v"+str(item.get("version",""))
        cb.clip_text=true
        cb.tooltip_text=cb.text
        cb.set_meta("digest",hash)
        cb.toggled.connect(func(_on): _buttons())
        content.add_child(cb)
        checkboxes.append(cb)
        var dependencies:=PackedStringArray()
        for dep in item.get("requires",[]): dependencies.append(str(dep))
        var description:=str(item.get("id",""))+"  •  SHA-256 "+hash.left(12)
        if not dependencies.is_empty(): description+=_t("   Requires: ","   依赖：")+", ".join(dependencies)
        var detail=wing._label(description,14,"B9CBD8")
        detail.tooltip_text=hash
        detail.max_lines_visible=2
        content.add_child(detail)
    if checkboxes.is_empty():
        rows.add_child(wing._label(_t("No cached downloads yet. Sync an eligible mod first.","没有下载缓存。请先同步符合条件的 MOD。"),16,"B9CBD8"))
    _set_status(str(checkboxes.size())+_t(" cached downloads. Each ZIP will be checked again before saving."," 个缓存下载。保存前将重新校验每个 ZIP。"))
    _buttons()

func _begin_review():
    if not token.is_empty(): return
    var selection:=_selected()
    if selection.is_empty(): return
    var options=["game","manager","export"]
    var selected_mode: String=options[mode.get_selected_id()]
    var path: String="" if mode.get_selected_id()==0 else folder.text.strip_edges()
    if selected_mode!="game" and path.is_empty(): return
    _set_status(_t("Checking the destination and resolving dependencies…","正在检查目标目录并解析依赖…"))
    _start("review",{"mode":selected_mode,"folder":path,"selected":selection})

func _show_review(data: Dictionary):
    review=Window.new()
    review.title=_t("Wing Sync   /   Confirm Keep","Wing Sync   /   确认保留")
    window.exclusive=false
    window.hide()
    review.transient=true
    review.exclusive=true
    wing.add_child(review)
    review.close_requested.connect(_decide.bind(false))
    review.window_input.connect(func(e):
        if e is InputEventKey and e.pressed and not e.echo and e.keycode==KEY_ESCAPE: _decide(false))
    var box=wing._frame(review)
    var game: bool=data.get("mode","")=="game"
    var export: bool=data.get("mode","")=="export"
    box.add_child(wing._label(_t("Review permanent copies","复核永久副本"),22,"F5C567"))
    var dest:=str(data.get("destination",""))
    var where=wing._label(_t("Destination: ","保存位置：")+(_t("NDIV game folder / mods","NDIV 游戏目录 / mods") if game else dest),14,"B9CBD8")
    where.tooltip_text=dest
    where.max_lines_visible=3
    box.add_child(where)
    var listing=RichTextLabel.new()
    listing.bbcode_enabled=false
    listing.selection_enabled=true
    listing.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
    listing.size_flags_vertical=Control.SIZE_EXPAND_FILL
    listing.custom_minimum_size.y=45
    var lines:=PackedStringArray()
    for item in data.get("mods",[]):
        var reason:=_t("Required dependency","所需依赖") if item.get("dependency",false) else _t("Selected","已选择")
        lines.append(reason+"   "+str(item.get("title",""))+" ("+str(item.get("id",""))+") v"+str(item.get("version",""))+"\nSHA-256: "+str(item.get("digest","")))
    listing.text="\n\n".join(lines)
    box.add_child(listing)
    var caution:=_t("Existing different mods will never be overwritten. No mods are enabled automatically. ","不会覆盖已有的不同 MOD，也不会自动启用。")
    if game: caution+=_t("Confirming exits NDIV normally. Installation happens only after the game closes; the result is shown next time.","确认将正常退出 NDIV。仅在关闭后安装，下次启动时显示结果。")
    elif export: caution+=_t("Exported ZIPs can be imported manually.","导出的 ZIP 可以手动导入。")
    else: caution+=_t("Refresh the Mod Manager and select these mods in its profile.","刷新 MOD 管理器并在其配置中选择 MOD。")
    box.add_child(wing._label(caution,15,"F5C567"))
    var action:=_t("Install & exit NDIV","安装并退出 NDIV") if game else (_t("Export selected ZIPs","导出所选 ZIP") if export else _t("Save to Manager","保存到管理器"))
    wing._footer(box,action,_decide.bind(true),_decide.bind(false),lines.is_empty())
    wing._fit(review,Vector2i(760,540),true)

func _dismiss_review():
    if is_instance_valid(review):
        review.exclusive=false
        review.hide()
        review.queue_free()
        review=null
        if opened and is_instance_valid(window):
            window.exclusive=true
            wing._fit(window,Vector2i(860,620),true)

func _decide(accept: bool):
    if phase!="await" or not is_instance_valid(review): return
    if not _write("allow" if accept else "cancel","1"):
        _set_status(_t("Could not save the decision. Nothing further was approved.","无法保存决定，没有进一步授权。"),true)
        return
    phase="approved" if accept else "canceling"
    deadline=Time.get_ticks_msec()+300000
    _dismiss_review()
    _set_status(_t("Applying the approved selection…","正在处理已确认的选择…") if accept else _t("Canceling…","正在取消…"))
    _buttons()

func _close():
    if phase in ["approved","queued"]: return
    opened=false
    if not token.is_empty():
        _write("cancel","1")
        phase="canceling"
        _set_status(_t("Canceling…","正在取消…"))
    _dismiss_review()
    if is_instance_valid(picker):
        picker.exclusive=false
        picker.hide()
    if is_instance_valid(window):
        window.exclusive=false
        window.hide()
    if is_instance_valid(wing.sheet):
        wing.sheet.exclusive=true
        wing._fit(wing.sheet,Vector2i(860,600),true)

func _finish(data: Dictionary):
    var old:=token
    token=""
    phase=""
    pid=0
    _dismiss_review()
    var text:=_outcome(data)
    var error: bool=data.get("status","")=="error"
    _set_status(text,error)
    if opened:
        if FileAccess.file_exists(_address(old,"receipt")): DirAccess.remove_absolute(_address(old,"receipt"))
    elif data.get("status","")!="canceled":
        last_receipt=text
        wing._notice(text,14,error)
    _buttons()

func _game_exit():
    if phase!="approved": return
    phase="queued"
    opened=false
    _buttons()
    if is_instance_valid(review): review.hide()
    if is_instance_valid(window): window.hide()
    if is_instance_valid(wing.sheet): wing.sheet.hide()
    wing._notice(_t("Exiting NDIV to save reviewed mods. The result appears next time.","正在退出 NDIV 以保留已审核的 MOD。下次启动显示结果。"),12)
    await get_tree().create_timer(0.7).timeout
    get_tree().quit()

func _process(_dt):
    if token.is_empty(): return
    var now:=Time.get_ticks_msec()
    if now<poll_at: return
    poll_at=now+150
    var data=_read(token,"result")
    if data is Dictionary:
        _finish(data)
        return
    if phase in ["list","canceling"]:
        data=_read(token,"list")
        if data is Dictionary:
            var show:=phase=="list"
            token="";phase="";pid=0
            if show and data.get("status","")=="list": _show_list(data)
            elif show: _set_status(_outcome(data),true)
            _buttons()
            return
    if phase in ["review","canceling"]:
        data=_read(token,"review")
        if data is Dictionary and phase=="review":
            if data.get("status","")!="review":
                _write("cancel","1");phase="canceling"
            else:
                phase="await"
                _show_review(data)
    if phase=="approved":
        data=_read(token,"queued")
        if data is Dictionary and data.get("status","")=="queued":
            _game_exit()
            return
    if now>deadline and phase in ["list","review","await"]:
        _write("cancel","1")
        phase="canceling"
        _dismiss_review()
        _set_status(_t("The review expired. Canceling…","复核已超时，正在取消…"),true)
    if phase!="queued" and pid>0 and OS.has_method("is_process_running") and not OS.is_process_running(pid):
        var last=_read(token,"result")
        if last is Dictionary:
            _finish(last)
        elif phase=="list":
            last=_read(token,"list")
            if last is Dictionary and last.get("status","")=="list":
                token="";phase="";pid=0
                _show_list(last)
            else: _finish({"status":"error","error":_t("The local helper exited without a result. Check your support log.","本地辅助程序未返回结果，请检查诊断日志。")})
        else: _finish({"status":"error","error":_t("The local helper exited without a result. Check your support log.","本地辅助程序未返回结果，请检查诊断日志。")})

func _exit_tree():
    if not token.is_empty() and phase not in ["approved","queued"]:
        _write("cancel","1")
