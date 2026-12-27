# Wing Sync

[下载 Windows x64 版](https://github.com/lan23333/WingSync/releases) · [English](README.md)

0.7.13-alpha 下载 **WingSync-v0.4.7-preview-win-x64.zip**。从旧预览版更新前请关闭 NDIV；如果有未完成的临时恢复事务，先在旧版 helper 中完成 Restore setup。只替换分发的程序文件，保留 ModSync/Data、原有 MOD 和游戏存档。不要删除恢复日志或恢复事务。 0.7.12-alpha 仍使用 v0.4.6-preview。

这是 **Never Die in Vain (NDIV)** 的非官方游戏内 MOD 工具。**0.7.9-alpha** 继续使用原稳定版 **v0.2.0**；**0.7.12-alpha** 使用 **Wing Sync v0.4.6-preview**；**0.7.13-alpha** 使用 **v0.4.7-preview**。预览版不是给 0.7.9 用的更新。标题/主菜单左上角或离线房间选择界面右下角点击 **WING SYNC**（也可按默认快捷键 **F9**），可在右上角切换简体中文。

## 游戏内截图

0.7.13-alpha（980d9d9+）原生界面实际测试截图。主菜单左上角、离线房间选择右下角分别显示 WING SYNC 按钮。空房间列表没有玩家或地址。图中渲染器提示来自独立测试时强制使用 OpenGL，并不是 Wing Sync 错误。

[![主菜单入口](https://raw.githubusercontent.com/lan23333/WingSync/v0.4.7-preview/docs/screenshots/v0.4.7/main-menu.png)](https://github.com/lan23333/WingSync/blob/v0.4.7-preview/docs/screenshots/v0.4.7/main-menu.png)

[![离线房间选择入口](https://raw.githubusercontent.com/lan23333/WingSync/v0.4.7-preview/docs/screenshots/v0.4.7/room-selection.png)](https://github.com/lan23333/WingSync/blob/v0.4.7-preview/docs/screenshots/v0.4.7/room-selection.png)

## 安装与卸载

关闭游戏，从 Releases 下载 Windows x64 安装包，将其中唯一的 `ModSync` 文件夹解压到 `NDIV.exe` 旁边。不要改名，也不要放进 `mods`。建议使用 Windows x64 和 .NET Framework 4.8 或更新版本，无需另装 Godot。

| 文件 | 用途 |
| --- | --- |
| `Play.cmd` | 临时启用并启动游戏。正常退出几秒后撤销本次注册。之前已安装的版本会保留。 |
| `Install.cmd` | 注册到游戏目录的 `override.cfg`，以后直接启动 `NDIV.exe`。移动游戏目录后重新运行一次。 |
| `Uninstall.cmd` | 退出游戏后运行，移除 Wing Sync 注册项。成功后可以移走整个 `ModSync` 文件夹。 |

游戏会显示 **CODE MOD**。工具不会修改游戏主程序或原始资源包。

## 游戏内操作

0.4.7 预览版继续采用 NDIV 深蓝灰 / 琥珀色的原生界面。保留下载界面现在完全在游戏内，支持滚动列表、游戏内目录选择及明确复核，无需单独的 Keep 窗口。

- Wing Sync 不再占用 **F8**，避免与 ResearchTree 科技树 MOD 主菜单快捷键冲突。界面右上角 **菜单键** 可选择 F9、F10、Ctrl+F9、Ctrl+F10、Ctrl+Shift+F9 或 Ctrl+Shift+F10；修改立即生效，并写入游戏目录的 ModSync/Data/menu-shortcut.txt。关闭游戏后删除此偏好文件可恢复 F9。只响应选定组合，不响应长按连发；Escape 仍可关闭。
- 在离线标题/主菜单左上角或离线房间选择界面右下角点击 **WING SYNC**（也可按默认快捷键 **F9**），可加载、卸载、上下移动 MOD。悬停在冲突提示上可以查看覆盖关系。点击“卸载本次加载”可恢复启动时的状态。
- 热加载适用于纯 JSON 的呼号、枪械、盾牌和自定义任务。热加载会话最多 32 个 MOD、合计 2,048 个文件和 16 MiB。超出热加载预算但符合传输要求的包改为重启加载。资源类文件和启动时已加载的 MOD 可能需要重启。

## 联机前查看清单与选机

0.7.13 的房主和玩家都应安装 **v0.4.7-preview**。直连传输协议不变，但会拒绝其他精确游戏版本的清单；不能与 0.7.12 或 0.7.9 的版本混用。只接受声明支持 0.7.13 或 0.7 系列并通过安全校验的 MOD，不会自动改写旧版 manifest。房主打开 **WING SYNC → Host sharing**，启用服务并选择有权分享的 MOD。游戏自带示例由各玩家自行安装。

玩家打开 **MULTIPLAYER → JOIN WING**，在房间列表或直连地址旁选择操作。

| 按钮 | 效果 |
| --- | --- |
| **Sync Mod** | 先看清单，确认同步后留在菜单。去 **SETTINGS → TSF MODEL** 或 **HANGAR → LOADOUT → MACHINE** 选机，然后再点 **JOIN**。 |
| **JOIN** | 需要改动时先弹出清单，确认 **Sync & Join** 后同步并尝试入房。已匹配时可直接加入。 |
| **Cancel** | 取消预览，不请求 MOD 文件，不改配置，也不入房。 |

清单列出名称、ID、版本、包大小、加载顺序、替换和临时停用项，以及下载总量。缺少标为“仅本地匹配”的版本时，确认按钮会禁用。直连模式只请求缺少的包，下载前发现清单变动会中止。未分享的外观 MOD 不在同步清单内。确认后，游戏内面板显示实际收到的字节数、进度、平滑下载速度和预计剩余时间，随后显示校验及准备阶段。

支持的 JSON 数据可实时加载。新增 **[TSF]** 机甲、启动时已加载的 MOD 变动或其他资源可能触发自动重启，会看到加载画面。**Sync Mod** 重启后仍停在菜单，**Sync & Join** 重启后尝试自动重连。没有同步服务时只有普通 **JOIN** 会继续原版连接。中继连接跳过同步。

TSF Builder 机体包须包含配对的 `tsf/<id>/tsf.json` 和内嵌资源的 `tsf/<id>/<id>.glb`。原版科技树 v4.1.6 中与同步相关的 62 个子包里，49 个可传，13 个必须在本地安装一致版本；另一个 0.7.12 原生数据移植版有 60 个可传子包。详情见[原生资源兼容清单（英文）](docs/native-asset-support.md)。配套脚本和全局缓存不传输。直连限制为 128 个 MOD、压缩 256 MiB、解压后 512 MiB，每个 ZIP 最多 8,192 项。 上述统计是 0.7.12 的历史实测，不代表所有旧包兼容 0.7.13。

## 网络与恢复

仅与可信任的玩家使用。房主开启分享后，服务在开房期间监听 IPv4 TCP 17779。此通道没有加密或身份验证，房间密码也不保护下载。能访问该端口的人都可以读取清单并下载已授权的文件。建议通过私人网络使用或将访问范围限定为好友。工具不会代改防火墙或路由器。自动重启时，原始入房请求通过本机子进程的环境变量传递，不写入同步包。

如需静态托管，房主可以运行 `NDIV-ModSync.exe` 导出同步包后自行上传。玩家在 `ModSync\Data\sources.txt` 中按每行 `房主地址=HTTPS直链` 设置固定来源。使用带校验值且支持 HTTP 分段请求的链接。游戏内会先获取清单，确认变更后再下载完整同步包。

热加载的联机 MOD 在退房回到离线菜单后恢复。尚未入房时可用 **WING SYNC → Reset session** 撤销预同步。自动重启应用的配置会保留到**完全退出游戏**。期间请勿手动改动启动 MOD 列表。建议退出前切回本地已有的机甲。Wing Sync 只还原 MOD 文件和加载顺序，存档和配装中的引用仍可能保留。

设置、分享权限、下载缓存和恢复记录都保存在 `ModSync\Data`，请勿对外分享。重启切换可能临时调整游戏的 `mods` 目录和 `settings.cfg` 中的 MOD 列表，正常退出后会还原。异常中断时，请先关闭游戏，在 `NDIV-ModSync.exe` 中点击 **Restore setup**，恢复成功后再卸载。安装或临时启动出现错误时查看 `ModSync\last-error.txt`。同步问题可用 **WING SYNC → 复制诊断日志**，或打开 `ModSync\Data\diagnostics.log`、`diagnostics.previous.log`。每份最大 128 KiB，记录 UTC 时间、版本、匿名会话 ID、传输/校验及重启/还原结果，不记录房间密码、网络地址或本机路径，分享前请自行检查。

本地隔离副本已验证 0.7.12-alpha（e88dd6f+）：真实本机传输进度与断流处理、601 个文件热加载与还原、永久保留 ZIP、原生资源需要重启的流程。未验证双机实战或作者原版的全部配套扩展。


### 永久保留同步下载的 MOD

离线主菜单点击 **WING SYNC → 保留下载**。在游戏内勾选已缓存的版本，选择保存目标，核对缺少的依赖后确认。保存前会重新校验每个 ZIP，内容一致的不重复写入，冲突不会覆盖，不自动启用或改变加载顺序。

- **Install to NDIV（安装到 NDIV）**：复核后明确点击“安装并退出 NDIV”。本地辅助程序收到授权后通知游戏正常退出，确认游戏已关闭且无待还原会话后才保存 ZIP。下次启动显示操作结果；请在 MODS 菜单手动启用。
- **Add to Manager store**：选 [NDIV Mod Manager](https://github.com/Moistbobo/ndiv-mod-manager) 设置里的 **Mods folder**（通常是管理器 EXE 旁的 `store`，不是游戏的 `mods`）。刷新管理器，由它管理启停和卸载。避免同时装到两个地方，管理器不会覆盖游戏中不归它管理的文件。
- **Export ZIPs**：不知道管理器路径时可导出到单独文件夹，然后把 ZIP 拖进管理器导入。

兼容指遵循社区管理器 v0.5.0 的标准 ZIP 和仓库结构，不代表它的所有功能已在游戏 0.7.12 实测。需要额外脚本或 `override.cfg` 的 MOD 仍需手动安装，Wing Sync 不会自动复制或执行那些脚本。每个 ZIP 都在完整写好后才发布；若保存窗口被强制终止，请核对实际保存的文件清单。

### 换房安全恢复

从 A 房切换到 B 房前，会恢复同步前热加载顺序。若上一房使用了重启同步，请确认 **恢复并重启**；游戏退出并恢复原文件，再返回干净菜单。重新选择 B 房并确认其 MOD（不会自动加入新房）。异常遗留事务请退出游戏，在 NDIV-ModSync.exe 中使用 Restore setup 并手动重启。同 ID 不同版本的永久 ZIP 仅在确认的临时事务中备份替换，原文件和加载顺序会恢复；缺失仅本地 MOD 会阻止确认。[所有场景与冲突处理说明（中文）](docs/lobby-switch.zh-CN.md)。


### 0.7.13 兼容验证

在独立 Windows 游戏与存档目录验证了 0.7.13-alpha（980d9d9+）：95 项 helper 回归、15 项切房事务、45 项原生菜单、41 项快捷键、15 项原生热加载切房、11 项三次真实启动和重启还原全部通过。回退后测试存档配置和原始合成 MOD 文件逐字节一致。旧 0.7.12 精确 manifest 和房主清单会被拒绝。未测试双机联网实战或第三方扩展代码。详见 [0.7.13 验证记录（英文）](docs/compat-0713.md)。
