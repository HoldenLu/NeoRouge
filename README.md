# Neo · 源生者（NeoRouge）

This is a building-up game.

Windows 像素风卡牌冒险攀登 Roguelite。主角从地心出发，用热量、身体重构与生态交互寻找保护地球的方法。M1.4 已可试玩单房洞穴灰盒。

## 试玩

双击桌面「Neo」。先点绕路、出口、离开，按空格执行，即可走完最短路线。按 F1 查看帮助。建议使用 1280×720 或更大窗口。

- 点实体查看状态，点地点排入移动。常驻操作在地图下方。右侧显示行动预览，最多排三步，退格撤回，右键取消选择。
- 热桥拖到钻机，再点控制器。急冷拖到水沟。诱饵拖到空石台。也可按 1–5 选牌后点目标。
- 过门即完成本房。结算后可重开，尚不保存进度。

## 本机运行

双击桌面「Neo」或在项目根目录运行 `./tools/Play.ps1`。每次打开都重新构建本地游戏源码、导入 Godot 资源，失败时停止并提示。窗口标题显示 Git 短提交号，src 有未提交改动时附加 `+local`。启动器不拉取远端、不切换分支。日志在 `.local/launch.log`、`.local/import.log`、`.local/Neo.log`，看到 `Cave ready` 表示房间已初始化。

在根目录新开 PowerShell，执行以下命令。首行仅影响当前会话，完成后关闭该终端即可。首次还原需访问 NuGet。

```powershell
. ./tools/Env.ps1
dotnet test tests/Neo.Core.Tests
dotnet build Neo.sln
& $godot --headless --path src/Neo.Game --import
& $godot --headless --path src/Neo.Game --quit-after 3
& $godot --path src/Neo.Game
```

调试构建可运行 `& $godot --path src/Neo.Game --resolution 1280x720 -- --check-cave`。窗口自动回放操作，成功时输出 `CAVE_CHECK_PASS`，截图保存在 `.local/cave-check/`。

看到 `Neo.Game ready | Neo.Core` 表示 C# 主场景已加载核心。打开编辑器用 `& $godot --editor --path src/Neo.Game`。单独测试只需 SDK。像素视口与窗口覆盖尺寸在 [project.godot](src/Neo.Game/project.godot) 的 display 节调整，暂用 640×360，窗口 1280×720，最近邻、等比整数缩放，余量留边。

## 在新机器恢复环境

本机已就绪。工具不进入 Git。使用 Windows x64 官方 ZIP，核对官方 SHA-512 后解压。

- [Microsoft .NET 10 SDK 10.0.405](https://dotnet.microsoft.com/download/dotnet/10.0) 解到 `.local/dotnet/`，其中应直接包含 dotnet.exe。global.json 允许同功能带稳定补丁。
- [Godot 4.7.2 stable .NET](https://godotengine.org/download/archive/4.7.2-stable/) 解到 `.local/godot/`，保留 Godot_v4.7.2-stable_mono_win64 子目录。在可执行文件旁创建空文件 `_sc_` 隔离编辑器数据。

## 导航

[协作规范](AGENTS.md) · [设计](docs/GAME_DESIGN.md) · [架构](docs/ARCHITECTURE.md) · [路线](docs/ROADMAP.md) · [进度](docs/PROGRESS.md) · [决策](docs/DECISIONS.md)

桌面版按 F2 打开[第一人称构图样机](docs/FIRST_PERSON.md)，悬停看开局示例，按住 Alt 显示热区，Esc 返回原局。
