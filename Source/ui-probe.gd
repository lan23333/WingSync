extends Node

var failures: Array[String]=[]
var checks := 0

func _ready():
    get_tree().root.gui_embed_subwindows=true
    call_deferred("run")

func check(condition: bool, msg: String):
    checks+=1
    if condition:
        print("UI CHECK PASS ",msg)
    else:
        print("UI CHECK FAIL ",msg)
        failures.append(msg)

func buttons(root: Node) -> Array[Button]:
    var found: Array[Button]=[]
    if root is Button and root.is_visible_in_tree(): found.append(root)
    for c in root.get_children(true):
        found.append_array(buttons(c))
    return found

func find_button(root: Node, candidates: Array) -> Button:
    for b in buttons(root):
        if candidates.has(b.text.strip_edges()): return b
    return null

func inspect(win: Window, name: String, required: Array):
    var outer=get_tree().root.size
    var inside=Vector2(win.size)
    print("UI GEOMETRY ",name," window=",inside," parent=",outer)
    check(win.size.x<=outer.x and win.size.y<=outer.y-24,name+" contained by game viewport")
    for label in required:
        var b=find_button(win,[label])
        if b==null:
            check(false,name+" missing "+label)
            continue
        var rect=b.get_global_rect()
        print("UI BUTTON ",name," ",label," rect=",rect)
        check(rect.position.x>=-1 and rect.position.y>=-1 and rect.end.x<=inside.x+1 and rect.end.y<=inside.y+1,name+" button visible "+label)
    if OS.get_environment("WING_UI_CAPTURE")!="":
        await RenderingServer.frame_post_draw
        var im=get_tree().root.get_texture().get_image()
        if not im.is_empty():
            im.save_png(OS.get_environment("WING_UI_CAPTURE").path_join(name+".png"))

func run():
    var wing=get_node_or_null("/root/WingSync")
    for i in range(80):
        if wing!=null and is_instance_valid(wing.browser): break
        await get_tree().create_timer(0.1).timeout
    if wing==null or not is_instance_valid(wing.browser):
        check(false,"native hooks")
        get_tree().quit(1)
        return
    await get_tree().create_timer(0.6).timeout
    var intro=find_button(get_tree().root,["MAIN MENU"])
    if intro!=null and intro.is_visible_in_tree(): intro.pressed.emit()
    await get_tree().create_timer(0.35).timeout
    var zh=wing.chinese
    wing._open_sheet()
    await get_tree().create_timer(0.4).timeout
    await inspect(wing.sheet,"f8",["刷新列表","卸载本次加载","房主分享 …","保留下载","复制诊断日志","返回游戏"] if zh else ["Refresh","Reset session","Host sharing…","Keep downloads","Copy support log","Close"])
    wing._sharing_options()
    await get_tree().create_timer(0.4).timeout
    await inspect(wing.share_dialog,"sharing",["保存授权","取消"] if zh else ["Save","Cancel"])
    wing.share_dialog.hide()
    wing.sheet.hide()
    var lines: Array[String]=[]
    var sizes: Array[int]=[]
    for i in range(48):
        lines.append("Install    Long demonstration mod title "+str(i)+" (synthetic_demo_"+str(i)+") v0.1")
        sizes.append(123456)
    wing.sync_only=true
    wing._preview({"blocked":false,"download":5925888,"restart":false,"lines":lines,"sizes":sizes})
    await get_tree().create_timer(0.4).timeout
    await inspect(wing.review,"review",["同步 MOD","取消"] if zh else ["Sync Mod","Cancel"])
    wing._dismiss()
    print("UI LAYOUT COMPLETE checks=",checks," failures=",failures.size())
    get_tree().quit(0 if failures.is_empty() and checks>=13 else 1)