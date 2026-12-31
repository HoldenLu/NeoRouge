# 进度 · 2027-01-01

M0、M1.1 已通过审查。M1.2 已实现纯核心时间、行动队列、热量连锁及预览。工程入口与完整运行命令见 [README](../README.md)。本地 main 跟踪 [HoldenLu/NeoRouge](https://github.com/HoldenLu/NeoRouge) 的 origin/main。

M0 已在真实窗口确认 1024×768 为 1 倍、1280×720 和 1440×900 为 2 倍。M1.1 已验证甲虫与洞蛾按相同标签完成热量链。系统默认 dotnet 无 SDK，在项目根目录先运行 `. ./tools/Env.ps1`。

## M1.2 验证

- `dotnet test tests/Neo.Core.Tests` 通过 44/44，含 M1.1 的 280 组热量组合。回归覆盖同刻排序、失效退牌、恢复期死亡、隐藏信息、洗牌复现、连锁边界和回滚。
- [时间与行动测试](../tests/Neo.Core.Tests/RunSimulationTests.cs) 使用种子 42。水沟吸热、向尸体放热、等待依次在 tick 10、20、30 完成，tick 40 恢复。使用 5 tick 牌时，预先排入的同刻攻击先完成。预览与直接执行对照，再连续换手十次比较牌序。
- [连锁测试](../tests/Neo.Core.Tests/ReactionTests.cs) 使用种子 97。先等待，再用牌转移触发循环。超限后回到 tick 10、2 AP，tick 14 的伤害仍待执行。已验证使用异常中的输入可重现热量轨迹。
- dotnet build Neo.sln 为 0 警告、0 错误，Godot 4.7.2 .NET 无头启动成功。Release 配置的核心测试也通过 44/44。桌面仍运行空白场景，尚无行动 UI。未测发行导出。

## 下一步

按 [路线](ROADMAP.md) 进入 M1.3。现阶段由测试预排世界行动，尚无自主 AI、邻接移动、安全岸、进食、移植或控制器。牌实例只验证耗时和牌区流转，三种正式卡牌与灰盒留到 M1.4。
