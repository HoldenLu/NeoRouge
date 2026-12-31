# 进度 · 2027-01-01

M0 至 M1.2 已通过审查。M1.3 已实现单房生态与身体系统。工程入口与完整运行命令见 [README](../README.md)。本地 main 跟踪 [HoldenLu/NeoRouge](https://github.com/HoldenLu/NeoRouge) 的 origin/main。

M0 已在真实窗口确认 1024×768 为 1 倍、1280×720 和 1440×900 为 2 倍。M1.1 已验证甲虫与洞蛾按相同标签完成热量链。系统默认 dotnet 无 SDK，在项目根目录先运行 `. ./tools/Env.ps1`。

## M1.3 验证

- 核心测试 Debug 和 Release 各通过 75/75。完整解决方案构建 0 警告、0 错误。Godot 无头和桌面快捷方式均已验证房间初始化。真实窗口核对过提交标记与加载的核心模块 ID。隔离目录模拟项目文件缺失，构建失败后没有启动旧游戏。
- [洞穴测试](../tests/Neo.Core.Tests/RoomTests.cs) 用种子 42。吸取水沟热量 → 进入冰路 → 抵达出口 → 离开。另一路从钻机吸热 → 向控制器放热 → 剥离 → 绕路经出口离开。还验证了直接绕行、解冻回退、连锁异常时恢复捕食者位置、食物与排程。
- [捕食者](../tests/Neo.Core.Tests/PredatorTests.cs) 验证同距按 ID、抢食、饱足 50 tick、追猎与休息。[身体](../tests/Neo.Core.Tests/BodyTests.cs) 验证熟食、焦化、器官失活、先切取再移植及吸热代价。[控制器](../tests/Neo.Core.Tests/ControllerTests.cs) 验证取消攻击、20 tick 散热、旧计时器与永久解放。

## M1.2 验证

- `dotnet test tests/Neo.Core.Tests` 通过 44/44，含 M1.1 的 280 组热量组合。回归覆盖同刻排序、失效退牌、恢复期死亡、隐藏信息、洗牌复现、连锁边界和回滚。
- [时间与行动测试](../tests/Neo.Core.Tests/RunSimulationTests.cs) 使用种子 42。水沟吸热、向尸体放热、等待依次在 tick 10、20、30 完成，tick 40 恢复。使用 5 tick 牌时，预先排入的同刻攻击先完成。预览与直接执行对照，再连续换手十次比较牌序。
- [连锁测试](../tests/Neo.Core.Tests/ReactionTests.cs) 使用种子 97。先等待，再用牌转移触发循环。超限后回到 tick 10、2 AP，tick 14 的伤害仍待执行。已验证使用异常中的输入可重现热量轨迹。

## 下一步

按 [路线](ROADMAP.md) 进入 M1.4。当前客户端初始化洞穴后停在 tick 0，窗口内仍无交互画面。下一步接入灰盒、常驻操作、三种六张牌和拖动预览，比较各路线代价。尚未验证人类试玩、房间往返、存档与发行导出。
