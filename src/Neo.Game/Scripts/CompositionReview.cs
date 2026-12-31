using Godot;
using Neo.Core;
using System;
using System.Linq;
using static Neo.Core.PlayerAction;

namespace Neo.Game;

// 独立构图样机。命中区基于概念画，不参与距离判定，也不用于正式碰撞。
public partial class CompositionReview : Node2D
{
#if DEBUG
    private readonly RunSimulation run = Cave.Create(42);
    private readonly SystemFont font = new() { FontNames = ["Microsoft YaHei UI"] };
    private ImageTexture picture = null!;
    private record Spot(string Id, string Label, Rect2 Area, params PlayerAction[] Example);
    private Spot[] spots = [];
    private Spot? focus;
    private bool reveal;
    internal string Message => message;
    private string message = "";
    private Spot? Hit(Vector2 point) => spots.LastOrDefault(s => s.Area.HasPoint(point));

    public override void _Ready()
    {
        if (GetParent() is not Main) Scale = Vector2.One * 0.5f;
        TextureFilter = TextureFilterEnum.Nearest;
        using var image = Image.LoadFromFile(ProjectSettings.GlobalizePath("res://../../docs/concepts/cave.png"));
        picture = ImageTexture.CreateFromImage(image);
        string[] attacks = ["重击 · 直接造成物理伤害", "汲热击 · 攻击并吸取可用热量", "灼击 · 攻击并释放已有储热"];
        spots = [
            new("heart", "源生者 · 查看身体", new(15, 52, 216, 445)),
            new("drill", "钻机 · 吸热", new(250, 88, 191, 207), new Transfer("drill", "heart")),
            new("body", "甲虫尸体 · 切取", new(277, 368, 152, 91), new Harvest("body")),
            new("alcove", "石台 · 移动", new(437, 448, 124, 38), new Move("alcove")),
            new("ditch", "水沟 · 常驻吸热", new(575, 365, 295, 137), new Transfer("ditch", "heart")),
            new("exit", "出口 · 需先抵达", new(906, 72, 121, 132)),
            new("predator", "捕食者 · 远处寻食", new(494, 85, 413, 217)),
            new("soldier", "士兵 · 绕路靠近", new(1057, 182, 146, 184), new Move("bypass")),
            new("controller", "控制器 · 钻机供热", new(1150, 222, 61, 74), new Transfer("drill", "heart"), new Transfer("heart", "controller")),
            .. Enumerable.Range(0, 5).Select(i => new Spot($"design-{i}", $"设计草案 · {attacks[i % 3]}",
                new(314 + i * 155, 524, 143, 180))),
            new("end", "结束回合", new(1104, 586, 162, 81), new EndTurn())
        ];
        if (OS.GetCmdlineUserArgs().Contains("--check-composition"))
            Check();
    }

    private string Describe(Spot spot)
    {
        if (spot.Example.Length == 0)
            return spot.Label;
        var result = run.Preview(spot.Example);
        var heat = result.Entities!.Single(e => e.InstanceId == "heart").Heat;
        string effect = result.Events.Any(e => e.Kind == EventKind.Shutdown) ? "士兵停机" :
            result.Entities!.Any(e => e.InstanceId == "ditch" && e.IsIceBridge) ? "水沟冻结" :
            result.Events.Any(e => e.Kind == EventKind.Thrown) ? "尸体移位" :
            result.Events.Any(e => e.Kind == EventKind.Harvested) ? "获得器官" : "";
        if (result.Events.Any(e => e.Kind == EventKind.Damage))
            effect = string.Join(" → ", result.Events.Where(e => e.Kind is EventKind.Damage or EventKind.Shutdown)
                .Select(e => e.Kind == EventKind.Damage ? $"受伤 {e.Before - e.After}" : "士兵停机"));
        return $"{spot.Label}   →   {effect}  {result.Tick}t   生命 {result.HitPoints}   储热 {heat}   行动 {result.ActionPoints}";
    }

    public override void _Input(InputEvent input)
    {
        if (input is InputEventKey { Keycode: Key.Alt } key)
            reveal = key.Pressed;
        if (input is InputEventMouse mouse)
        {
            var next = Hit(GetGlobalTransformWithCanvas().AffineInverse() * mouse.Position);
            if (focus != next)
            {
                focus = next;
                message = next == null ? "" : Describe(next);
            }
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawTextureRect(picture, new(0, 0, 1280, 720), false);
        foreach (var s in spots)
            if (reveal || focus == s)
                DrawRect(s.Area, focus == s ? Colors.Gold : Colors.Aquamarine, false, 2);
        void Tag(float x, float y, string text)
        {
            float width = font.GetStringSize(text, fontSize: 18).X + 24;
            DrawRect(new(x, y, width, 32), new Color("08151af5"));
            DrawString(font, new(x + 12, y + 23), text, fontSize: 18, modulate: Colors.LightCyan);
        }
        Tag(252, 6, "只读样机 · 悬停预览 · Alt 热区 · F2 返回");
        foreach (var item in run.Snapshot().PublicTimeline)
            if (item.Effect is WorldEffect.ForcedAttack)
                Tag(1028, 125, $"士兵  {item.Tick}t 后开火");
            else if (item.Effect is WorldEffect.PredatorTurn turn)
                Tag(660, 39, $"捕食者  {item.Tick}t 后{(turn.Action == PredatorAction.Move ? "移动" : turn.Action.ToString())}");
        if (message.Length > 0)
            Tag(452, 465, message);
    }

    private void Check()
    {
        try
        {
            foreach (var s in spots)
            {
                if (Hit(s.Area.GetCenter()) != s ||
                    (s.Example.Length > 0 && run.Preview(s.Example).CompletedSteps != s.Example.Length))
                    throw new InvalidOperationException(s.Id);
                GD.Print(Describe(s));
            }
            if (Hit(new(1170, 242))?.Id != "controller" || run.Snapshot().Tick != 0)
                throw new InvalidOperationException("控制器命中或预览污染");
            GD.Print($"COMPOSITION_PASS {spots.Length}");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.Message);
            GetTree().Quit(1);
        }
    }
#endif
}
