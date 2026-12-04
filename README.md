# Screen Studio

Windows 原生双屏工作台：为 **JONSBO TX-360A 水冷屏 + DS916 侧屏**播放图片、GIF、视频和实时监控，并让机箱灯光跟随屏幕主题。

使用 C# / WinForms 编写，不需要 WSL、Python 或启动 JONSBO-AIO 主程序。水冷屏仍依赖已安装的原厂 SDK 和驱动，项目不包含这些专有文件。

## 效果展示

![六套双屏主题预览](docs/images/theme-collection.png)

上图为主题渲染预览，读数为展示数据；运行中的 App 使用实时监控数据。方屏画布为 480 × 480，横向侧屏为 1920 × 462。

包含 **赤焰机甲、极光轨道、琥珀终端、纸白仪表、暮色山峦、明日香 · 贰号机**六套主题，并保留四种经典配色。添加个人壁纸后可叠加时钟与监控，不添加素材则显示主题仪表盘。

## 功能

- 双屏独立播放列表：PNG、JPG/JPEG、BMP、GIF、MP4、MKV、MOV、WebM 等。
- 图片适配、裁切、拉伸、安装旋转、软件亮度、随机播放和定时切换。
- 时钟、日期、自定义文字、CPU / RAM 占用、网络流量、NVIDIA GPU 占用及温度。
- 实时预览、拖入素材、系统托盘、配置导入导出。
- App、窗口和托盘使用同一套双屏图标。
- “实时监控”显示上下行速率、CPU/GPU、内存、系统盘余量和开机时长。可按网卡筛选，并在任一屏幕启用“网速与 Codex 状态条”。
- “调试模式”开启后显示“调试记录”，查看设备、传输和灯光诊断。关闭后清空本次记录。
- 主板灯光：预设/自选颜色、0–100% 亮度、关灯、跟随任一屏幕主题配色。
- 可选择登录 Windows 后自启动、最小化到托盘，以及恢复双屏和灯光。

## 已验证硬件

| 部件 | 型号 / 接口 | 本机验证情况 |
| --- | --- | --- |
| 水冷屏 | [JONSBO TX-360A](https://www.jonsbo.com/products/TX-360A--.html)，480 × 480，USB `345F:9132` | 原厂 SDK 传输；已修正时序与画面错位，用户确认显示正常 |
| 侧屏 | [JONSBO DS916](https://www.jonsbo.com/products/DS916.html)，原生 462 × 1920，USB `33C3:F101` | 串口发送图像，横向画布 1920 × 462，自动查找串口 |
| 主板 | GIGABYTE B850M AORUS PRO WIFI7 | 已验证主板连接的机箱风扇灯响应 |
| 灯光控制器 | ITE IT5711，`048D:5711`，HID usage `FF89:CC`，固件 `1.0.29.6` | 青色常亮经用户目视确认；调色、关灯、主题联动 USB 写入及 UI 已验证 |
| 显卡监控 | NVIDIA GeForce RTX 4070 | 通过 `nvidia-smi` 读取占用率和温度；未接入显卡 RGB |

这是针对上述实机开发的项目，不是所有 JONSBO 屏幕或技嘉主板的通用驱动。默认安装旋转为水冷屏 90°、侧屏 270°，其他安装方向可在界面调整。

## 编译与使用

1. 在 Windows x64 上下载或克隆本仓库。需要 .NET Framework 4.5 或更新的兼容版本及系统 C# 编译器；建议 Windows 10/11、.NET Framework 4.8。
2. 安装适配硬件的 JONSBO-AIO，使原厂水冷 SDK 与 USB 驱动可用，然后从托盘完全退出其主程序。
3. 双击 `Build.cmd`，生成 `ScreenStudio.exe` 和 `engine/ScreenBridge.exe`。编译不需要 NuGet。
4. 如需视频/GIF，从 [FFmpeg 官方下载入口](https://ffmpeg.org/download.html)获取 Windows 版本，将 `ffmpeg.exe` 放入 `tools/`。静态图片不需要 FFmpeg。本仓库不分发 FFmpeg 二进制。
5. 双击 `Start.cmd` 或 `ScreenStudio.exe`，选择主题或添加素材，点击“开始显示”。请保留整个目录结构。

默认 SDK 路径：

```text
C:\Program Files (x86)\JONSBO-AIO\dll\x64\MSDISPLAYSDKWRRAPER.dll
```

如果安装路径不同，修改 `ScreenStudio.cs` 中 `WriteBridgeConfig()` 的 `sdk` 路径后重新编译。`engine/config.json` 由 App 自动生成，直接编辑会被覆盖。

## 模块化双屏场景

打开“场景编辑器”，载入“明日香双屏”“琥珀游戏监控”，或从当前双屏复制一份场景。用左上角下拉框选择水冷屏或侧屏，再选择背景主题。

- 每块屏独立摆放时钟、日期、CPU、GPU、GPU 温度、内存、网络、Codex 用量和文字。拖动组件调整位置，拖右下角修改大小，使用“前移 / 后移”调整层级。
- 保存场景后可通过托盘菜单“切换双屏场景”直接切换。点击“应用到双屏”会同时更新两张画面，也可以勾选应用时设置机箱灯光。
- 场景可以保存两块屏的主题、素材列表、组件布局和亮度。已有视频和 GIF 在实际输出时正常播放，编辑画布预览主题或首张静态图。
- 旧配置默认使用原来的主题布局。场景库随 App 配置一起导出，素材仍使用原文件路径。

多屏场景和模块化编辑参考了 [Libre Panel](https://github.com/syntensa/libre-panel) 的公开功能设计。

## 开机自启动

点击顶部“开机启动”，勾选“登录 Windows 后自动启动 Screen Studio”，按需启用自动显示和最小化到托盘，再保存。取消勾选并保存即可移除启动项。仅当前 Windows 用户生效，通常无需管理员权限。

`Startup.cs` 使用 HKCU Run 启动项、带引号的绝对程序路径及 `--autostart` 参数；登录后等待 10 秒再连接设备。灯光沿用灯光页的启动恢复设置。导入配置不会注册启动项，移动目录后需重新保存启动设置。已有实例运行时，自启动实例静默退出。

参考：[Microsoft Run / RunOnce 文档](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys)。任务管理器中手动禁用启动项或组织策略可能阻止启动；保存成功表示启动项已写入，不代表已经过重启验证。

## 机箱灯光联动

进入“机箱灯光”页，选择颜色与亮度，再点击“应用灯光”。勾选“跟随屏幕主题配色”，可选择跟随水冷屏或侧屏；明日香主题对应红色 `#FF301C`。

“关灯”后切换屏幕主题不会重新亮灯，点击“应用灯光”恢复。启动恢复默认关闭；退出 App 不主动更改灯光。GCC / RGB Fusion 如果同时写入，可能覆盖本项目的配色，此时退出其灯光控制再试。

灯光模块只发送身份查询和临时常亮/提交命令，不写固件、Flash、灯珠数量或校准数据。没有水泵或风扇转速控制。

## Codex 用量

在“实时监控”中勾选“启用 Codex 用量监控”。程序使用已登录的 Codex CLI，每两分钟通过官方 App Server 查询账号额度。界面显示服务返回的额度窗口、已用百分比和重置时间。查询失败时会尝试近期本机快照或最近一次会话的累计 tokens。额度窗口过期后显示待更新。此功能默认关闭。接口说明见 [Codex App Server](https://learn.chatgpt.com/docs/app-server#6-rate-limits-chatgpt)。

## 限制与排错

- 没有 CPU 温度驱动、逐灯珠动画、音乐律动、显卡/内存 RGB、自由拖拽仪表盘编辑器。
- 不修改两块屏幕通电时的开机动画；静态末帧可能在停止发送后保留。
- 原厂 SDK/驱动需要保留，但 JONSBO-AIO 主程序需退出，避免占用。
- 无 GPU 数据显示 `—`；虚拟网络接口可能造成网络流量重复计数。
- 设备拔插或连接失败时，停止显示后重试。
- 如果需要设备与传输详情，先开启“调试模式”，再重现问题并查看“调试记录”。
- 图片/视频路径保存在本地配置，导出配置不打包素材。请勿直接公开个人配置或诊断日志。

## 源码结构

```text
ScreenStudio.cs          WinForms 界面、媒体播放、监控与配置
Themes.cs                六套主题渲染
Lighting.cs              限定型号的 Windows HID 灯光接口
Monitor.cs               网卡速率、Codex 额度快照和监控页
ScreenStudio.ico         双屏应用图标
engine/ScreenBridge.cs   水冷 SDK / 侧屏串口通信
engine/aio-timing.json   本机验证的水冷屏时序配置
themes/assets/          明日香主题插画与生成提示词
docs/images/            README 效果预览
Build.cmd               Windows x64 编译脚本
```

## 开源与致谢

项目原创代码采用 [MIT License](LICENSE)。专有厂商 SDK/驱动不包含在仓库中，其许可由厂商规定。FFmpeg 需独立获取并遵守对应发行版本许可。

明日香 / EVA 插画是为个人主题生成的同人图，非官方素材；角色及作品相关权利归原权利人，MIT 代码许可不授予这些第三方角色权利。没有使用此主题时，其他五套主题不依赖这些插画。

参考项目：[OpenRGB](https://github.com/CalcProgrammer1/OpenRGB) 的 IT5711 协议、[sensor-panel](https://github.com/mike-novotny/sensor-panel) 的侧屏通信、[InfoPanel](https://github.com/habibrehmansg/infopanel) 与 [Turing Smart Screen](https://github.com/mathoudebine/turing-smart-screen-python) 的仪表盘设计思路。具体说明见 [THIRD-PARTY.txt](THIRD-PARTY.txt)。
