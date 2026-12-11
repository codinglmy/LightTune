# LightTune 轻听

一款运行在 Windows 上的本地音乐播放器，采用 .NET Framework 4.8 + WPF 实现。界面支持横屏 / 竖屏两种形态、明暗双主题与中英文切换，音乐完全来自本地文件，不依赖在线服务。

## 功能特性

- **本地曲库**：扫描应用目录下 `music/`，也支持把文件或目录直接拖入；拖入目录中已入库的曲目仍会加入当前歌单；按歌单分类管理。
- **歌单管理**：新建 / 清空 / 删除歌单，曲目可添加或移动至其他歌单，支持右键菜单操作；新建歌单输入框自动聚焦、回车即创建；单击歌单切换，双击歌单切换并立即播放。
- **曲目列表**：序号按当前歌单从 1 开始，与曲目在全局曲库中的序号无关；切歌到屏幕外曲目时自动滚动到该曲目。
- **播放体验**：播放 / 暂停、上一曲 / 下一曲、列表 / 单曲 / 随机三种循环模式、进度跳转与音量调节。
- **断点续播**：启动时自动播放上次曲目，并从上次中断的进度继续。
- **详情页**：黑胶旋转与频谱跳动两种动画效果，长歌名自动滚动显示。
- **双主题双语**：明暗主题带平滑过渡，界面语言可在中文 / English 间切换。
- **托盘常驻**：启动后托盘始终有图标；开启"关闭应用后继续播放"后，关闭窗口会最小化到托盘并保持播放。
- **窗口位置记忆**：退出时记住窗口位置，下次启动按上次位置显示；位置已不在当前屏幕范围内时自动居中。

更完整的设计与交互说明见 [`docs/LightTune-设计与功能说明.md`](docs/LightTune-设计与功能说明.md)。

## 环境与构建

- **操作系统**：Windows 7 SP1 / Windows 10 / Windows 11（Win7 需预装 .NET Framework 4.8 运行时）。
- **开发工具**：Visual Studio 2022 Community，安装时勾选 ".NET Framework 4.8 目标包"。
- **依赖**：`System.Data.SQLite.Core 1.0.118`、`LibVLCSharp 3.10.2`、`VideoLAN.LibVLC.Windows 3.0.24`，由 NuGet 通过 PackageReference 自动还原。
- **播放内核**：内置 libVLC 解码器，**不依赖 Windows Media Player / 媒体功能包**；对方解压后即可播放。

用 VS2022 打开项目根目录的 `LightTune.sln`，选择 Debug 或 Release，直接生成即可。首次生成会自动从 NuGet 还原依赖。

## 播放内核说明（libVLC）

LightTune 已由 WPF `MediaElement` 切换为 libVLC 播放内核。原生库随程序分发，不需要对方安装 Windows Media Player、Media Feature Pack 或第三方解码包。

- `LibVLCSharp` 是 .NET 绑定层，`VideoLAN.LibVLC.Windows` 提供 `libvlc.dll`、`libvlccore.dll` 与 `plugins\` 等原生文件。
- 构建后原生库位于输出目录的 `libvlc\win-x86\`（x86 版）或 `libvlc\win-x64\`（Any CPU 在 64 位系统运行时）。
- 发布时必须把整个 `libvlc\` 目录带走，不能只复制 `libvlc.dll`；插件、HRTF、LUA 数据都在该目录内。
- libVLC 使用 LGPL 许可。分发时请保留本节说明，并按 LGPL 要求提供 libVLC 源码获取地址：`https://code.videolan.org/videolan/vlc/`。

## 编译并发布给他人

### 1. 生成 Release 版本

1. 用 VS2022 打开项目根目录的 `LightTune.sln`。
2. 工具栏把配置切到 **`Release`**。
3. 平台二选一：
   - **`Any CPU`**（默认）：输出在 `src\LightTune\bin\Release\`，程序随系统位数运行（32 位系统跑 32 位、64 位系统跑 64 位）。
   - **`x86`**（只发 32 位版）：输出在 `src\LightTune\bin\x86\Release\`，程序始终是 32 位，兼容所有环境。
4. 菜单「生成 → 重新生成解决方案」（Ctrl+Shift+B）。首次生成会自动从 NuGet 还原 `System.Data.SQLite.Core`、`LibVLCSharp` 与 `VideoLAN.LibVLC.Windows`。

### 2. 整理发布目录

按你选的平台打开对应输出目录（`bin\Release\` 或 `bin\x86\Release\`），把下面这些文件 / 目录复制到一个新建的空文件夹（例如 `LightTune-1.0\`）：

- `LightTune.exe`（主程序，已内置应用图标）
- `App.ico`（托盘图标，**必须一起带**）
- `LibVLCSharp.dll`，以及输出目录中其他由 NuGet 生成的依赖 DLL（若有 `System.Memory.dll` 等，一并带上）
- `System.Data.SQLite.dll`
- `x86\SQLite.Interop.dll`（**任何情况都要带**）
- `x64\SQLite.Interop.dll`（**仅 Any CPU 版需要**；如果只发 x86 32 位版，可以不带）
- `libvlc\` 整个目录（**libVLC 播放内核，必须一起带**；x86 版只需 `libvlc\win-x86\`，Any CPU 版建议 `libvlc\win-x86\` 与 `libvlc\win-x64\` 都带）

如果目录里还有 `LightTune.exe.config`（程序集绑定重定向），也一起带上。`LightTune.pdb` 只是调试符号，可以不带。**不要**把自己机器上的 `LightTune.db` 和 `music\` 里的歌曲复制进去（隐私 + 体积）。最后把整个文件夹压成 ZIP 发送。

### 3. 对方如何使用

- 解压到**可写目录**，例如 `D:\LightTune` 或 `%LOCALAPPDATA%\LightTune`。**不要放进 `Program Files`**——程序要在 exe 同目录创建数据库，受保护目录会写入失败。
- 双击 `LightTune.exe` 运行；首次启动会自动创建 `LightTune.db` 和空的 `music\`。
- 把歌曲放进 `music\`，或在应用内直接拖入文件 / 目录。
- 系统要求：Windows 10 1903+ / Windows 11 已内置 .NET Framework 4.8；Windows 7 SP1 需先安装 [.NET Framework 4.8 运行时](https://dotnet.microsoft.com/download/dotnet-framework/net48)。播放不依赖系统媒体组件，N / KN、Server Core、精简版系统也能用。

### 4. 发布前自检

把整理好的文件夹复制到另一个全新路径（并删掉其中的 `LightTune.db`）再运行一次，确认：能正常启动、能扫描到 `music\` 里的歌、数据库自动重建、托盘图标出现、能实际播放一首歌且进度/音量/暂停正常。

> 不建议用 VS 的「发布 → ClickOnce」：它默认安装到受保护 / 隔离目录，而本程序要求 exe 同目录可写，容易出现数据库无法保存的问题。直接分发 `bin\Release` 整理后的文件夹最稳妥。

## 目录结构

```
LightTune/
├─ LightTune.sln                  # 解决方案
├─ docs/                          # 设计与功能说明
├─ preview/index.html             # 视觉基线预览
├─ music/                         # 本地音乐目录（用户自行放入歌曲）
└─ src/LightTune/                 # 主工程源码
   ├─ App.xaml(.cs)               # 应用启动、主题、退出
   ├─ MainWindow.xaml(.cs)        # 窗口、托盘、窗口消息、横竖屏
   ├─ Resources/                  # 图标几何与全局样式
   ├─ Localization/Strings.cs     # 中英文词条
   ├─ Models/                     # 数据模型
   ├─ Services/                   # 播放、数据库、主题、托盘、扫描等
   ├─ ViewModels/                 # 状态与命令
   ├─ Views/                      # 各个界面视图
   └─ app.manifest                # DPI 与系统兼容性声明
```

## 许可与说明

本项目为本地个人音乐播放器，音乐文件由用户自行提供，项目不包含任何音频内容。
