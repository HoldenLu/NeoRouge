#if DEBUG
using Godot;
using Neo.Core;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Neo.Game;

// 通过真实视口向 _Input 投递鼠标事件。测试只读取快照，不直接调用核心来完成路线。
public partial class Main
{
    private async void RunChecks()
    {
        try
        {
            string output = ProjectSettings.GlobalizePath("res://../../.local/cave-check");
            Directory.CreateDirectory(output);
            async Task Frame()
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }

            async Task Shot(string name)
            {
                await Frame();
                using var image = GetViewport().GetTexture().GetImage();
                if (image.SavePng(Path.Combine(output, name + ".png")) != Error.Ok)
                    throw new IOException(name);
            }

            static void Check(bool ok, string step)
            {
                if (!ok)
                    throw new InvalidOperationException(step);
            }

            Vector2 Point(string key)
            {
                var box = zones.Last(z => z.Key == key).Area;
                var point = box.GetCenter();
                Check(Hit(point) == key, $"遮挡 {key} / {Hit(point)}");
                return GetGlobalTransformWithCanvas() * point;
            }

            void Mouse(Vector2 p, bool? push = null)
            {
                InputEventMouse ev = push == null
                    ? new InputEventMouseMotion()
                    : new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = push.Value };
                ev.Position = p;
                ev.GlobalPosition = p;
                GetViewport().PushInput(ev, true);
                ev.Dispose();
            }

            async Task Press(Key key)
            {
                using var ev = new InputEventKey { Keycode = key, Pressed = true };
                GetViewport().PushInput(ev, true);
                await Frame();
            }

            async Task Click(string key)
            {
                Vector2 point = Point(key);
                Mouse(point);
                Mouse(point, true);
                Mouse(point, false);
                await Frame();
            }

            async Task Drag(string key, string target, string? screenshot = null)
            {
                Vector2 start = Point(key), end = Point(target);
                Mouse(start, true);
                Mouse(start.Lerp(end, 0.55f));
                Mouse(end);
                await Frame();
                Check(dragging, "拖动未生效");
                if (screenshot != null)
                    await Shot(screenshot);
                Mouse(end, false);
                await Frame();
            }

            async Task Finish(string route)
            {
                await Click("execute");
                Check(Room.Complete && state.HitPoints > 0, route);
                await Shot(route);
                GD.Print($"ROUTE {route} | tick={state.Tick} hp={state.HitPoints} ap={state.ActionPoints} heat={Heat("heart")} " +
                    $"hand={state.Hand.Count} pile={state.DrawCount}/{state.DiscardCount} body={Entity("body")?.PositionId ?? "-"} " +
                    $"freed={Room.Soldier!.Released} predator={Room.Predator!.Position} satedUntil={Room.Predator.SatedUntil}");
                await Click("reset");
                Check(state.Tick == 0 && plan.Count == 0, "重新开始");
            }

            await Frame();
            Mouse(Vector2.Zero);
            await Shot("start");
            await Click("help");
            await Shot("help");
            await Click("close");
            await Click("p/bypass");
            await Click("p/exit");
            await Click("leave");
            Check(state.Tick == 0 && forecast?.Room?.Complete == true, "离开预览");
            await Shot("preview");
            await Press(Key.F2);
            Mouse(GetGlobalTransformWithCanvas() * new Vector2(1170, 242));
            await Press(Key.Space);
            Check(review?.Message.Contains("受伤 2 → 士兵停机") == true, "控制器独立预览");
            await Shot("composition");
            await Press(Key.Escape);
            Check(review == null && plan.Count == 3 && game.Snapshot().Tick == 0, "样机隔离");
            await Finish("bypass");
            await Drag("c/2", "p/alcove", "drag");
            await Click("p/bypass");
            await Click("p/exit");
            await Click("execute");
            Check(Room.Predator!.Position == "entrance" && Entity("body")!.PositionId == "alcove", "诱食");
            await Shot("lured");
            await Click("leave");
            await Finish("lure");
            await Drag("c/0", "e/drill");
            await Shot("bridge");
            await Click("e/controller");
            await Click("a/detach");
            await Click("e/controller");
            await Click("p/bypass");
            await Shot("rescue-plan");
            await Click("execute");
            Check(Room.Soldier!.Released, "剥离控制器");
            await Shot("rescued");
            await Click("p/exit");
            await Click("leave");
            await Finish("rescue");
            await Drag("c/1", "e/ditch");
            await Click("p/channel");
            await Click("p/exit");
            await Click("execute");
            Check(Entity("ditch")!.IsIceBridge && state.Tick == 35, "急冷过桥");
            await Shot("frozen");
            await Click("leave");
            await Finish("ice");
            await Click("e/body");
            Check(inspected == "body" && state.Tick == 0, "观察");
            await Press(Key.Escape);
            await Drag("c/2", "p/exit");
            Check(plan.Count == 0 && state.Hand.Count == 5, "无效落点");
            await Press(Key.Escape);
            await Click("a/absorb");
            await Click("e/ditch");
            await Click("a/release");
            await Click("e/body");
            await Click("a/eat");
            await Click("e/body");
            Check(plan.Count == 3 && state.Tick == 0, "常驻操作排队");
            await Click("undo");
            await Click("q/1");
            Check(plan.Count == 1 && forecast?.Tick == 10, "撤回与截断");
            await Click("clear");
            Check(plan.Count == 0 && forecast == null, "清空");
            await Click("a/absorb");
            await Click("e/ditch");
            await Click("a/release");
            await Click("e/body");
            await Click("a/eat");
            await Click("e/body");
            await Press(Key.Space);
            Check(last!.Events.Any(e => e.Kind == EventKind.Ate && e.SourceId == "player" && e.After == 10), "进食");
            await Click("restart");
            await Click("reset");
            await Press(Key.Key2);
            await Click("e/ditch");
            await Click("a/move");
            await Click("p/channel");
            await Click("execute");
            Check(Room.Position == "channel", "移动到冰面");
            await Shot("on-ice");
            await Click("a/release");
            await Click("e/ditch");
            await Click("execute");
            Check(Room.Position == "entrance", "解冻退回");
            await Click("restart");
            await Click("reset");
            await Click("a/harvest");
            await Click("e/body");
            await Click("implant");
            await Click("wait");
            await Click("execute");
            Check(Room.Organ?.Implanted == true, "移植");
            await Shot("organ");
            for (int i = 0; i < 15 && !Confirmed; i++)
            {
                await Click("end");
                await Click("execute");
            }
            Check(state.HitPoints == 0 && modal == "finish", "死亡");
            await Shot("death");
            await Press(Key.Space);
            Check(state.Tick == 0 && state.HitPoints == 10, "死亡后重开");
            GD.Print("CAVE_CHECK_PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }
}
#endif
