#if DEBUG
using Godot;
using Neo.Core;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static Neo.Core.PlayerAction;

namespace Neo.Game;

public partial class TrialGame
{
    private async void CheckTrial()
    {
        try
        {
            string dir = ProjectSettings.GlobalizePath("res://../../.local/trial-check");
            Directory.CreateDirectory(dir);
            async Task Frame()
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }
            async Task Photo(string file)
            {
                await Frame();
                using var img = GetViewport().GetTexture().GetImage();
                if (img.SavePng(Path.Combine(dir, file + ".png")) != Error.Ok)
                    throw new IOException(file);
            }
            static void Require(bool ok, string step)
            {
                if (!ok) throw new InvalidOperationException(step);
            }
            void Send(string id, bool? down = null)
            {
                var pt = zones.Last(z => z.Key == id).Box.GetCenter();
                Require(Hit(pt) == id, "遮挡 " + id);
                using InputEventMouse input = down == null ? new InputEventMouseMotion() :
                    new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down.Value };
                input.Position = GetGlobalTransformWithCanvas() * pt;
                GetViewport().PushInput(input, true);
            }
            async Task Settle()
            {
                while (Busy) await Frame();
                await Frame();
            }
            async Task Click(string id)
            {
                Send(id);
                Send(id, true);
                Send(id, false);
                await Settle();
            }
            async Task Cast(Play play)
            {
                if (!Card(play.CardId)!.Skill!.Targeted) { await Click(play.CardId); return; }
                Send(play.CardId, true);
                Send(play.TargetId);
                Send(play.TargetId, false);
                await Settle();
            }

            await Frame();
            await Photo("select");
            await Click("pick/0");
            await Click("mode");
            var first = state.Hand.First(c => c.Skill!.Targeted);
            var aim = new Play(first.InstanceId, Actual.Enemies[0].Id);
            await Cast(aim);
            Require(plan.Count == 1 && Actual.Tick == 0, "连出入队");
            await Click("undo");
            Require(plan.Count == 0, "撤回");
            await Cast(aim);
            await Photo("plan");
            var nextCard = state.Hand.First(c => c.Skill!.TimeCost == 3);
            Send(nextCard.InstanceId);
            await Photo("forecast");
            Require(prediction!.Events.Any(e => e.Kind == EventKind.Damage), "同刻插入攻击");
            var second = new Play(nextCard.InstanceId, Actual.Enemies[0].Id);
            await Cast(second);
            Require(plan.Count == 2, "两步连出");
            await Click("remove/0");
            Require(plan.Count == 1 && plan[0] == second, "修改队列");
            await Click("undo");
            await Cast(aim);
            await Cast(second);
            var expected = run!.Preview(aim, second);
            showBeats = true;
            Send("go", true);
            Send("go", false);
            while (Busy && beat!.Kind != EventKind.Pulse) await Frame();
            await Photo("pulse");
            while (Busy && beat?.Kind != EventKind.Damage) await Frame();
            Require(beat?.Kind == EventKind.Damage, "攻击回放");
            await Photo("damage");
            showBeats = false;
            await Settle();
            Require(Actual.Tick == expected.Tick && Actual.Energy == expected.ActionPoints && Actual.Hp == expected.HitPoints, "执行预览");
            for (int i = 0; i < 60 && Active; i++) await Click("end");
            Require(Actual.Hp == 0, "死亡");
            await Photo("death");
            await Click("retry");
            Require(Actual.Hp == Trial.Life && Actual.Tick == 0, "重试");
            await Click("menu");

            foreach (var relic in Enum.GetValues<Relic>())
            {
                await Click($"pick/{(int)relic}");
                Require(Actual.Relic == relic, "圣器选择");
                await Photo(relic.ToString());
                int turns = 0, last = 0;
                for (int step = 0; step < 240; step++)
                {
                    if (!Active)
                    {
                        GD.Print($"TRIAL {relic} stage={Actual.Stage} hp={Actual.Hp} time={Actual.Tick} turns={turns} cards={Actual.DeckSize}");
                        if (Actual.Stage == Trial.Stages || Actual.Hp == 0) break;
                        await Click("inspect");
                        Require(inspecting && state.Entities.Count > 0, "战后观察");
                        await Photo("reward");
                        await Click("inspect");
                        await Click(relic == Relic.Armor && Actual.Stage == 1 ? "reward/-1" : "reward/0");
                        continue;
                    }
                    if (Actual.Stage != last)
                    {
                        last = Actual.Stage;
                        await Photo($"stage-{last}");
                    }

                    // 只从公开预览里选本步伤害大、能留住生命的动作。通过鼠标出牌。
                    Play? choice = null;
                    float best = 0;
                    foreach (var c in state.Hand)
                        foreach (var u in Actual.Enemies.Where(u => u.Hp > 0))
                        {
                            var action = new Play(c.InstanceId, u.Id);
                            var r = run!.Preview(action);
                            if (r.CompletedSteps != 1) continue;
                            var next = r.Battle!;
                            int loss = Actual.Enemies.Sum(e => e.Hp) - next.Enemies.Sum(e => e.Hp);
                            float score = loss + (next.Hp - Actual.Hp) * .6f +
                                (next.Block - Actual.Block) * .31f + (next.Left + next.Right - Actual.Left - Actual.Right) * .55f
                                + (next.Shards - Actual.Shards) * .55f - c.TimeCost * .1f;
                            if (score > best) { best = score; choice = action; }
                        }
                    if (choice == null) { await Click("end"); turns++; }
                    else
                    {
                        var before = state;
                        await Cast(choice);
                        Require(before != state, "出牌失败 " + choice);
                    }
                }
                Require(Actual.Stage == Trial.Stages && Actual.Hp > 0 && !Active, "未通关 " + relic);
                await Photo("win");
                await Click("menu");
            }
            GD.Print("TRIAL_CHECK_PASS");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }
}
#endif
