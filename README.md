# Neo · 源生者（NeoRouge）

Windows 像素风回合制卡牌 Roguelite。M1.5B 默认进入第一人称三圣器试炼。选择圣器后连续打四场，生命跨场保留。前三场可三选一或跳过。退出不保存。

## 试玩

双击桌面「Neo」。点牌再点敌人，或直接拖牌。防御和装填点一下即用，右键取消。战斗没有玩家速度条，思考不走时。悬停预览默认选择第一个存活目标，指向其他敌人可改目标。

- Q 切换连出，点队列项删除，退格撤回最后一张。空格执行已有队列，空队列时结束回合并推进 2 时间。滚轮查看长预测。
- F1 查看战斗手册。默认种子 42，选择界面可更换。建议使用 1280×720 或更大窗口。
- 选择界面 F3 进入旧洞穴，F2 查看旧构图，Esc 关闭构图，F3 返回圣器选择。

## 本机运行

双击桌面「Neo」或在项目根目录运行 `./tools/Play.ps1`。每次打开都重新构建本地游戏源码、导入 Godot 资源，失败时停止并提示。窗口标题显示 Git 短提交号，src 有未提交改动时附加 `+local`。启动器不拉取远端、不切换分支。日志在 `.local/launch.log`、`.local/import.log`、`.local/Neo.log`，看到 `Trial ready` 表示试炼入口已初始化。

在根目录新开 PowerShell，执行以下命令。首行仅影响当前会话，完成后关闭该终端即可。首次还原需访问 NuGet。

```powershell
. ./tools/Env.ps1
dotnet test tests/Neo.Core.Tests
dotnet build Neo.sln
& $godot --headless --path src/Neo.Game --import
& $godot --headless --path src/Neo.Game --quit-after 3
& $godot --path src/Neo.Game
```

三圣器窗口回放使用 `& $godot --path src/Neo.Game --resolution 1280x720 -- --check-trial`，核对 `TRIAL_CHECK_PASS` 和 `.local/trial-check/`。旧洞穴调试构建可运行 `& $godot --path src/Neo.Game --resolution 1280x720 -- --check-cave`。窗口自动回放操作，成功时输出 `CAVE_CHECK_PASS`，截图保存在 `.local/cave-check/`。

看到 `Trial ready` 表示 C# 主场景已加载核心。打开编辑器用 `& $godot --editor --path src/Neo.Game`。单独测试只需 SDK。像素视口与窗口覆盖尺寸在 [project.godot](src/Neo.Game/project.godot) 的 display 节调整，暂用 640×360，窗口 1280×720，最近邻、等比整数缩放，余量留边。

## 在新机器恢复环境

本机已就绪。工具不进入 Git。使用 Windows x64 官方 ZIP，核对官方 SHA-512 后解压。

- [Microsoft .NET 10 SDK 10.0.405](https://dotnet.microsoft.com/download/dotnet/10.0) 解到 `.local/dotnet/`，其中应直接包含 dotnet.exe。global.json 允许同功能带稳定补丁。
- [Godot 4.7.2 stable .NET](https://godotengine.org/download/archive/4.7.2-stable/) 解到 `.local/godot/`，保留 Godot_v4.7.2-stable_mono_win64 子目录。在可执行文件旁创建空文件 `_sc_` 隔离编辑器数据。

## 导航

[协作规范](AGENTS.md) · [设计](docs/GAME_DESIGN.md) · [架构](docs/ARCHITECTURE.md) · [路线](docs/ROADMAP.md) · [进度](docs/PROGRESS.md) · [决策](docs/DECISIONS.md)

旧洞穴按 F2 打开[第一人称构图样机](docs/FIRST_PERSON.md)，悬停看开局示例，按住 Alt 显示热区，Esc 返回原局。
