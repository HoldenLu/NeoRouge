using Godot;
using Neo.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using static Neo.Core.PlayerAction;

namespace Neo.Game;

public partial class TrialGame : PixelCanvas
{
    private RunSimulation? run;
    private RunSnapshot state = null!;
    private BattleView Actual => state.Battle!;
    private BattleView View => beat?.Frame ?? Actual;
    private readonly List<Play> plan = [];
    private readonly List<(string Key, Rect2 Box)> zones = [];
    private readonly Queue<RunEvent> replay = [];
    private RunEvent? beat;
    private float elapsed, duration, clock;
    private bool planning, help, inspecting;
    private string aimed = "", hover = "", pressed = "", selected = "", notice = "";
    private Vector2 pointer;
    private PlanResult? prediction;
    private uint seed = 42;
    private bool testing;
    private int scroll;
    private bool Active => run != null && Actual.Hp > 0 && Actual.Mode == PlayMode.Combat;
    private ActionCard? Card(string id) => state.Hand.FirstOrDefault(c => c.InstanceId == id);
    private string Hit(Vector2 at) => zones.LastOrDefault(z => z.Box.HasPoint(at)).Key ?? "";
    private ActionCard? Focus => Card(selected.Length > 0 ? selected : hover);
    private bool Busy => beat != null;

    public override void _Ready()
    {
        Scale = Vector2.One * .5f;
        TextureFilter = TextureFilterEnum.Nearest;
        var revision = System.Environment.GetEnvironmentVariable("NEO_REVISION") ?? "local";
        GetWindow().Title = $"Neo · 三圣器 · {revision}";
        GD.Print($"Trial ready | Revision {revision} | Core {typeof(Trial).Assembly.ManifestModule.ModuleVersionId}");
#if DEBUG
        if (OS.GetCmdlineUserArgs().Contains("--check-cave"))
            CallDeferred(MethodName.OpenCave);
        if (OS.GetCmdlineUserArgs().Contains("--check-trial"))
        {
            testing = true;
            CheckTrial();
        }
#endif
    }

    private void OpenCave() => GetTree().ChangeSceneToFile("res://Scenes/Main.tscn");

    private void Reset(Relic? relic = null)
    {
        run = relic == null ? null : RunSimulation.StartTrial(relic.Value, seed);
        Refresh();
    }

    private void Refresh()
    {
        if (run != null) state = run.Snapshot();
        aimed = selected = pressed = notice = hover = "";
        plan.Clear();
        inspecting = planning = help = false;
        prediction = null;
        scroll = 0;
        zones.Clear();
    }

    private Play Aim(ActionCard card)
    {
        if (!card.Skill!.Targeted) return new(card.InstanceId);
        var units = Actual.Enemies;
        if (units.Any(u => u.Id == hover))
            return new(card.InstanceId, hover);
        var projected = plan.Count == 0 ? units : run!.Preview(plan.ToArray()).Battle!.Enemies;
        return new(card.InstanceId, projected.FirstOrDefault(u => u.Hp > 0)?.Id ?? "");
    }

    private void Predict()
    {
        aimed = "";
        prediction = null;
        if (!Active || Busy) return;
        if (hover == "end" && plan.Count == 0 && selected == "")
            prediction = run!.Preview(new EndTurn());
        else if (Focus is { } card && plan.All(p => p.CardId != card.InstanceId))
        {
            var action = Aim(card);
            aimed = action.TargetId;
            prediction = run!.Preview([.. plan, action]);
        }
        else if (plan.Count > 0)
            prediction = run!.Preview(plan.ToArray());
    }

    private static string Problem(PlanResult r) => r.Stop switch
    {
        StopReason.CardUnavailable => "无法出牌 · 检查体力、弹仓或已用牌",
        StopReason.InvalidTarget => "目标已失效 · 请重新选择",
        StopReason.InvalidPlan => "队列已满",
        _ => ""
    };

    private void Submit(params PlayerAction[] actions)
    {
        var result = run!.Execute(actions);
        foreach (var e in result.Events)
            if (e.Frame != null && e.Kind != EventKind.Completed)
                replay.Enqueue(e);
        Refresh();
        notice = Problem(result);
        if (result.Stop == StopReason.NewThreat) notice = "新威胁 · 后续未出牌";
        if (result.Stop == StopReason.Interrupted) notice = "目标失效 · 后续未出牌";
        NextBeat();
    }

    private void NextBeat()
    {
        beat = replay.TryDequeue(out var e) ? e : null;
        elapsed = 0;
        duration = beat?.Kind switch
        {
            EventKind.Pulse => .23f,
            EventKind.Started => .16f,
            EventKind.Damage or EventKind.Broken => .49f,
            _ => .32f
        };
    }

    public override void _Process(double delta)
    {
        clock += (float)delta;
        if (Busy)
        {
            elapsed += (float)delta;
            if (elapsed >= duration || testing && !showBeats) NextBeat();
        }
        QueueRedraw();
    }

    private bool showBeats = false;

    private void Use(ActionCard card)
    {
        var play = Aim(card);
        var result = run!.Preview([.. plan, play]);
        notice = Problem(result);
        selected = "";
        if (notice != "") return;
        if (planning)
        {
            if (plan.Count > 0 && run!.Preview(plan.ToArray()).Stop != StopReason.Completed)
            {
                notice = "队列已中断或结束 · 请先修改";
                return;
            }
            plan.Add(play);
            scroll = 0;
        }
        else Submit(play);
    }

    private void Activate(string key)
    {
        notice = "";
        if (key == "help") { help = !help; return; }
        if (help) return;
        if (key == "cave") { OpenCave(); return; }
        if (key == "seed") { seed++; return; }
        if (key.StartsWith("pick/")) { Reset((Relic)int.Parse(key[5..])); return; }
        if (run == null) return;
        if (key == "inspect" && run.ExplorationHand.FirstOrDefault() is Observe observe)
        {
            run.Execute(observe);
            inspecting = !inspecting;
            return;
        }
        if (key == "menu") { Reset(); return; }
        if (key == "retry") { Reset(Actual.Relic); return; }
        if (key.StartsWith("reward/"))
        {
            if (run.ContinueTrial(int.Parse(key[7..]))) Refresh();
            return;
        }
        if (!Active) return;
        if (key == "mode") { planning = !planning; plan.Clear(); selected = ""; }
        else if (key == "undo" && plan.Count > 0) plan.RemoveAt(plan.Count - 1);
        else if (key.StartsWith("remove/") && int.TryParse(key[7..], out int index) && index < plan.Count)
            plan.RemoveAt(index);
        else if (key == "end" && plan.Count == 0) Submit(new EndTurn());
        else if (key == "go" && plan.Count > 0)
        {
            var result = run.Preview(plan.ToArray());
            notice = Problem(result);
            if (notice == "") Submit(plan.ToArray());
        }
        else if (Card(key) is { } c)
        {
            if (plan.Any(p => p.CardId == key)) { plan.RemoveAll(p => p.CardId == key); selected = ""; }
            else if (!c.Skill!.Targeted) Use(c);
            else selected = selected == key ? "" : key;
        }
        else if (Card(selected) is { } chosen && Actual.Enemies.Any(u => u.Id == key && u.Hp > 0))
            Use(chosen);
        else selected = "";
    }

    public override void _Input(InputEvent input)
    {
        if (Busy) return;
        if (input is InputEventKey { Pressed: true, Echo: false } k)
        {
            if (k.Keycode == Key.Escape) { help = false; selected = ""; }
            else if (k.Keycode == Key.F1) Activate("help");
            else if (k.Keycode == Key.F3 && run == null) OpenCave();
            else if (Active && !help)
            {
                if (k.Keycode == Key.Space) Activate(plan.Count > 0 ? "go" : "end");
                if (k.Keycode == Key.Q) Activate("mode");
                if (k.Keycode == Key.Backspace) Activate("undo");
            }
            Predict();
            return;
        }
        if (input is not InputEventMouse mouse) return;
        pointer = GetGlobalTransformWithCanvas().AffineInverse() * mouse.Position;
        string old = hover;
        hover = Hit(pointer);
        if (input is InputEventMouseButton button)
        {
            if (button.Pressed && button.ButtonIndex == MouseButton.Right)
                pressed = selected = notice = "";
            if (button.Pressed && button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                scroll = Math.Max(0, scroll + (button.ButtonIndex == MouseButton.WheelDown ? 1 : -1));
            if (button.ButtonIndex == MouseButton.Left)
            {
                if (button.Pressed) pressed = hover;
                else
                {
                    if (pressed == hover) Activate(hover);
                    else if (!help && Active && Card(pressed) is { } c && !plan.Any(p => p.CardId == pressed)
                        && (c.Skill!.Targeted ? Actual.Enemies.Any(u => u.Id == hover && u.Hp > 0)
                            : pointer.Y is > 45 and < 410)) Use(c);
                    else selected = "";
                    pressed = "";
                }
            }
        }
        if (Active && pressed != "" && Card(pressed) != null && hover != pressed) selected = pressed;
        if (old != hover || input is InputEventMouseButton)
        {
            if (old != hover) { notice = ""; scroll = 0; }
            Predict();
        }
    }
}
