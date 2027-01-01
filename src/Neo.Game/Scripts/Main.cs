using Godot;
using Neo.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using static Neo.Core.PlayerAction;

namespace Neo.Game;

public partial class Main : PixelCanvas
{
    private const uint Seed = 42;
    private RunSimulation game = Cave.Create(Seed);
    private RunSnapshot state = null!;
    private readonly List<PlayerAction> plan = [];
    private readonly Dictionary<PlayerAction, PlanResult> trials = [];
    private readonly List<(string Key, Rect2 Area)> zones = [];
    private PlanResult? forecast;
    private PlanResult? last;
    private PlanResult? suggestion;
    private string mode = "";
    private string source = "";
    private string inspected = "";
    private string notice = "";
    private string modal = "";
    private int logOffset;
    private ActionCard? card;
    private Vector2 pointer = new(-100, -100);
    private Vector2 down;
    private string hover = "";
    private string clicked = "";
    private string pressed = "";
    private bool dragging;
    private bool Confirmed => state.Room!.Complete || state.HitPoints == 0;
    private bool CanAppend => plan.Count < 3 && (forecast == null || forecast.Stop == StopReason.Completed);
    private IReadOnlyList<ThermalEntity> Projected => forecast?.Entities ?? state.Entities;
    private RoomSnapshot Room => state.Room!;
    private string NextPosition => forecast?.Room?.Position ?? Room.Position;

    public override void _Ready()
    {
        // 使用半个逻辑像素布置中文文字，默认窗口下以原生分辨率渲染。
        Scale = new(0.5f, 0.5f);
        TextureFilter = TextureFilterEnum.Nearest;
        BuildSprites();
        BuildCave();
        state = game.Snapshot();
        var core = typeof(RunSimulation).Assembly;
        var revision = System.Environment.GetEnvironmentVariable("NEO_REVISION");
        if (!string.IsNullOrWhiteSpace(revision))
            GetWindow().Title = $"Neo · {revision}";
        GD.Print($"Neo.Game ready | {core.GetName().Name} | .NET {System.Environment.Version} | scale {GetViewport().GetScreenTransform().Scale}");
        GD.Print($"Revision {revision ?? "local"} | Core {core.ManifestModule.ModuleVersionId}");
        GD.Print($"Cave ready | {Room.Position} | tick {state.Tick} | AP {state.ActionPoints} | scheduled {state.PublicTimeline.Count}");
#if DEBUG
        if (OS.GetCmdlineUserArgs().Contains("--check-cave"))
            RunChecks();
#endif
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMWindowFocusOut)
        {
            pressed = "";
            dragging = false;
        }
    }

#if DEBUG
    private CompositionReview? review;
#endif

    public override void _Input(InputEvent input)
    {
#if DEBUG
        if (input is InputEventKey { Pressed: true, Echo: false } toggle &&
            (toggle.Keycode == Key.F2 || (review != null && toggle.Keycode == Key.Escape)))
        {
            if (review == null)
            {
                pressed = "";
                dragging = false;
                review = new CompositionReview();
                AddChild(review);
            }
            else
            {
                RemoveChild(review);
                review.QueueFree();
                review = null;
            }
            return;
        }
        if (review != null)
            return;
#endif
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            switch (key.Keycode)
            {
                case Key.Escape: Cancel(); break;
                case Key.F3: GetTree().ChangeSceneToFile("res://Scenes/TrialGame.tscn"); break;
                case Key.F1: Activate("help"); break;
                case Key.R: Activate("restart"); break;
                case Key.Space or Key.Enter: Activate(modal == "finish" ? "reset" : "execute"); break;
                case Key.Backspace: Activate("undo"); break;
                case >= Key.Key1 and <= Key.Key5:
                    Activate($"c/{(int)key.Keycode - (int)Key.Key1}");
                    break;
            }
            UpdatePointer();
            return;
        }
        if (input is not InputEventMouse mouse)
            return;
        pointer = GetGlobalTransformWithCanvas().AffineInverse() * mouse.Position;
        hover = Hit(pointer);
        if (hover != clicked)
        {
            clicked = "";
            if (suggestion != null)
                logOffset = 0;
        }
        if (input is InputEventMouseMotion)
        {
            if (pressed.StartsWith("c/") && pointer.DistanceTo(down) > 6 && !dragging)
            {
                SelectCard(pressed, true);
                dragging = card != null;
            }
        }
        if (input is InputEventMouseButton button)
        {
            if (button.Pressed && button.ButtonIndex == MouseButton.Right)
                Cancel();
            if (button.Pressed && button.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
                logOffset = Math.Max(0, logOffset + (button.ButtonIndex == MouseButton.WheelDown ? 1 : -1));
            if (button.ButtonIndex == MouseButton.Left && button.Pressed)
            {
                down = pointer;
                pressed = hover;
            }
            if (button.ButtonIndex == MouseButton.Left && !button.Pressed)
            {
                clicked = hover;
                if (dragging)
                {
                    dragging = false;
                    if (IsMapKey(hover))
                        Pick(hover);
                    else
                        ClearSelection();
                }
                else if (pressed == hover)
                    Activate(hover);
                pressed = "";
            }
        }
        UpdatePointer();
    }

    private static bool IsMapKey(string key) => key.StartsWith("e/") || key.StartsWith("p/");

    private string Hit(Vector2 at)
    {
        for (int i = zones.Count - 1; i >= 0; i--)
            if (zones[i].Area.HasPoint(at))
                return zones[i].Key;
        return "";
    }

    private void UpdatePointer()
    {
        suggestion = null;
        if (modal == "" && CanAppend && hover != clicked && Candidate(hover) is { } action)
            suggestion = Predict(action);
        Input.SetDefaultCursorShape(dragging ? Input.CursorShape.Drag :
            hover == "" ? Input.CursorShape.Arrow : Input.CursorShape.PointingHand);
        QueueRedraw();
    }

    private void ClearSelection()
    {
        mode = source = inspected = notice = "";
        card = null;
        suggestion = null;
        dragging = false;
        logOffset = 0;
    }

    private void Cancel()
    {
        pressed = "";
        if (modal == "finish")
            return;
        if (modal != "")
            modal = "";
        else if (mode == "" && inspected == "" && plan.Count > 0)
            Trim(plan.Count - 1);
        ClearSelection();
    }

    private void Activate(string key)
    {
        if (modal != "")
        {
            if (key == "reset" && modal is "restart" or "finish")
            {
                game = Cave.Create(Seed);
                state = game.Snapshot();
                last = null;
                modal = "";
                Trim(0);
            }
            else if (key == "close" || (key == "help" && modal == "help"))
                Cancel();
            return;
        }

        if (key.StartsWith("c/"))
            SelectCard(key, false);
        else if (key.StartsWith("a/"))
        {
            string tool = key[2..];
            bool same = mode == tool;
            ClearSelection();
            if (!CanAppend)
                notice = "队列已到结算节点，先执行或撤回。";
            else if (!same)
                mode = tool;
        }
        else if (key.StartsWith("q/"))
            Trim(int.Parse(key[2..]));
        else if (IsMapKey(key))
            Pick(key);
        else
        {
            switch (key)
            {
                case "undo": Trim(Math.Max(0, plan.Count - 1)); break;
                case "clear": Trim(0); break;
                case "execute": Commit(); break;
                case "wait": Append(new Wait()); break;
                case "end": Append(new EndTurn()); break;
                case "implant": Append(new Implant()); break;
                case "leave": Append(new Leave()); break;
                case "help":
                case "restart":
                    ClearSelection();
                    modal = key;
                    break;
                case "": ClearSelection(); break;
            }
        }
    }

    private static string? UsedCard(PlayerAction action) => action switch
    {
        Transfer tx => tx.CardId,
        Throw toss => toss.CardId,
        _ => null
    };

    private void SelectCard(string key, bool drag)
    {
        int index = int.Parse(key[2..]);
        if (index >= state.Hand.Count)
            return;
        var chosen = state.Hand[index];
        bool same = card == chosen;
        ClearSelection();
        if (!CanAppend || plan.Any(step => UsedCard(step) == chosen.InstanceId))
        {
            notice = "这张牌已入队，或队列已结束。可撤回后重选。";
            return;
        }
        if (same && !drag)
            return;
        card = chosen;
        mode = chosen.Effect switch
        {
            CardEffect.Transfer => "bridge",
            CardEffect.Absorb => "chill",
            _ => "lure"
        };
    }

    private string CellFor(string id) => id switch
    {
        "player" or "heart" => Room.Position,
        "predator" => Room.Predator!.Position,
        "soldier" => Room.Soldier!.Position,
        _ => state.Entities.FirstOrDefault(e => e.InstanceId == id)?.PositionId ?? id
    };

    private static string Container(string key) => key switch
    {
        "e/player" => "heart",
        "p/channel" => "ditch",
        _ when key.StartsWith("e/") => key[2..],
        _ => ""
    };

    private PlayerAction? Candidate(string key)
    {
        if (!IsMapKey(key))
            return key switch
            {
                "implant" => new Implant(), "wait" => new Wait(), "end" => new EndTurn(),
                "leave" => new Leave(), _ => null
            };
        var id = Container(key);
        string cell = CellFor(key[2..]);
        return mode switch
        {
            "" when key.StartsWith("p/") => new Move(cell),
            "move" => new Move(cell),
            "lure" when key != "e/body" => new Throw("body", cell, card!.InstanceId),
            "bridge" when source != "" => new Transfer(source, id, card!.InstanceId),
            "chill" => new Transfer(id, "heart", card!.InstanceId),
            "absorb" => new Transfer(id, "heart"),
            "release" => new Transfer("heart", id),
            "harvest" => new Harvest(id),
            "eat" => new Eat(id),
            "detach" => new Detach(id),
            _ => null
        };
    }

    private bool ValidSource(string id) => Projected.Any(entity => entity.Heat > 0 && entity.InstanceId == id)
        && Projected.Any(to => to.InstanceId != id && Valid(Predict(new Transfer(id, to.InstanceId, card!.InstanceId))));

    private void Pick(string key)
    {
        string id = Container(key);
        if (mode == "" && key.StartsWith("e/"))
        {
            ClearSelection();
            inspected = key[2..];
            return;
        }
        if (mode == "bridge" && source == "")
        {
            if (!ValidSource(id))
                notice = "先选有热量的邻近物体，例如钻机或水沟。";
            else
            {
                source = id;
                notice = "";
            }
            return;
        }
        if (mode == "lure" && key == "e/body")
        {
            notice = "已选甲虫尸体，再点击空石台或空闲冰面。";
            return;
        }
        if (Candidate(key) is { } step)
            Append(step);
    }

    // 候选目标高亮与悬停共用预览。世界或计划改变时清空，微粒重绘无需重复模拟。
    private PlanResult Predict(PlayerAction step)
    {
        if (!trials.TryGetValue(step, out var result))
            trials[step] = result = game.Preview([.. plan, step]);
        return result;
    }
    private static bool Valid(PlanResult? result) => result != null &&
        result.Stop is not (StopReason.InvalidTarget or StopReason.CardUnavailable or StopReason.InvalidPlan);

    private void Append(PlayerAction step)
    {
        if (!CanAppend)
        {
            notice = "队列已到结算节点，先执行或撤回。";
            return;
        }
        var result = Predict(step);
        if (!Valid(result))
        {
            notice = Problem(step, result);
            return;
        }
        plan.Add(step);
        trials.Clear();
        forecast = result;
        ClearSelection();
    }

    private void Trim(int count)
    {
        trials.Clear();
        plan.RemoveRange(count, plan.Count - count);
        forecast = count == 0 ? null : game.Preview(plan.ToArray());
        ClearSelection();
    }

    private void Commit()
    {
        if (plan.Count == 0)
        {
            notice = "先点地图上的地点名，或选择下方行动和手牌。";
            return;
        }
        last = game.Execute(plan.ToArray());
        state = game.Snapshot();
        Trim(0);
        GD.Print($"CAVE | {last.Stop} | tick={state.Tick} hp={state.HitPoints} ap={state.ActionPoints} " +
            $"heat={Entity("heart")!.Heat} hand={state.Hand.Count} at={Room.Position} freed={Room.Soldier!.Released} " +
            $"food={Entity("body")?.PositionId ?? "-"} predator={Room.Predator!.Position}");
        if (Confirmed)
            modal = "finish";
        else if (last.Stop == StopReason.NewThreat)
            notice = "出现新威胁，后续未开始的行动已暂停，请重新排队。";
        else if (last.Stop == StopReason.Interrupted)
            notice = "目标失效，已花费时间和行动点。未完成的牌已退回。";
    }

    private ThermalEntity? Entity(string id) => state.Entities.FirstOrDefault(e => e.InstanceId == id);
}
