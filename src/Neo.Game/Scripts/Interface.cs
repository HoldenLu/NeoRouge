using Godot;
using Neo.Core;
using System;
using System.Linq;
using System.Collections.Generic;
using static Neo.Core.PlayerAction;

namespace Neo.Game;

public partial class Main
{
    private static Color C(string hex) => new(hex);
    private static readonly Color Ink = C("0a101b"), Panel = C("141f30"), Line = C("314256"),
        White = C("edf1e7"), Muted = C("a1b4c6"), Mint = C("69ebc5"), Red = C("ff8879"),
        Gold = C("ffbf68"), Blue = C("78dcff"), Green = C("bde98b"), Lilac = C("e2abef");
    private readonly SystemFont font = new() { FontNames = ["Microsoft YaHei", "Noto Sans SC", "SimHei"], FontWeight = 500 };
    private readonly SystemFont titleFont = new() { FontNames = ["Microsoft YaHei", "Noto Sans SC", "SimHei"], FontWeight = 700 };
    private static Rect2 R(float x, float y, float w, float h) => new(x, y, w, h);
    private void Zone(string key, Rect2 area) => zones.Add((key, area));
    private void Fill(float x, float y, float w, float h, Color color) => DrawRect(R(x, y, w, h), color);
    private void Box(Rect2 area, Color color, Color border)
    {
        DrawRect(area, color);
        DrawRect(area, border, false, 1);
    }

    private void Text(string text, float x, float baseline, int size, Color color, float width = -1, bool bold = false)
    {
        DrawString(bold ? titleFont : font, new(x, baseline), text,
            width < 0 ? HorizontalAlignment.Left : HorizontalAlignment.Center, width, size, color);
    }

    private void Button(string key, string text, Rect2 rect, bool active = false, bool enabled = true, Color? accent = null)
    {
        bool hot = hover == key && enabled;
        var tint = accent ?? Mint;
        var bg = active ? tint : hot ? tint.Darkened(0.71f) : enabled ? C("1b2a3c") : C("121d2a");
        var fg = active ? Ink : hot ? White : !enabled ? C("708198") : accent ?? White;
        Box(rect, bg, hot ? White : active ? tint : enabled ? C("42536a") : Line);
        if (active)
            Fill(rect.Position.X + 2, rect.End.Y - 4, rect.Size.X - 4, 3, tint.Darkened(0.35f));
        Text(text, rect.Position.X, rect.GetCenter().Y + 6, rect.Size.Y >= 38 ? 18 : 16,
            fg, rect.Size.X, active);
        Zone(key, rect);
    }

    private static string NameOf(string id) => id switch
    {
        "heart" => "心脏", "player" => "源生者", "entrance" => "入口", "drill" => "钻机",
        "body" => "甲虫", "predator" => "捕食者", "soldier" => "士兵", "controller" => "控制器",
        "ditch" or "channel" => "水沟", "bypass" => "绕路", "exit" => "出口", "alcove" => "空石台",
        _ => id
    };

    private string Heat(string id)
    {
        var item = Entity(id);
        return item == null ? "—" : $"{item.Heat}/{item.Capacity}";
    }

    public override void _Draw()
    {
        if (state == null)
            return;
        zones.Clear();
        DrawRect(R(0, 0, 1280, 720), Ink);
        DrawCavern();
        Header();
        SidePanel();
        Toolbar();
        Hand();
        QueuePanel();
        if (dragging && card != null)
        {
            var tint = CardStyle(card);
            var r = R(pointer.X + 14, pointer.Y - 61, 96, 52);
            Box(r, Panel, tint.Color);
            Sprite(tint.Image, r.Position.X + 24, r.Position.Y + 35, 2);
            Text(tint.Title, r.Position.X + 47, r.Position.Y + 32, 17, tint.Color);
        }
        if (modal != "")
            Overlay();
    }

    private void Header()
    {
        Fill(0, 0, 1280, 62, C("0c1523"));
        Fill(0, 60, 1280, 2, Line);
        Sprite("mark", 38, 45, 3);
        Text("裂隙洞穴", 67, 40, 23, White, bold: true);
        Fill(184, 13, 1, 35, Line);
        void Meter(int x, string image, string label, int value, int max, Color color)
        {
            Sprite(image, x + 11, 35, 3);
            Text(label, x + 33, 31, 16, Muted);
            Text($"{value} / {max}", x + 79, 32, 18, White, bold: true);
            int w = 140 / max;
            for (int i = 0; i < max; i++)
                Fill(x + i * w, 43, w - 3, 5, i < value ? color : Line);
        }
        Meter(210, "life", "生命", state.HitPoints, Room.MaxHitPoints, Red);
        Meter(379, "fire", "储热", Entity("heart")!.Heat, 4, Gold);
        Meter(547, "ap", "行动", state.ActionPoints, 3, Mint);
        Sprite("organ", 730, 43, 3);
        Text(Room.Organ switch { null => "未移植", { Implanted: true } => "隔热组织", _ => "待移植" },
            753, 38, 17, Room.Organ == null ? Muted : Green);
        Sprite("clock", 878, 42, 3);
        Text($"{state.Tick:000} t", 904, 38, 19, White, bold: true);
        Button("help", "操作说明  F1", R(991, 14, 126, 34));
        Button("restart", "重新开始  R", R(1128, 14, 134, 34));
    }

    private void Toolbar()
    {
        Fill(0, 408, 940, 36, C("162939"));
        Fill(0, 408, 4, 36, Mint);
        Text(Hint(), 18, 432, 16, notice != "" ? Gold : mode == "" ? White : Mint);
        Fill(0, 444, 1280, 59, C("0d1724"));
        Fill(0, 444, 1280, 1, Line);
        Fill(0, 502, 1280, 1, Line);
        (string Id, string Title)[] tools = [
            ("a/move", "移动"), ("a/absorb", "吸热"), ("a/release", "放热"), ("a/harvest", "切取"),
            ("implant", "移植"), ("a/eat", "进食"), ("a/detach", "剥离"), ("wait", "等待"),
            ("end", "结束回合"), ("leave", "离开")
        ];
        for (int i = 0; i < tools.Length; i++)
        {
            var (id, name) = tools[i];
            bool selected = id == "a/" + mode;
            bool enabled = CanAppend && (Candidate(id) is not { } action || Valid(Predict(action)));
            Color? accent = id switch
            {
                "a/absorb" => Blue, "a/release" => Gold, "leave" => Mint, _ => null
            };
            Button(id, name, R(18 + i * 125, 454, 118, 38), selected || id == "leave" && enabled, enabled, accent);
        }
    }

    private (string Title, string Image, string A, string B, Color Color) CardStyle(ActionCard item) =>
        item.Effect switch
        {
            CardEffect.Transfer => ("热桥", "bridge", "最多转移 2 热", "热源 → 接收者", Gold),
            CardEffect.Absorb => ("急冷", "chill", (forecast?.Room ?? Room).Organ?.Implanted == true ?
                "最多吸收 1 热" : "最多吸收 2 热", "拖向热源", Blue),
            _ => ("诱饵", "lure", "投掷同格尸体", "拖向空地 · 2 格", Green)
        };

    private void Hand()
    {
        Text("手牌", 20, 530, 18, White, bold: true);
        Text($"{state.Hand.Count} / 5", 68, 529, 16, Mint);
        Text("拖到场景或按数字键选牌", 154, 529, 15, Muted);
        Text($"抽牌堆  {state.DrawCount}      弃牌堆  {state.DiscardCount}", 541, 529, 15, Muted);
        for (int i = 0; i < state.Hand.Count; i++)
        {
            var item = state.Hand[i];
            var style = CardStyle(item);
            string key = $"c/{i}";
            bool used = plan.Any(step => UsedCard(step) == item.InstanceId);
            bool hot = !used && (hover == key || card == item);
            int x = 18 + 148 * i, y = hot ? 534 : 542;
            Color color = style.Color;
            var rect = R(x, y, 139, 162);
            Zone(key, rect);
            Box(rect, C("131f30"), hot ? White : color.Darkened(0.38f));
            Fill(x + 4, y + 4, 131, 4, color);
            Fill(x + 5, y + 10, 129, 86, color.Darkened(0.81f));
            for (int row = 0; row < 8; row++)
                Fill(x + 5, y + 12 + 10 * row, 129, 1, color.Darkened(0.75f));
            Text((i + 1).ToString(), x + 12, y + 29, 15, Muted);
            Sprite("ap", x + 102, y + 29, 2);
            Text("1", x + 116, y + 29, 15, Mint);
            Sprite(style.Image, x + 69, y + 69, 3);
            Text(style.Title, x, y + 91, 20, color, 139, true);
            Text(style.A, x, y + 116, 16, White, 139);
            Text(style.B, x, y + 137, 14, Muted, 139);
            Text($"{item.DurationTicks} t", x, y + 156, 14, color, 139);
            if (used)
            {
                DrawRect(rect, C("081222cb"));
                Text("已入队", x, y + 90, 19, Mint, 139, true);
            }
        }
    }

    private string StepTitle(PlayerAction step) => step switch
    {
        Move => "移动", Throw => "诱饵", Harvest => "切取", Implant => "移植", Eat => "进食",
        Detach => "剥离", Leave => "离开", Wait => "等待", EndTurn => "结束回合",
        Transfer { CardId: not null } tx => CardStyle(state.Hand.First(c => c.InstanceId == tx.CardId)).Title,
        Transfer tx => tx.ToId == "heart" ? "吸热" : "放热", _ => ""
    };

    private static string StepTarget(PlayerAction step) => step switch
    {
        Move m => NameOf(m.Destination), Throw t => NameOf(t.Destination),
        Harvest cut => NameOf(cut.TargetId), Implant => "隔热组织", Eat eat => NameOf(eat.TargetId),
        Detach => "控制器", Leave => "出口", Wait => "10 t", EndTurn => "重抽手牌",
        Transfer tx => $"{NameOf(tx.FromId)} → {NameOf(tx.ToId)}", _ => ""
    };

    private void QueuePanel()
    {
        Fill(766, 503, 1, 217, Line);
        Text($"行动队列   {plan.Count} / 3", 786, 531, 18, White, bold: true);
        Text("点击步骤可撤回", 953, 530, 14, Muted);
        Button("undo", "撤回", R(1118, 510, 67, 29), enabled: plan.Count > 0);
        Button("clear", "清空", R(1194, 510, 67, 29), enabled: plan.Count > 0);
        for (int i = 0; i < 3; i++)
        {
            int x = 786 + i * 161;
            bool full = i < plan.Count;
            var area = R(x, 550, 153, 70);
            Box(area, full ? Panel : C("101927"), full ? Mint.Darkened(0.4f) : Line);
            if (!full)
            {
                Text($"0{i + 1}   ·   空", x, 591, 16, C("62748b"), 153);
                continue;
            }
            Zone($"q/{i}", area);
            Text($"0{i + 1}    {StepTitle(plan[i])}", x + 13, 577, 17, Mint, bold: true);
            Text(StepTarget(plan[i]), x + 13, 604, 15, White);
        }
        if (forecast != null)
        {
            Text($"耗时   {forecast.Tick - state.Tick} t", 787, 654, 17, Gold);
            Text($"生命 {forecast.HitPoints}   储热 {forecast.Entities!.Single(e => e.InstanceId == "heart").Heat}",
                787, 684, 16, forecast.HitPoints < state.HitPoints ? Red : White);
        }
        else
        {
            Text("规划时暂停", 787, 654, 17, White);
            Text("右键可取消选择", 787, 683, 15, Muted);
        }
        Button("execute", "执行队列     SPACE", R(972, 636, 289, 62), plan.Count > 0, plan.Count > 0);
    }
}
