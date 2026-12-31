using Godot;
using Neo.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Neo.Game;

public partial class Main
{
    private record struct Ledge(string Id, int X, int Y, int Width);
    private static readonly Ledge[] Ledges = [
        new("alcove", 78, 266, 122), new("entrance", 291, 242, 244),
        new("channel", 560, 160, 208), new("bypass", 560, 353, 274), new("exit", 825, 240, 184)
    ];
    private Texture2D backdrop = null!;
    private double elapsed;
    private int beat;

    public override void _Process(double delta)
    {
        elapsed += delta;
        if ((int)(elapsed * 6) == beat)
            return;
        beat = (int)(elapsed * 6);
        QueueRedraw();
    }

    // 一次生成远景。图层只使用画面坐标，散光与微粒完全独立于局内随机流。
    private void BuildCave()
    {
        const int width = 470, height = 173;
        var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        var random = new Random(42);
        Color shadow = C("101424"), light = C("316273");
        for (int x = 0; x < width; x++)
        {
            float column = (float)(0.11 * Math.Sin(x * 0.08) + 0.09 * Math.Sin(x * 0.22));
            for (int y = 0; y < height; y++)
            {
                float dx = (x - 259 + y * 0.31f) / 258;
                float dy = (y - 82f) / 129;
                float glow = Math.Max(0, 1 - dx * dx - dy * dy);
                float ray = (float)Math.Sin((x + y * 0.33) / 6);
                float t = glow * (0.82f + column + 0.05f * ray) + (float)random.NextDouble() * 0.035f;
                image.SetPixel(x, y, shadow.Lerp(light, Mathf.Floor(t * 22) / 22));
            }
        }

        void Block(int x, int y, int w, int h, Color color)
        {
            Rect2I clipped = new Rect2I(x, y, w, h).Intersection(new Rect2I(0, 0, width, height));
            if (clipped.HasArea())
                image.FillRect(clipped, color);
        }

        // 遥远的岩柱、矿架和失去照明的建筑。
        for (int i = 0; i < 48; i++)
        {
            int x = random.Next(width), w = random.Next(4, 18), y = random.Next(58, 149);
            Color rock = i < 24 ? C("20394b") : C("182b3e");
            Block(x, y, w, height - y, rock);
            Block(x + 2, y - random.Next(1, 8), w / 2, 14, rock);
            Block(x, y, 1, 28, rock.Lightened(0.06f));
            for (int j = 0; j < 3; j++)
                Block(x + 2, y + j * 6 + 3, 2, 2, random.Next(4) == 0 ? C("74977b") : C("101e30"));
        }
        for (int layer = 0; layer < 3; layer++)
        {
            Color rock = C(new[] { "182a3c", "111e30", "0b1321" }[layer]);
            for (int x = 0; x < width; x += random.Next(3, 14))
            {
                int edge = Math.Abs(x - width / 2) / 10;
                int w = random.Next(4, 20);
                int depth = random.Next(5, 28) + edge - layer * 10;
                for (int j = 0; j < w; j++)
                {
                    Block(x + j, 0, 1, Math.Max(1, depth - Math.Abs(j - w / 2) * 3), rock);
                    Block(x + j, height - Math.Max(1, depth + 15 - Math.Abs(j - w / 2) * 4), 1, 72, rock);
                }
                if (x % 3 == 0 && depth > 4)
                    Block(x, 0, 1, depth + random.Next(7, 31), rock);
            }
        }
        for (int i = 0; i < 100; i++)
            Block(random.Next(width), random.Next(30, 160), 1, 1, i % 3 == 0 ? C("63989d") : C("375867"));
        backdrop = ImageTexture.CreateFromImage(image);
    }

    private void DrawCavern()
    {
        DrawTextureRect(backdrop, R(0, 62, 940, 346), false);
        for (int i = 0; i < 34; i++)
        {
            int x = (i * 223 + beat / 4) % 932;
            int y = 86 + (i * 131 + 294 - beat % 294) % 294;
            Fill(x, y, 3, 3, i % 4 == 0 ? C("f3be65") : C("69b4ae"));
        }
        Trail(116, 255, 193, 232, false);
        Trail(364, 229, 492, 149, true);
        Trail(630, 149, 768, 229, true);
        Trail(366, 237, 451, 343, false);
        Trail(677, 343, 772, 233, false);

        foreach (var ledge in Ledges)
            Platform(ledge);

        Box(R(18, 77, 203, 32), C("0d1a27ef"), C("345258"));
        Sprite("gem", 36, 100, 2);
        Text("抵达出口，离开洞穴", 53, 99, 16, White);
        if (mode == "bridge" && source != "")
        {
            var start = zones.FirstOrDefault(z => z.Key == "e/" + (source == "heart" ? "player" : source));
            if (start.Key != null)
                DrawDashedLine(start.Area.GetCenter(), pointer, Gold, 3, 8);
        }
    }

    private void Trail(int x, int y, int endX, int endY, bool water)
    {
        bool closed = water && !Entity("ditch")!.IsIceBridge;
        var color = closed ? C("487386") : water ? Blue : C("8cacaa");
        var start = new Vector2(x, y);
        var end = new Vector2(endX, endY);
        DrawLine(start, end, C("101a28"), 7);
        DrawDashedLine(start, end, color, 3, 8);
    }

    private void Platform(Ledge ledge)
    {
        var (id, x, y, width) = ledge;
        bool current = Room.Position == id;
        bool planned = NextPosition != Room.Position && id == NextPosition;
        bool ice = id == "channel" && Entity("ditch")!.IsIceBridge;
        string key = "p/" + id;
        bool hot = hover == key;
        bool valid = IsTarget(key);
        int left = x - width / 2;
        Color rim = current || planned || valid ? Mint : id == "exit" ? Gold : C("637689");
        var rand = new Random(x);
        Zone(key, R(left, y - 43, width, 87));
        for (int px = left; px < x + width / 2; px += 12)
        {
            int length = rand.Next(1, 6) * 6;
            Fill(px, y, 12, length + 11, C("0a101d"));
            Fill(px, y + 2, 10, length, rand.Next(2) == 0 ? C("1c263a") : C("25324a"));
            Fill(px, y + 5, 4, length / 2, C("34455a"));
            if (rand.Next(7) == 0)
                Fill(px, y + 14, 3, rand.Next(9, 30), C("26645c"));
        }
        Fill(left - 3, y - 3, width + 6, 10, C("0c1423"));
        Fill(left, y, width, 4, rim);
        for (int i = 0; i < 22; i++)
        {
            int px = left + rand.Next(width - 12);
            Fill(px, y + 4, 10, 3, C("43536a"));
            if (i % 4 == 0)
                Fill(px, y - 4, 6, 4, C("617078"));
        }
        if (id == "channel")
        {
            Fill(left + 4, y - 17, width - 8, 22, ice ? C("85ddef") : C("18528a"));
            Fill(left + 4, y - 19, width - 8, 4, ice ? C("e4ffff") : C("53c9ec"));
            for (int i = 0; i < 16; i++)
                Fill(left + 7 + (i * 37 + (ice ? 0 : beat * 2)) % (width - 33), y - 15 + (i % 4) * 4,
                    rand.Next(8, 20), 3, ice ? C("ddffff") : C("3798c6"));
            bool occupied = current || Room.Predator?.Position == id || Entity("body")?.PositionId == id;
            UnitTag("ditch", x, y - (occupied ? 19 : 53), $"水沟 {Heat("ditch")}", Blue, 104, occupied ? 25 : 40);
        }
        if (id == "exit")
            Gate(x + 46, y);
        if (id == "alcove" && Entity("body")?.PositionId != id)
        {
            DrawDashedLine(new(x - 26, y - 9), new(x + 26, y - 9), valid ? Mint : C("657782"), 2, 6);
            Text("＋", x - 20, y - 17, 26, valid ? Mint : Muted, 40);
        }

        var actors = new List<string>();
        if (id == "entrance")
            actors.Add("drill");
        if (current)
            actors.Add("player");
        if (Entity("body")?.PositionId == id)
            actors.Add("body");
        if (Room.Soldier!.Position == id)
        {
            actors.Add("soldier");
            actors.Add("controller");
        }
        if (Room.Predator!.Position == id)
            actors.Add("predator");

        int center = id == "exit" ? x - 36 : x;
        int spacing = Math.Min(88, (width - (id == "exit" ? 55 : 0)) / Math.Max(1, actors.Count));
        for (int i = 0; i < actors.Count; i++)
        {
            int cx = center + (2 * i - actors.Count + 1) * spacing / 2;
            DrawActor(actors[i], cx, id == "channel" ? y - 20 : y, spacing, id == "channel");
        }

        string label = id == "channel" ? ice ? "冰路" : "水沟" : NameOf(id);
        if (current)
            label = "所在 · " + label;
        if (planned)
            label = "前往 · " + label;
        int w = current || planned ? 118 : 88;
        var plate = R(x - w / 2, y + 11, w, 30);
        Box(plate, hot || valid ? C("214043") : C("101926"), hot ? White : rim);
        Text(label, plate.Position.X, y + 32, 16, hot ? White : current || valid || planned ? Mint :
            id == "exit" ? Gold : White, w);
        Zone(key, plate);
    }

    private void Gate(int x, int y)
    {
        Fill(x - 30, y - 66, 60, 66, Ink);
        Fill(x - 24, y - 72, 48, 6, Ink);
        Fill(x - 18, y - 59, 36, 59, C("814924"));
        Fill(x - 13, y - 48, 26, 48, C("ec9a43"));
        Fill(x - 10, y - 35, 20, 35, C("ffda7c"));
        for (int i = 0; i < 4; i++)
        {
            Fill(x - 28, y - 16 * (i + 1), 10, 13, C("606677"));
            Fill(x + 18, y - 16 * (i + 1), 10, 13, C("606677"));
            Fill(x - 16, y - 4 * i - 4, 32, 2, C("fff3bd"));
        }
        Fill(x - 20, y - 69, 40, 7, C("b98e58"));
        for (int i = 0; i < 4; i++)
            Fill(x - 9 + i * 4, y - 38 + i * 4, 5, 5, White);
        for (int i = 0; i < 4; i++)
            Fill(x - 9 + i * 4, y - 14 - i * 4, 5, 5, White);
        Zone("p/exit", R(x - 30, y - 72, 60, 72));
    }

    private void DrawActor(string id, int x, int y, int spacing, bool onWater)
    {
        string sprite = id switch { "controller" => "chip", _ => id };
        int scale = spacing < 60 || onWater ? 2 : 3;
        int height = sprites[sprite].GetHeight() * scale;
        bool hoverUnit = hover == "e/" + id;
        var hue = id switch
        {
            "player" => Mint, "drill" => Gold,
            "predator" => Room.Predator!.SatedUntil > state.Tick ? Green : Red,
            "controller" or "soldier" => Room.Soldier!.Online ? Red : Mint,
            _ => Lilac
        };
        if (id == "controller")
            y -= 10;
        if (id == "drill")
            for (int j = 0; j < 4; j++)
                Fill(x - 25 + (beat + 3 * j) % 13, y - 4 - (beat * 3 + j * 8) % 32, 3, 3, Gold);
        int shadow = Math.Min(28, spacing / 2);
        Fill(x - shadow, y - 4, shadow * 2, 5, C("060b15"));
        Sprite(sprite, x, y - 2, scale);
        string label = id switch
        {
            "player" => "源生者",
            "body" => Entity("body")!.Cooking switch
            {
                CookingStage.Cooked => "熟食", CookingStage.Charred => "焦炭", _ => "甲虫"
            } + " " + Heat(id),
            "soldier" => Room.Soldier!.Released ? "已解放" : Room.Soldier.Online ? "傀儡士兵" : "已停机",
            "predator" => Room.Predator!.SatedUntil > state.Tick ? "已饱足" : "捕食者",
            "controller" => "控制器 " + Heat(id),
            _ => "钻机 " + Heat(id)
        };
        int width = Math.Min(spacing - 2, 94);
        if (width < 68)
            label = id switch { "player" => "你", "body" => "甲虫", "predator" => "捕食者", "controller" => "控制器", _ => NameOf(id) };
        UnitTag(id, x, y - height - 33, label, hue, width, height + 33);
        if (hoverUnit || source == Container("e/" + id))
            Fill(x - 15, y + 1, 30, 3, Gold);
    }

    private void UnitTag(string id, int x, int y, string title, Color color, int width, int height)
    {
        string key = "e/" + id;
        bool chosen = (source.Length > 0 && Container(key) == source) || inspected == id;
        bool valid = IsTarget(key);
        bool hot = hover == key;
        var area = R(x - width / 2, y, width, 25);
        Zone(key, R(area.Position.X, y, width, height));
        var edge = chosen ? Gold : hot ? White : valid ? Mint : color.Darkened(0.53f);
        Box(area, valid || chosen ? C("174340") : C("101824"), edge);
        Text(title, area.Position.X, y + 18, 14, hot || valid ? White : color, width);
        if (valid || chosen)
            DrawRect(R(area.Position.X, y, width, height), edge, false, 2);
    }

    private bool IsTarget(string key)
    {
        if (mode == "" || !CanAppend)
            return false;
        if (mode == "bridge" && source == "")
            return ValidSource(Container(key));
        if ((mode is "lure" or "move") != key.StartsWith("p/") && !(mode == "chill" && key == "p/channel"))
            return false;
        return Candidate(key) is { } action && Valid(Predict(action));
    }
}
