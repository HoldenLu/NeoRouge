using Godot;
using Neo.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using static Neo.Core.PlayerAction;

namespace Neo.Game;

public partial class Main
{
    private string Hint()
    {
        if (notice != "")
            return notice;
        if (hover.StartsWith("c/") && !dragging && int.TryParse(hover[2..], out int n) && n < state.Hand.Count)
            return state.Hand[n].Effect switch
            {
                CardEffect.Transfer => "热桥   拖到热源，再点击接收者。转移最多 2 点热，无需经心脏。",
                CardEffect.Absorb => "急冷   拖到热源，5 t 内吸热。试试水沟，热量归零可以结冰。",
                _ => "诱饵   把牌拖到空石台，将同格尸体抛向空地，引开捕食者。"
            };
        if (suggestion != null && !Valid(suggestion) && Candidate(hover) is { } invalid)
            return Problem(invalid, suggestion);
        if (mode != "")
            return mode switch
            {
                "bridge" => source == "" ? "热桥  1 / 2     先选热源，例如钻机，再选接收者。" :
                    $"热桥  2 / 2     从{NameOf(source)}送热，点击接收者。控制器过热会停机。",
                "lure" => "诱饵   拖到空地或点击石台。只能投掷同格的甲虫尸体。",
                "absorb" or "chill" => "选择要吸热的物体。水沟降到 0 即可结冰。",
                "release" => "选择接收热量的物体。烤熟甲虫前可先切取器官。",
                "move" => "点击相邻地点的名称。水沟需要先结冰。",
                "harvest" => "点击甲虫，趁器官尚有活性切取。",
                "eat" => "点击甲虫。生食恢复 1，熟食恢复 3，焦化后不可食用。",
                _ => "点击已停机的控制器，在重启前完成剥离。"
            };
        if (hover.StartsWith("e/"))
            return Description(hover[2..]);
        if (hover.StartsWith("p/"))
            return "点击地点名将移动加入队列。抵达出口后，选择「离开」并执行。";
        return hover switch
        {
            "a/move" => "移动  ·  1 AP / 10 t     沿虚线走一条边，也可直接点击地点名。",
            "a/absorb" => "吸热  ·  1 AP / 10 t     先选吸热，再点钻机、水沟或其他热源。",
            "a/release" => "放热  ·  1 AP / 10 t     将心脏储热送给近处的目标。",
            "a/harvest" => "切取  ·  1 AP / 10 t     加热前切取甲虫的隔热组织。",
            "a/eat" => "进食  ·  1 AP / 10 t     生食恢复 1，熟食恢复 3。",
            "a/detach" => "剥离  ·  1 AP / 10 t     在控制器停机期间永久解放士兵。",
            "end" => "结束回合   弃掉剩余手牌，经过 10 t 恢复行动点并重新抽牌。",
            "implant" => "移植  ·  1 AP / 10 t     隔热组织让热伤减 1，同时吸热上限降到 1。",
            "wait" => "等待  ·  1 AP / 10 t     让其他生物与环境继续行动。",
            "leave" => "离开  ·  1 AP / 10 t     在出口结束本房间，无需消灭敌人。",
            _ when plan.Count != 0 => "查看右侧预览。可继续排队，按空格执行，右键撤回。",
            _ => "点地点名移动，点物体观察。拖动手牌或选择下方行动，按空格执行。"
        };
    }

    private string Description(string id) => id switch
    {
        "player" => "源生者   熵流之心可储存 4 点热量。吸热和放热始终可用。",
        "drill" => "发热钻机   每 10 t 产生 1 点热量。可以向控制器或甲虫转移。",
        "ditch" => "水沟   热量降到 0 形成冰路。解冻时，冰上的生物退回各自上一处安全岸。",
        "controller" => "脊柱控制器   达到 2 热量后停机 20 t。趁机剥离可以永久解放士兵。",
        "soldier" => Room.Soldier!.Released ? "士兵已重获自由，控制器不会再次接管。" :
            "傀儡士兵   受控制器操纵，开火时威胁同格和邻格。可单独选中控制器。",
        "body" => Entity("body")?.Cooking switch
        {
            CookingStage.Cooked => "熟甲虫   恢复 3 生命。加热到 4 会焦化。",
            CookingStage.Charred => "焦化甲虫   已不可食用，器官也已失活。",
            _ => "甲虫尸体   生食恢复 1，熟食恢复 3。加热到 2 会损失活性器官。"
        },
        _ => "捕食者   优先寻找可达食物，饱足持续 50 t。已公开的动作只在下一次决策时改变。"
    };

    private static string Problem(PlayerAction action, PlanResult result) => result.Failure switch
    {
        HeatFailure.EmptySource => "热源已空，换一个有热量的物体。",
        HeatFailure.FullTarget => "接收者容量已满。",
        HeatFailure.SameEntity => "热源和接收者需要是两个不同物体。",
        _ => action switch
        {
            Throw => "诱饵需要同格的甲虫尸体。选择两条边以内的空地，例如空石台。",
            Transfer => "选取同格或邻格内可储热的目标。士兵与控制器可以分别选中。",
            Move { Destination: "channel" } => "需要相邻且已经结冰的水沟。可以先用急冷或吸热。",
            Move => "只能走到相邻的可通行地点。每一步沿一条虚线移动。",
            Harvest => "需要邻近的活性器官和空的器官槽。",
            Eat => "需要邻近且尚未被吃掉的可食用尸体。",
            Implant => "需要先从甲虫尸体切取活性器官。",
            Leave => "需要先抵达出口。可以把移动和离开排在一起。",
            Detach => "先让控制器过热停机，再在同格或邻格剥离。",
            _ => "当前无法执行这个行动。"
        }
    };

    private void SidePanel()
    {
        Fill(940, 62, 340, 382, C("101b2b"));
        Fill(940, 62, 2, 382, Line);
        Text("公开意图", 960, 91, 18, White, bold: true);
        Text("剩余时间", 1186, 91, 14, Muted);
        int y = 123;
        void IntentLine(string actor, string text, Color color, ScheduledEffect? scheduled)
        {
            Fill(962, y - 13, 5, 12, color);
            Text(actor, 977, y, 15, color);
            Text(text, 1044, y, 15, White);
            if (scheduled != null)
                Text($"{scheduled.Tick - state.Tick} t", 1200, y, 16, color, 58, true);
            y += 30;
        }
        var predator = state.PublicTimeline.FirstOrDefault(e => e.Effect is WorldEffect.PredatorTurn);
        if (predator?.Effect is WorldEffect.PredatorTurn turn)
            IntentLine("捕食者", turn.Action switch
            {
                PredatorAction.Move => $"移向{NameOf(turn.Destination!)}",
                PredatorAction.Attack => "扑咬你  −2", PredatorAction.Rest => "休息",
                PredatorAction.Wake => "饱足 · 等待苏醒", _ => "吞食甲虫"
            }, turn.Action == PredatorAction.Wake ? Green : Lilac, predator);

        var guard = Room.Soldier!;
        var next = state.PublicTimeline.FirstOrDefault(e => e.Effect is WorldEffect.ForcedAttack ||
            e.Effect is WorldEffect.CoolController timer && timer.ShutdownNumber == guard.ShutdownNumber);
        IntentLine("士兵", guard.Released ? "已解放" : guard.Online ? "向邻格开火  −2" : "停机 · 即将重启",
            guard.Online ? Red : Mint, guard.Released ? null : next);
        var drill = state.PublicTimeline.FirstOrDefault(e => e.Effect is WorldEffect.Generate);
        IntentLine("钻机", Entity("drill")!.Heat == 6 ? "储热已满" : "产热  +1", Gold, drill);

        Fill(960, 201, 302, 1, Line);
        if (inspected != "")
        {
            Text($"观察  /  {NameOf(inspected)}", 960, 232, 18, Mint, bold: true);
            Text($"位于  {NameOf(CellFor(inspected))}", 960, 265, 16, White);
            var entity = Entity(inspected == "player" ? "heart" : inspected);
            if (entity != null)
                Text($"热量  {Heat(entity.InstanceId)}", 960, 297, 16, Gold);
            if (inspected == "body")
                Text(entity?.HasActiveOrgan == true ? "隔热组织仍有活性" : "无活性器官", 960, 329, 16, Green);
            if (inspected == "predator")
                Text($"生命  {Room.Predator!.HitPoints}    饱足剩余  {Math.Max(0, Room.Predator.SatedUntil - state.Tick)} t", 960, 297, 16, Lilac);
            if (inspected is "controller" or "soldier")
                Text(guard.Released ? "连接已移除" : guard.Online ? "连接中 · 过热可停机" : "停机中 · 可剥离", 960, 329, 16, Mint);
            Text("观察免费。右键关闭。", 960, 394, 15, Muted);
            return;
        }

        var report = Valid(suggestion) ? suggestion : forecast ?? last;
        bool history = forecast == null && !Valid(suggestion) && last != null;
        Text(history ? "结算记录" : Valid(suggestion) ? "试排预览" : "行动预览", 960, 232, 18, history ? White : Mint, bold: true);
        if (report == null)
        {
            Text("先选一条路", 960, 273, 19, White, bold: true);
            Text("水沟吸热结冰，或从士兵旁绕过。", 960, 306, 16, Muted);
            Text("把热桥拖到钻机，再点控制器，", 960, 350, 16, Muted);
            Text("也能让士兵暂时停机。", 960, 379, 16, Muted);
            Text("计划不会推进时间。", 960, 420, 15, Mint);
            return;
        }
        if (!history)
            Text($"+{report.Tick - state.Tick} t   生命 {report.HitPoints}   AP {report.ActionPoints}", 1065, 232, 15,
                report.HitPoints < state.HitPoints ? Red : White, 202);
        var rows = Describe(report);
        int offset = Math.Min(Math.Max(0, rows.Count - 6), logOffset);
        for (int i = offset; i < Math.Min(offset + 6, rows.Count); i++)
        {
            var (tick, text, color) = rows[i];
            int baseline = 262 + 25 * (i - offset);
            Text($"{tick:00}t", 960, baseline, 14, Muted);
            Text(text, 1009, baseline, 15, color);
        }
        string footer = report.Stop switch
        {
            StopReason.PlayerDied => "致命伤害 · 行动将终止",
            StopReason.Interrupted => "目标失效 · 行动落空",
            StopReason.TurnEnded => "回合结束 · 补充行动点",
            StopReason.RoomCompleted => "将抵达出口并离开",
            StopReason.NewThreat => "新威胁 · 队列暂停",
            _ => report.Uncertain ? "有未公开的风险" : history ? "本次结算完成" : Valid(suggestion) ? "试排 · 尚未入队" : "确认后执行"
        };
        Text(footer, 960, 424, 15, report.Stop is StopReason.PlayerDied or StopReason.Interrupted ? Red : Mint);
        if (rows.Count > 6)
            Text($"滚轮 {offset + 1}–{offset + 6}/{rows.Count}", 1148, 424, 14, Muted);
    }

    private static List<(long, string, Color)> Describe(PlanResult result)
    {
        var rows = new List<(long, string, Color)>();
        foreach (var e in result.Events)
        {
            void Add(string text, Color color) => rows.Add((e.Tick, text, color));
            switch (e.Kind)
            {
                case EventKind.Damage: Add($"{NameOf(e.SourceId)}命中  生命 −{e.Before - e.After}", Red); break;
                case EventKind.Moved: Add($"{NameOf(e.SourceId)} → {NameOf(e.TargetId)}", White); break;
                case EventKind.Threat: Add("捕食者准备扑咬", Red); break;
                case EventKind.Ate: Add($"{NameOf(e.SourceId)}进食  生命 +{e.After - e.Before}", Green); break;
                case EventKind.Missed: Add($"{NameOf(e.SourceId)}行动落空", Muted); break;
                case EventKind.Recovered: Add("恢复 3 AP · 重新抽牌", Mint); break;
                case EventKind.Retreated: Add($"{NameOf(e.SourceId)}退至{NameOf(e.TargetId)}", Blue); break;
                case EventKind.Thrown: Add($"甲虫抛至{NameOf(e.ToPosition!)}", Green); break;
                case EventKind.Harvested: Add("已切取隔热组织", Green); break;
                case EventKind.Implanted: Add("移植 · 吸热上限和热伤 −1", Green); break;
                case EventKind.Released: Add("控制器剥离 · 士兵获救", Mint); break;
                case EventKind.Shutdown: Add("控制器停机 20 t", Mint); break;
                case EventKind.Restarted: Add("控制器重启", Red); break;
                case EventKind.Left: Add("离开洞穴", Gold); break;
                case EventKind.Interrupted: Add("目标失效", Red); break;
                case EventKind.Completed when e.TargetId == "player": Add("等待结束", White); break;
                case EventKind.HeatResolved when e.Heat is { Transferred: > 0 } heat:
                    var tx = heat.Command;
                    if (tx.Flow == HeatFlow.Transfer)
                        Add($"{NameOf(tx.FromId)} → {NameOf(tx.ToId)}  {heat.Transferred} 热", Gold);
                    else if (tx.Flow == HeatFlow.Generation)
                        Add("钻机产热 +1", Muted);
                    else
                        Add("控制器散热", Muted);
                    foreach (var change in heat.Changes)
                        if (change.Rule is not (HeatRule.Deposit or HeatRule.Withdraw))
                            Add(change.Rule switch
                            {
                                HeatRule.Thaw => "水沟解冻", HeatRule.Freeze => "水沟冻结 · 可以通过",
                                HeatRule.Cook => "甲虫熟化", HeatRule.Char => "甲虫焦化", _ => "器官失活"
                            }, change.Rule == HeatRule.Freeze ? Blue : Gold);
                    break;
            }
        }
        return rows;
    }

    private void Overlay()
    {
        zones.Clear();
        DrawRect(R(0, 0, 1280, 720), C("040812d8"));
        bool help = modal == "help", end = modal == "finish";
        int top = help ? 80 : end ? 134 : 205;
        var accent = end && state.HitPoints == 0 ? Red : Mint;
        Box(R(302, top, 676, 720 - 2 * top), Panel, accent);
        Fill(308, top + 6, 664, 4, accent);
        Sprite("mark", 355, top + 63, 3);
        Text(help ? "洞穴行动指南" : end ? Room.Complete ? "已离开裂隙洞穴" : "生命耗尽" : "重新开始本房间？",
            392, top + 61, 26, White, bold: true);
        if (help)
        {
            string[] helpLines = [
                "目标   走到出口，再选择「离开」。敌人存活也能通关。",
                "移动   点击地点名走一步。点角色或设备免费观察，右键取消。",
                "行动   点下方操作再点目标。每步 1 AP，通常耗时 10 t。",
                "排队   最多三步，空格执行。退格撤回，点击队列步骤可截断。",
                "换手   AP 用尽或主动结束后，经过 10 t 恢复并抽五张。",
                "热桥   拖到热源，再点接收者。两端都要在自己同格或邻格。",
                "急冷   拖到水沟等热源，5 t 内吸热。冰面回暖会解冻。",
                "诱饵   将牌拖到空石台，投出脚下的尸体。捕食者优先找食物。",
                "器官   甲虫加热前可切取。移植后，热伤和吸热上限各减 1。",
                "解放   让控制器达到 2 热量，趁它停机的 20 t 内完成剥离。"
            ];
            for (int i = 0; i < helpLines.Length; i++)
                Text(helpLines[i], 343, 188 + i * 36, 17, i is 0 or 5 ? Mint : White);
            Button("close", "返回洞穴   ESC", R(502, 562, 276, 50), true);
        }
        else if (end)
        {
            var soldier = Room.Soldier!;
            Text($"耗时    {state.Tick} t       生命    {state.HitPoints} / 10       储热    {Heat("heart")}", 349, 265, 22, accent);
            Text($"手牌    {state.Hand.Count} 张        剩余行动点    {state.ActionPoints}        隔热器官    " +
                (Room.Organ == null ? "未取得" : Room.Organ.Implanted ? "已移植" : "已切取"), 349, 314, 18, White);
            Text($"士兵    {(soldier.Released ? "已解放" : soldier.Online ? "受控" : "暂时停机")}        " +
                $"捕食者    {(Room.Predator!.SatedUntil > state.Tick ? "饱足" : "饥饿")}        " +
                $"甲虫    {(Entity("body") == null ? "已消耗" : NameOf(Entity("body")!.PositionId))}", 349, 358, 18, White);
            Text(Room.Complete ? "房间完成。试试换一条路，看看会留下什么。" : "注意右侧的敌人意图，预览能帮你避开致命攻击。",
                349, 428, 18, Muted);
            Button("reset", "再试一次     SPACE", R(488, 488, 304, 55), true);
        }
        else
        {
            Text("当前房间的行动与进度会重置。", 348, 333, 19, Muted);
            Button("close", "取消   ESC", R(350, 408, 270, 54));
            Button("reset", "重新开始", R(653, 408, 270, 54), true);
        }
    }
}
