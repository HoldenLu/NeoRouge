# 进度 · 2027-01-01

M0 已通过审查，M1.1 核心热量链已完成。两份原稿 SHA-256 前后一致。本地 main 跟踪 GitHub 的 origin/main，仓库为 [HoldenLu/NeoRouge](https://github.com/HoldenLu/NeoRouge)。项目内工具链及复现命令见 [README](../README.md)。

- Windows 11 x64，SDK 10.0.405，运行时 10.0.16，Godot 4.7.2 mono。dotnet build Neo.sln 成功，0 警告、0 错误。独立 dotnet test tests/Neo.Core.Tests 通过 21/21，含程序集依赖检查和 280 组小范围转移与事件复现检查。
- M1.1 复测 Godot 无头启动成功。M0 已验证无头导入和编辑器构建。真实窗口执行 README 启动命令并追加 --resolution 和 --quit-after 8 或 5，1024x768 为 1 倍，1280x720 和 1440x900 为 2 倍。均加载 Neo.Core。
- 当前无阻塞。空场景无法验证实际贴图边缘、中文 UI 或拖动坐标。未测 Windows 导出。系统默认 dotnet 无 SDK，需先加载项目环境。
- M1.1 复现入口为 [HeatSimulationTests](../tests/Neo.Core.Tests/HeatSimulationTests.cs) 的 DitchToHeartToCorpseConservesHeatAndRecordsReactions。无需随机种子。水沟、心脏、尸体的热量从 (2,0,0) 经吸热变为 (0,2,0)，形成冰路。放热后为 (0,0,2)，尸体熟化，器官失活。甲虫与洞蛾使用同组标签，结果一致。
- 下一步按 [路线](ROADMAP.md) 进入 M1.2。时间、行动合法性、预览及连锁超限回滚尚未实现。冰路目前只表示可跨越状态，安全岸、进食与移植留在 M1.3。
