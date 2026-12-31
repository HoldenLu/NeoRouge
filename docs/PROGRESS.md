# 进度 · 2026-12-31

M0 已验证，等待开发者审查。两份原稿 SHA-256 前后一致。本地 main 跟踪 GitHub 的 origin/main，仓库为 [HoldenLu/NeoRouge](https://github.com/HoldenLu/NeoRouge)。项目内工具链及复现命令见 [README](../README.md)。

- Windows 11 x64，SDK 10.0.405，运行时 10.0.16，Godot 4.7.2 mono。dotnet build Neo.sln 成功，0 警告、0 错误。独立 dotnet test tests/Neo.Core.Tests 通过 1/1，覆盖程序集依赖边界。
- Godot 无头导入、编辑器构建和无头启动成功。真实窗口执行 README 启动命令并追加 --resolution 和 --quit-after 8 或 5，1024x768 为 1 倍，1280x720 和 1440x900 为 2 倍。均加载 Neo.Core。
- 暂无 M0 阻塞。空场景无法验证实际贴图边缘、中文 UI 或拖动坐标。未测 Windows 导出。系统默认 dotnet 无 SDK，需先加载项目环境。
- 未实现玩法。下一步经审查后按 [路线](ROADMAP.md) 做 M1.1，以同标签不同实例复用热量规则为首个验收点。
