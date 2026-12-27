# Wing Sync

[English](README.md)

## 按 NDIV 游戏版本下载

| 游戏版本 | Wing Sync 下载 |
| --- | --- |
| 0.7.13-alpha | [v0.4.7-preview（Windows x64 预览版）](https://github.com/lan23333/WingSync/releases/tag/v0.4.7-preview) |
| 0.7.12-alpha | [v0.4.6-preview（Windows x64 预览版）](https://github.com/lan23333/WingSync/releases/tag/v0.4.6-preview) |
| 0.7.9-alpha | [v0.2.0（Windows x64）](https://github.com/lan23333/WingSync/releases/tag/v0.2.0) |

房主和访客须使用相同游戏版本及对应的 Wing Sync 版本。0.7.11 与其他未列出的版本尚未验证。下方主分支指南仍适用于 v0.2.0 / 0.7.9；0.7.12、0.7.13 请参阅各自预览版说明。


适用于 **Never Die in Vain 0.7.9-alpha** 的非官方游戏内 MOD 管理器。默认界面为英文，在主菜单按 **F8**，点右上角的 **简体中文** 即可切换。游戏本身的语言设置保持不变。

## NDIV 0.7.13-alpha 预览版：v0.4.7

0.7.13 兼容版本保留 WING SYNC 可见入口、可配置快捷键（默认 F9，不占用科技树 MOD 的 F8）、复核临时同步、换房恢复以及原生 Keep 保留下载。严格检查游戏版本，不会将明确仅支持 0.7.12 的 MOD 自动改标为 0.7.13。参阅[v0.4.7 使用说明](https://github.com/lan23333/WingSync/blob/v0.4.7-preview/README.zh-CN.md)、[0.7.13 兼容性与验证（英文）](https://github.com/lan23333/WingSync/blob/v0.4.7-preview/docs/compat-0713.md)及[换房、冲突与恢复场景](https://github.com/lan23333/WingSync/blob/v0.4.7-preview/docs/lobby-switch.zh-CN.md)。

**0.7.12-alpha** 的房主和访客继续使用 **v0.4.6-preview**，参阅[使用说明](https://github.com/lan23333/WingSync/blob/v0.4.6-preview/README.zh-CN.md)与[场景说明](https://github.com/lan23333/WingSync/blob/v0.4.6-preview/docs/lobby-switch.zh-CN.md)。0.7.9 的 v0.2.0 稳定版不受影响。更新前关闭 NDIV、完成未结束恢复事务，并保留 ModSync/Data、已安装的 MOD 和游戏存档。

## 当前预览版实机截图（v0.4.7 / 0.7.13-alpha）

0.7.13-alpha 原生界面实机验证截图。主菜单左上角和离线房间选择右下角显示 WING SYNC。房间列表故意留空，没有玩家或地址；尚未验证真实双机联机。截图中独立 OpenGL 测试的渲染器提示不是 Wing Sync 错误。

**主菜单：**

[![Wing Sync 0.7.13 主菜单入口](https://raw.githubusercontent.com/lan23333/WingSync/v0.4.7-preview/docs/screenshots/v0.4.7/main-menu.png)](https://github.com/lan23333/WingSync/blob/v0.4.7-preview/docs/screenshots/v0.4.7/main-menu.png)

**离线房间选择：**

[![Wing Sync 0.7.13 离线房间选择入口](https://raw.githubusercontent.com/lan23333/WingSync/v0.4.7-preview/docs/screenshots/v0.4.7/room-selection.png)](https://github.com/lan23333/WingSync/blob/v0.4.7-preview/docs/screenshots/v0.4.7/room-selection.png)

<details>
<summary>旧版预览截图（0.7.12-alpha / v0.4.6、v0.4.1–v0.4.2）</summary>

**v0.4.6 主菜单（0.7.12-alpha）：**

[![Wing Sync 0.7.12 主菜单入口](https://raw.githubusercontent.com/lan23333/WingSync/v0.4.6-preview/docs/screenshots/v0.4.6/main-menu.png)](https://github.com/lan23333/WingSync/blob/v0.4.6-preview/docs/screenshots/v0.4.6/main-menu.png)

**v0.4.6 离线房间选择：**

[![Wing Sync 0.7.12 离线房间选择入口](https://raw.githubusercontent.com/lan23333/WingSync/v0.4.6-preview/docs/screenshots/v0.4.6/room-selection.png)](https://github.com/lan23333/WingSync/blob/v0.4.6-preview/docs/screenshots/v0.4.6/room-selection.png)

### 历史预览版截图（v0.4.1–v0.4.2）

保留下方旧版会话管理、预览、下载与原生保留流程的真实截图。图中 F8 快捷键在 v0.4.6 已改为可配置快捷键（默认 F9）。

**历史 F8 会话管理（v0.4.1）：** 新的两行操作栏。

![Wing Sync F8 会话管理](docs/screenshots/v0.4.1/01-f8.png)

**查看房主 MOD：** 可滚动清单，确认、取消和风险提示始终可见。

![Wing Sync 房主 MOD 预览](docs/screenshots/v0.4.1/02-review.png)

**下载进度：** 实际已传输字节、速度与剩余时间。

![Wing Sync 实时下载进度](docs/screenshots/v0.4.1/03-transfer.png)

**保留下载：** 完全使用游戏内原生 Godot 界面，选择缓存 MOD 及保存位置，不再弹出 Windows 窗口。

![Wing Sync 原生永久保留界面](docs/screenshots/v0.4.2/01-native-keep.png)

**永久安装复核：** 显示精确文件哈希和依赖；需明确确认安装并退出游戏（中文 960×540）。

![Wing Sync 永久安装复核](docs/screenshots/v0.4.2/02-review-zh.png)

**下次启动回执：** 退出游戏后才写入，MOD 不会自动启用。

![Wing Sync 安装回执](docs/screenshots/v0.4.2/03-installed-receipt.png)

**传输中断：** 960×540 下的中文错误提示。

![Wing Sync 中文错误提示](docs/screenshots/v0.4.1/05-error-zh.png)

</details>

## 稳定版 v0.2.0 指南（NDIV 0.7.9-alpha）

### 安装与卸载

关闭游戏，从 Releases 下载 Windows x64 安装包，将其中唯一的 `ModSync` 文件夹解压到 `NDIV.exe` 旁边。不要改名，也不要放进 `mods`。建议使用 Windows x64 和 .NET Framework 4.8 或更新版本，无需另装 Godot。

| 文件 | 用途 |
| --- | --- |
| `Play.cmd` | 临时启用并启动游戏。正常退出几秒后撤销本次注册。之前已安装的版本会保留。 |
| `Install.cmd` | 注册到游戏目录的 `override.cfg`，以后直接启动 `NDIV.exe`。移动游戏目录后重新运行一次。 |
| `Uninstall.cmd` | 退出游戏后运行，移除 Wing Sync 注册项。成功后可以移走整个 `ModSync` 文件夹。 |

游戏会显示 **CODE MOD**。工具不会修改游戏主程序或原始资源包。

## 游戏内操作

- 在离线主菜单按 **F8**，可加载、卸载、上下移动 MOD。悬停在冲突提示上可以查看覆盖关系。点击“卸载本次加载”可恢复启动时的状态。
- 热加载适用于纯 JSON 的呼号、枪械、盾牌和自定义任务。每次游戏最多 32 个热加载 MOD、合计 16 MiB，每个 MOD 最多 512 个文件。资源类文件和启动时已加载的 MOD 可能需要重启。

## 联机前查看清单与选机

房主和玩家都需要安装 **v0.2.0**。旧版的直连协议没有清单预览。房主打开 **F8 → Host sharing**，勾选启用服务，选择有权分发的 MOD ID 并保存。开房时会提供已加载的数据 MOD 清单和获准分享的 TSF 机甲。游戏自带示例由玩家各自提供。

玩家打开 **MULTIPLAYER → JOIN WING**，在房间列表或直连地址旁选择操作。

| 按钮 | 效果 |
| --- | --- |
| **Sync Mod** | 先看清单，确认同步后留在菜单。去 **SETTINGS → TSF MODEL** 或 **HANGAR → LOADOUT → MACHINE** 选机，然后再点 **JOIN**。 |
| **JOIN** | 需要改动时先弹出清单，确认 **Sync & Join** 后同步并尝试入房。已匹配时可直接加入。 |
| **Cancel** | 取消预览，不请求 MOD 文件，不改配置，也不入房。 |

清单列出名称、ID、版本、包大小、加载顺序、替换和临时停用项，以及下载总量。缺少标为“仅本地匹配”的版本时，确认按钮会禁用。直连模式只请求缺少的包，下载前发现清单变动会中止。未分享的外观 MOD 不在同步清单内。

支持的 JSON 数据可实时加载。新增 **[TSF]** 机甲、启动时已加载的 MOD 变动或其他资源可能触发自动重启，会看到加载画面。**Sync Mod** 重启后仍停在菜单，**Sync & Join** 重启后尝试自动重连。没有同步服务时只有普通 **JOIN** 会继续原版连接。中继连接跳过同步。

机甲包应包含配对的 `tsf/<id>/tsf.json` 和 `tsf/<id>/<id>.glb`，模型使用内嵌资源。直连传输上限为 128 个 MOD，压缩后共 256 MiB，解压后共 512 MiB。文件校验无法保证所有机甲或玩法数据都能正常使用。

## 网络与恢复

仅与可信任的玩家使用。房主开启分享后，服务在开房期间监听 IPv4 TCP 17779。此通道没有加密或身份验证，房间密码也不保护下载。能访问该端口的人都可以读取清单并下载已授权的文件。建议通过私人网络使用或将访问范围限定为好友。工具不会代改防火墙或路由器。自动重启时，原始入房请求通过本机子进程的环境变量传递，不写入同步包。

如需静态托管，房主可以运行 `NDIV-ModSync.exe` 导出同步包后自行上传。玩家在 `ModSync\Data\sources.txt` 中按每行 `房主地址=HTTPS直链` 设置固定来源。使用带校验值且支持 HTTP 分段请求的链接。游戏内会先获取清单，确认变更后再下载完整同步包。

热加载的联机 MOD 在退房回到离线菜单后恢复。尚未入房时可用 **F8 → Reset session** 撤销预同步。自动重启应用的配置会保留到**完全退出游戏**。期间请勿手动改动启动 MOD 列表。建议退出前切回本地已有的机甲。Wing Sync 只还原 MOD 文件和加载顺序，存档和配装中的引用仍可能保留。

设置、分享权限、下载缓存和恢复记录都保存在 `ModSync\Data`，请勿对外分享。重启切换可能临时调整游戏的 `mods` 目录和 `settings.cfg` 中的 MOD 列表，正常退出后会还原。异常中断时，请先关闭游戏，在 `NDIV-ModSync.exe` 中点击 **Restore setup**，恢复成功后再卸载。安装或临时启动出现错误时查看 `ModSync\last-error.txt`。

本地已测试回环同步、装备热加载与恢复、重启后重新发起连接。尚未完成两台电脑之间的公网实战测试。发布包不包含游戏文件。
