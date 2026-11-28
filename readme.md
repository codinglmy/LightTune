# LightTune 轻听

一款运行在 Windows 上的本地音乐播放器，采用 .NET Framework 4.8 + WPF 实现。界面支持横屏 / 竖屏两种形态、明暗双主题与中英文切换，音乐完全来自本地文件，不依赖在线服务。

## 功能特性

- **本地曲库**：扫描应用目录下 `music/`，也支持把文件或目录直接拖入；按歌单分类管理。
- **歌单管理**：新建 / 清空 / 删除歌单，曲目可添加或移动至其他歌单，支持右键菜单操作。
- **播放体验**：播放 / 暂停、上一曲 / 下一曲、列表 / 单曲 / 随机三种循环模式、进度跳转与音量调节。
- **断点续播**：启动时自动播放上次曲目，并从上次中断的进度继续。
- **详情页**：黑胶旋转与频谱跳动两种动画效果，长歌名自动滚动显示。
- **双主题双语**：明暗主题带平滑过渡，界面语言可在中文 / English 间切换。
- **托盘常驻**：启动后托盘始终有图标；开启"关闭应用后继续播放"后，关闭窗口会最小化到托盘并保持播放。

更完整的设计与交互说明见 [`docs/LightTune-设计与功能说明.md`](docs/LightTune-设计与功能说明.md)。

## 环境与构建

- **操作系统**：Windows 7 SP1 / Windows 10 / Windows 11（Win7 需预装 .NET Framework 4.8 运行时）。
- **开发工具**：Visual Studio 2022 Community，安装时勾选 ".NET Framework 4.8 目标包"。
- **依赖**：`System.Data.SQLite.Core 1.0.118`，由 NuGet 通过 PackageReference 自动还原，无需手动安装。

用 VS2022 打开项目根目录的 `LightTune.sln`，选择 Debug 或 Release，直接生成即可。首次生成会自动从 NuGet 还原依赖。

## 运行与发布

生成后的程序目录需包含：

- `LightTune.exe`
- `System.Data.SQLite.dll`
- `x64\SQLite.Interop.dll`
- `x86\SQLite.Interop.dll`

说明：

- 数据库 `LightTune.db` 由程序**首次启动时在 exe 同目录自动创建**，因此发布目录必须是可写目录（不要放到 `Program Files` 等受保护位置，也不要把带个人数据的 db 一起发布）。
- 程序会自动创建空的 `music/` 目录，把歌曲放进去即可；也可在运行中直接拖入文件 / 目录。发布包默认不含任何音乐文件。
- SQLite 的 x64 / x86 互操作 DLL 由 NuGet 自动生成，发布时不要删除。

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
