using Godot;
using Neo.Core;
using System;
using System.Linq;

namespace Neo.Game;

public partial class TrialGame
{
    private void Button(string id, string name, Rect2 area, Color tint, bool primary = false)
    {
        bool hot = hover == id;
        Box(area, primary ? (hot ? White : tint) : hot ? tint.Darkened(.75f) : Panel, hot ? White : tint);
        Text(name, area.Position.X, area.GetCenter().Y + 7, 18, primary ? Ink : tint, area.Size.X, true);
        zones.Add((id, area));
    }

    public override void _Draw()
    {
        zones.Clear();
        CaveArt(run == null ? 1 : View.Stage);
        if (run == null) SelectRelic();
        else if (!Active && !Busy) Outcome();
        else Board();
        if (help)
        {
            zones.Clear();
            Fill(0, 0, 1280, 720, C("080a14cd"));
            Box(R(240, 90, 800, 540), Ink, Gold);
            Text("战斗手册", 279, 144, 30, Gold, bold: true);
            string[] lines = [
                "拖牌到敌人，或点牌再点敌人。防御与装填点一下生效。右键取消。",
                "每轮 3 体力。时间走完才出招，同刻你先。条纹预示消耗，红框预示敌人行动。",
                "空格结束回合，推进 2 点时间后清除旧格挡、反击、反伤，再抽 5 张。",
                "Q 开关联出。点击队列项移除，退格撤回末项，空格执行。滚轮查看长预测。",
                "岩环   同形 +2 攻或防，换形 +1 碎片，最多 6 片。晶剑斩可消耗碎片。",
                "炮甲   双仓各 3 发。射击不走时，装填需 2 时间。引爆仅清除目标身上的熔岩。",
                "暗甲   实伤全额、格挡量折半转暗能，上限 12。反击可叠，反伤不叠。",
                "破势   蓄势期间打出足够生命伤害即可取消重击。四战之间保留生命和奖励牌。"
            ];
            for (int i = 0; i < lines.Length; i++) Text(lines[i], 278, 197 + i * 44, 17, i < 4 ? White : Mint);
            Button("help", "返回战斗   F1", R(515, 548, 250, 49), Mint, true);
        }
    }

    private void SelectRelic()
    {
        Fill(0, 0, 1280, 720, C("080d1c75"));
        Text("源 生 者    /    地 心 试 炼", 0, 50, 17, Gold, 1280, true);
        Text("选择你的圣器", 0, 105, 38, White, 1280, true);
        string[] intro = ["换形聚岩，同形共鸣", "双膛连射，点燃熔岩", "承伤蓄暗，迎击反震"];
        string[] tip = ["先架盾，再用晶剑消耗碎片", "先连射附岩，再引爆或装填", "让敌人撞上格挡，再释放暗能"];
        for (int i = 0; i < 3; i++)
        {
            int x = 93 + i * 374;
            var relic = (Relic)i;
            var color = new[] { Gold, Red, Lilac }[i];
            var key = $"pick/{i}";
            var box = R(x, 144, 346, 430);
            Box(box, hover == key ? color.Darkened(.83f) : C("101423ee"), hover == key ? White : color);
            Fill(x + 140, 144, 66, 4, color);
            Portrait(relic, x + 173, 364, 8, false);
            Text(Trial.Title(relic), x, 410, 27, color, 346, true);
            Text(intro[i], x, 451, 20, White, 346);
            Text(tip[i], x, 484, 16, Muted, 346);
            zones.Add((key, box));
            Button(key, $"进入试炼   /   {Trial.Starter(relic).Length} 张", R(x + 49, 509, 248, 43), color, true);
        }
        Button("seed", $"更换种子   {seed}", R(92, 627, 212, 44), Muted);
        Text("四场连战    ·    三选一成长    ·    挑战守刻者", 313, 655, 18, Muted, 620);
        Button("help", "手册  F1", R(935, 627, 105, 44), Mint);
        Button("cave", "旧洞穴  F3", R(1053, 627, 135, 44), Muted);
    }

    private void Outcome()
    {
        Fill(0, 0, 1280, 720, C("090d1ab0"));
        var b = Actual;
        bool dead = b.Hp <= 0, reward = !dead && b.Stage < Trial.Stages;
        Text($"第 {b.Stage} 战    /    {Trial.Title(b.Relic)}    /    生命 {b.Hp}    /    牌组 {b.DeckSize} 张", 0, 84, 19, Gold, 1280);
        Text(dead ? "心跳停止" : reward ? "胜利 · 选择一张加入牌组" : "守刻者已倒下", 0, 156, 36, dead ? Red : Mint, 1280, true);
        if (reward)
        {
            for (int i = 0; i < 3; i++)
                PaintCard($"reward/{i}", b.Rewards[i], R(243 + i * 272, 228, 244, 208), false);
            Text("保留现有生命与牌组  ·  下场恢复圣器初始状态", 0, 490, 18, White, 1280);
            Button("reward/-1", "跳过奖励，进入下一战", R(492, 538, 296, 52), Muted);
        }
        else
        {
            Portrait(b.Relic, 640, 422, 9, false);
            Text($"累计时间 {b.Tick}    /    种子 {seed}    /    留下 {state.Entities.Count} 具尸体", 0, 480, 20, White, 1280);
            Button("retry", "同种子重试", R(496, 530, 288, 55), Mint, true);
        }
        if (!dead)
        {
            Button("inspect", inspecting ? "收起观察" : "探索 · 观察尸体", R(46, 616, 188, 44), Blue);
            if (inspecting)
            {
                Box(R(28, 178, 210, 415), Ink, Blue);
                int y = 214;
                foreach (var body in state.Entities)
                {
                    Text(body.DefinitionId, 42, y, 16, White);
                    Text(body.HasActiveOrgan ? "器官活性正常" : "器官受热失活", 42, y + 23, 15, body.HasActiveOrgan ? Mint : Red);
                    y += 61;
                }
            }
        }
        Button("menu", "重新选择圣器", R(512, 616, 256, 44), Muted);
    }

    private static string FormName(Shape s) => s switch
    {
        Shape.Sword => "剑",
        Shape.Spear => "矛",
        Shape.Shield => "盾",
        Shape.Axe => "斧",
        Shape.Hammer => "锤",
        _ => "未聚合"
    };

    private void Board()
    {
        var b = View;
        Fill(0, 0, 220, 410, C("111727f6"));
        Fill(219, 0, 2, 410, Rust);
        Text(Trial.Title(b.Relic), 0, 34, 22, Gold, 219, true);
        Portrait(b.Relic, 110, 234, 7, true);
        Text($"生命   {b.Hp} / {Trial.Life}", 18, 266, 18, White);
        Fill(18, 276, 182, 8, Line);
        Fill(18, 276, 182f * b.Hp / Trial.Life, 8, Red);
        Text($"格挡 {b.Block}", 18, 313, 18, Blue);
        Text($"体力 {b.Energy} / 3", 110, 313, 18, Mint);
        Text(b.Relic switch
        {
            Relic.Ring => $"{FormName(b.Form)}   碎片 {b.Shards}/6",
            Relic.Cannon => $"左 {b.Left}/3     右 {b.Right}/3",
            _ => $"暗能 {b.Dark}/12"
        }, 0, 352, 20, Gold, 219, true);
        Text(b.Relic switch
        {
            Relic.Ring => "同形增强 · 换形聚岩",
            Relic.Cannon => "速射附岩 · 激流引爆",
            _ => $"反击 {b.Counter}   反伤 {(b.Reflect ? "开" : "关")}"
        }, 0, 385, 16, Muted, 219);
        Fill(221, 0, 1059, 48, C("0c101edd"));
        Text($"试炼  0{b.Stage} / 04     ·     时间 {b.Tick}", 245, 31, 18, White, bold: true);
        Text($"抽牌 {state.DrawCount}    弃牌 {state.DiscardCount}    牌组 {b.DeckSize}", 659, 31, 17, Muted);
        Button("help", "手册 F1", R(1044, 6, 103, 35), Mint);
        Button("menu", "重选圣器", R(1158, 6, 108, 35), Muted);
        for (int i = 0; i < b.Enemies.Count; i++)
        {
            var u = b.Enemies[i];
            if (u.Hp > 0 || beat?.TargetId == u.Id)
                Enemy(u, b.Enemies.Count == 1 ? 746 : 497 + i * 482, i);
        }
        if (beat is { TargetId: "player" } e)
            Text(e.Detail!, 0, 125 - elapsed * 46, 22, e.Kind == EventKind.Guard ? Blue : Red, 220, true);
        Timeline();
        int n = state.Hand.Count;
        float w = Math.Min(198, 1030f / Math.Max(1, n) - 6);
        for (int i = 0; i < n; i++)
        {
            var card = state.Hand[i];
            float x = 526 - n * (w + 6) / 2 + i * (w + 6);
            PaintCard(card.InstanceId, card.Skill!, R(x, 521, w, 184), plan.Any(p => p.CardId == card.InstanceId));
        }
        Button("mode", planning ? "退出连出  Q" : "连出模式  Q", R(1059, 523, 207, 44), planning ? Gold : Muted);
        if (planning) Button("undo", "撤回   退格", R(1059, 579, 207, 42), White);
        else Text("右键取消选牌", 1059, 605, 16, Muted, 207);
        bool go = plan.Count > 0;
        Button(go ? "go" : "end", go ? "执行连出  空格" : "结束回合  +2t", R(1059, 636, 207, 68), Mint, true);
        if (Active && Card(selected) is { } picked)
        {
            var origin = zones.FirstOrDefault(z => z.Key == selected).Box.GetCenter();
            DrawLine(origin, pointer, Gold, 3);
            DrawCircle(pointer, 9, Gold, false, 3);
            Text(picked.Skill!.Name, pointer.X - 75, pointer.Y - 19, 18, Gold, 150, true);
        }
    }
}
