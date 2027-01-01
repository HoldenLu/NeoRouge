using Godot;
using Neo.Core;
using System;
using System.Linq;

namespace Neo.Game;

public partial class TrialGame
{
    private void Enemy(Opponent u, int center, int slot)
    {
        int x = center - 162, y = slot == 0 ? 67 : 87;
        var intent = u.Intent;
        long left = Math.Max(0, u.Due - View.Tick);
        bool acts = prediction?.Events.Any(e => e.SourceId == u.Id && e.Kind == EventKind.Damage) == true;
        bool hot = hover == u.Id || (aimed == u.Id);
        var tint = left <= 1 || acts ? Red : hot ? Gold : White;
        var rect = R(x, y, 324, 98);
        Box(rect, C("101224f0"), tint);
        string hit = intent.Hits > 1 ? $"{intent.Damage}×{intent.Hits}" : $"{intent.Damage}";
        Text(u.Type.Name, x + 12, y + 23, 17, White, bold: true);
        Text($"{intent.Name} {hit}" + (intent.Guard > 0 ? $" 盾+{intent.Guard}" : ""), x + 157, y + 23, 16, Red, 158, true);
        Fill(x + 13, y + 33, 175, 8, Line);
        Fill(x + 13, y + 33, 175f * u.Hp / u.Type.Life, 8, Red);
        Text($"{u.Hp}/{u.Type.Life}  盾{u.Guard}", x + 196, y + 44, 16, White);
        float cx = x + 26, cy = y + 72;
        DrawCircle(new(cx, cy), 12, tint, false, 2);
        DrawLine(new(cx, cy - 8), new(cx, cy), tint, 2);
        DrawLine(new(cx, cy), new(cx + 6, cy + 2), tint, 2);
        long spend = (prediction?.Tick ?? View.Tick) - View.Tick;
        for (int j = 0; j < left; j++)
        {
            float sx = cx + 21 + j * 19;
            bool used = j >= left - spend;
            Fill(sx, cy - 8, 16, 16, used ? Line : left <= 1 ? Red : Mint);
            if (used)
                for (int k = 0; k < 3; k++)
                    DrawLine(new(sx + k * 4, cy + 7), new(sx + k * 4 + 7, cy - 7), Gold, 2);
        }
        float number = cx + 25 + left * 19;
        Text(left.ToString(), number, cy + 7, 22, tint, bold: true);
        if (beat?.Kind == EventKind.Pulse)
        {
            float p = Math.Clamp(elapsed / duration, 0, 1);
            Text(left.ToString(), number - 4 * p, cy + 7 + 5 * p, (int)(22 + 13 * p),
                new Color(tint, 1 - p), bold: true);
        }
        if (left <= 1) Text(left == 0 ? "行动中" : "即将行动 !", x + 209, cy + 6, 17, Red, bold: true);
        else if (acts) Text("将出手", x + 252, cy + 6, 15, Red);
        int bottom = 354 + slot * 23;
        int px = View.Stage == 3 ? 13 : View.Stage == 4 ? 11 : 13;
        int id = u.Type.Sprite;
        var rows = Beasts[id];
        var mid = new[] { C("904692"), C("346691"), C("388477"), C("ae4541"), C("a45348"), C("884475") }[id];
        bool hurt = beat?.TargetId == u.Id && beat.Kind is EventKind.Strike or EventKind.Riposte;
        bool swing = beat?.SourceId == u.Id && beat.Kind == EventKind.Damage;
        float pulse = Busy ? MathF.Sin(elapsed / duration * MathF.PI) : 0;
        int dy = (int)(Math.Sin(clock * 3 + slot) * (id == 1 ? 10 : 3) + (swing ? 21 : hurt ? -14 : 0) * pulse);
        Fill(center - 106, bottom, 212, 8, Ink);
        Stamp(rows, center - 9 * px, bottom - rows.Length * px + dy - (id == 1 ? 32 : 0),
            px, mid, hot ? Gold : mid.Lightened(.46f), hurt && pulse > .5f);
        if (hot) Fill(center - 72, bottom + 9, 144, 4, Gold);
        if (intent.BreakAt > 0 || u.Lava > 0)
        {
            string label = intent.BreakAt > 0 ? $"破势 {u.Strain}/{intent.BreakAt}  " : "";
            if (u.Lava > 0) label += $"附岩 {u.Lava}";
            Box(R(center - 100, 372, 200, 31), Ink, Gold);
            Text(label, center - 100, 394, 16, Gold, 200, true);
        }
        if (prediction?.Battle?.Enemies.FirstOrDefault(n => n.Id == u.Id) is { } after && after.Hp < u.Hp)
        {
            string forecast = after.Hp == 0 ? "击倒" : $"生命 −{u.Hp - after.Hp}";
            if (after.Lava != u.Lava) forecast += $"  附岩 {after.Lava}";
            Box(R(center - 91, y + 101, 182, 29), Ink, Gold);
            Text(forecast, center - 91, y + 122, 16, Gold, 182, true);
        }
        if (beat?.TargetId == u.Id && beat.Kind is not EventKind.Started)
            Text(beat.Detail!, center - 135, 260 - elapsed * 74, 30, White, 270, true);
        zones.Add((u.Id, R(x, y, 324, 405 - y)));
    }

    private void Timeline()
    {
        Fill(0, 410, 1280, 99, C("131c2c"));
        if (Busy)
        {
            Text($"时间 {View.Tick}     {beat!.Detail}", 0, 471, 25, Gold, 1280, true);
            return;
        }
        if (planning)
        {
            Text("连出", 18, 439, 17, Gold);
            for (int i = 0; i < plan.Count; i++)
            {
                var item = plan[i];
                int target = Actual.Enemies.ToList().FindIndex(e => e.Id == item.TargetId);
                string label = $"{i + 1} {Card(item.CardId)!.Skill!.Name}" + (target >= 0 ? $"·{target + 1}" : "");
                var area = R(73 + i * 149, 414, 143, 34);
                Button($"remove/{i}", label, area, Gold);
            }
        }
        else
        {
            string hint = Focus is { Skill: { } s } c ? $"{s.Name}   {s.Effect}   " +
                (s.Targeted ? $"目标：{Actual.Enemies.FirstOrDefault(u => u.Id == aimed)?.Type.Name}" : "点牌即可发动")
                : "拖牌攻击敌人，或点牌再点目标。防御点一下即可。";
            Text(hint, 20, 438, 18, White);
        }
        if (notice != "" || prediction != null && Problem(prediction) != "")
        {
            Text(notice != "" ? notice : Problem(prediction!), 20, 482, 19, Red);
            return;
        }
        if (prediction is not { } r)
        {
            Text(planning ? "点队列项删除，重新选牌和目标。空格确认。" : "每段代表 1 时间 · 条纹表示将消耗的时间 · 同刻你先行动", 20, 481, 18, Muted);
            return;
        }
        string result = r.Uncertain ? "未知风险" : r.Stop == StopReason.NewThreat ? "新威胁 · 停队" :
            r.HitPoints == 0 ? "死亡 · 中断" : r.Stop == StopReason.Interrupted ? "目标失效 · 停队" :
            r.Stop == StopReason.RoomCompleted ? "胜利" : $"盾 {r.Battle!.Block}   体力 {r.ActionPoints}";
        Text($"+{r.Tick - Actual.Tick}t   生命 {r.HitPoints}   {result}", 18, 482, 17, r.HitPoints < Actual.Hp ? Red : Mint, bold: true);
        var steps = r.Events.Where(e => e.Kind is EventKind.Strike or EventKind.Guard or EventKind.Damage or EventKind.Broken
            or EventKind.Slain or EventKind.Riposte or EventKind.Interrupted)
            .Select(e =>
            {
                var unit = Actual.Enemies.FirstOrDefault(u => u.Id == (e.SourceId == "player" ? e.TargetId : e.SourceId));
                string? actor = e.Kind is EventKind.Damage or EventKind.Strike or EventKind.Riposte
                    ? unit?.Type.Name.Replace("精英 · ", "") : "";
                return $"{e.Tick - Actual.Tick}t {actor}{e.Detail}";
            }).ToArray();
        int start = Math.Min(scroll, Math.Max(0, steps.Length - 4));
        for (int i = start; i < Math.Min(start + 4, steps.Length); i++)
            Text(steps[i], 332 + (i - start) * 210, 481, 15, White);
        if (steps.Length > 4) Text($"滚轮 {start + 1}/{steps.Length}", 1177, 482, 15, Gold);
    }

    private void PaintCard(string key, Technique skill, Rect2 box, bool queued)
    {
        bool hot = hover == key || selected == key;
        var tint = skill.Block > 0 ? Blue : skill.Art == Art.Shot || skill.Art == Art.Ignite ? Red :
            skill.Art == Art.Release ? Lilac : Gold;
        if (hot) box.Position -= new Vector2(0, 6);
        float x = box.Position.X, y = box.Position.Y, w = box.Size.X;
        Box(box, queued ? Line : tint.Darkened(hot ? .74f : .85f), hot ? White : queued ? Muted : tint);
        zones.Add((key, box));
        Text($"{skill.EnergyCost} 体", x + 10, y + 24, 16, Mint, bold: true);
        Text($"{skill.TimeCost}t", x + w - 37, y + 24, 17, Gold, bold: true);
        if (skill.Shape != Shape.None) Text(FormName(skill.Shape), x, y + 24, 15, Muted, w);
        string[] icon = skill.Shape != Shape.None ? Weapon(skill.Shape) : skill.Block > 0 ? ["  lll  ", "llwwwll", "lmmwmm l", "lmmwmml", " lmwm l", "  lll  ", "   l"] :
            skill.Art == Art.Shot ? ["  lll", " lwwwl", " lmmml", " lmmml", " lyyyl", " lmmml", "lllllll"] :
            skill.Art is Art.Release or Art.Ignite ? ["   l", "  lm  l", " lmm ll", "lmllmlm", "lmwwlml", " llwll", "  lll"] :
            ["     ll", "    lwl", "   lwl", "l lwl", " lml", " yl l", "y"];
        Stamp(icon, (int)(x + w / 2 - 18), y + 35, 5, tint.Darkened(.5f), tint);
        Text(skill.Name, x, y + 96, 20, White, w, true);
        string stats = (skill.Power > 0 ? $"伤害 {skill.Power} " : "") + (skill.Block > 0 ? $"格挡 {skill.Block}" : "");
        Text(stats, x, y + 126, 17, tint, w, true);
        Text(queued ? "已入队 · 点此移除" : skill.Effect, x, y + 157, w < 175 ? 13 : 15, queued ? Gold : White, w);
    }
}
