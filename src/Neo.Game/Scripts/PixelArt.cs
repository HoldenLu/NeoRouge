using Godot;
using System;
using System.Collections.Generic;

namespace Neo.Game;

public partial class Main
{
    // 小型灰盒图案共用明暗色阶。以整像素坐标生成一次，界面放大时使用最近邻。
    private static readonly Dictionary<char, Color> Palette = new()
    {
        ['#'] = new("101323"), ['s'] = new("2a324b"), ['m'] = new("50617a"), ['l'] = new("90acbc"),
        ['w'] = new("ebf6e9"), ['b'] = new("24668a"), ['c'] = new("49c7de"), ['i'] = new("b6faff"),
        ['t'] = new("196761"), ['a'] = new("61f0c8"), ['g'] = new("b3df75"), ['f'] = new("598e54"),
        ['d'] = new("833e2b"), ['o'] = new("dc7734"), ['y'] = new("ffbf55"), ['h'] = new("ffed9c"),
        ['v'] = new("573460"), ['p'] = new("96659c"), ['u'] = new("d0a1d6"), ['r'] = new("ec5655"),
        ['k'] = new("ff9a83"), ['x'] = new("933449")
    };

    private readonly Dictionary<string, Texture2D> sprites = new();

    private void Make(string name, params string[] rows)
    {
        int width = 0;
        foreach (string row in rows)
            width = Math.Max(width, row.Length);
        var image = Image.CreateEmpty(width, rows.Length, false, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
            if (Palette.TryGetValue(rows[y][x], out var color))
                image.SetPixel(x, y, color);
        sprites.Add(name, ImageTexture.CreateFromImage(image));
    }

    private void Sprite(string name, float cx, float bottom, int scale = 3, bool flip = false)
    {
        var texture = sprites[name];
        var size = texture.GetSize() * scale;
        DrawTextureRect(texture, new Rect2(Mathf.Round(cx - size.X / 2), bottom - size.Y,
            flip ? -size.X : size.X, size.Y), false);
    }

    private void BuildSprites()
    {
        Make("player",
            "....#....#....", "...#a#..#a#...", "...#i####i#...", "...#wliwww#...",
            "..#wiiiiilw#..", "..#wl####ml#..", "..#wm#aa##l#..", "...#m####m#...",
            ".###twllwt###.", "#ata#taat#tat#", "..#lw#ai#wl#..", "..#mwlaalwm#..",
            "..#mwlttlmw#..", ".#mmwl##lmwm#.", ".#twl#ss#lwt#.", ".###m#..#m###.",
            "...##....##...");
        Make("drill",
            ".....##.........", "....#hh#..###...", "....#yo#.#yyd#..", "..###md###mm#...",
            ".#yyyyyyohhy#...", ".#hm##om###o#...", ".#yo##oyyyo##...", ".#oooody##o#....",
            ".#mdmm#mmm##....", "##llm#doyo#####.", "#smss#yoyhmssm#.", ".####m###s####..",
            "....#lmmm#......", ".....#wm#.......", ".....#ml#.......", "......##........");
        Make("body",
            "....##...#..##.....", "....#p#.#u#.#p#....", ".##..#v##p##v#..##.",
            "..#p##pppvppp##p#..", "..#vuuupvpuuupv#...", ".#vppppvvppppv##.#.",
            "#vpxvvv#vvvvpv#v#..", "#v#vxxv#vxxvv#rv#..", ".##vvvv#vvvv####...",
            "...#########.......");
        Make("predator",
            "...#............##....", "..#p#.....#...##p#....", "..#up####upu##up#.....",
            "...#upupuppuppp#...##.", "..#vuuuppuppppv##.#p#.", ".#vvvvpvpvvppppvp#vp#.",
            "#v#yh#vvyy#vvvvvv#p#..", "#vvrrvvvvvv#vvvpp##...", ".##w##w#w##v##vvv#....",
            "..#lv###l#vvp#vv#.....", ".##v#####p#v#v##v#....", "#vv#..#vv#v#..#pv#....",
            "#l#..#ll###...#ll#....");
        Make("soldier",
            "........#......", ".......#r#.....", "....######.....", "...#lmmmms#....",
            "...#msssss#....", "..#lrrrrr##....", "...#ssmms#.....", "...##llm###....",
            "..#lm#ss#lm#...", ".#msm#rm#ss#...", "##mmmmss#mm#...", "#lsss#ms#ss#...",
            "###ss##mm##....", "..##m#ss#m#....", "...#s#..#s#....", "..#mm#..#mm#...",
            "..####..####...");
        Make("chip",
            "..#..#..#..", ".#l##l##l#.", ".#mmmmmmm#.", "##sxxxxxsm#",
            "lm#rrkrr#ml", "##xrhhrxx##", "lm#rrrrr#ml", "##sxxxxxs##",
            ".#mmmmmmm#.", ".#l##l##l#.", "..#..#..#..");
        Make("bridge",
            "....o...........c....", "...oy.....yy....ic...", "...yh...hy......wi...",
            "..yhy..yy..h....cii..", ".oyhoy....yyy..ciwic.", ".oyyyo..yyyyyh.ciiic.",
            "..ooo.....yyy...ccc..", ".ddddd.....y...bbbbb.", "..h...h.......i...i..",
            ".......hyyyyyi.......", ".........oo..........");
        Make("chill",
            ".......c.c.......", "...c...cic...c...", "..ic....i....ci..", ".ccc.c..i..c.ccc.",
            "....iii.i.iii....", "....c.ciwic.c....", ".c.....iwi.....c.", "ciiiiiwwwwwiiiiic",
            ".c.....iwi.....c.", "....c.ciwic.c....", "....iii.i.iii....", ".ccc.c..i..c.ccc.",
            "..ic....i....ci..", "...c...cic...c...", ".......c.c.......");
        Make("lure",
            "....g.g..g.g......", "..g..........g....", ".g............gg..",
            ".............gggg.", "....##........g...", "...#gh###.........", "..#ggfggg#..##....",
            ".#gffggfgf##hg#...", ".#fhgffgffgff#....", "..#fgghfffgf#.....", ".#g#fffff###g#....",
            "#g..#####...#g#...", "....#...#.........");
        Make("life", ".rr..rr.", "rkkrrkrr", "rrrrrrrr", "xrrrrrrx", ".xrrrrx.", "..xrrx..", "...xx...");
        Make("fire", "....y...", "...hy...", "...yy.o.", "..yhyyo.", ".oyhhyo.", ".oyhyyo.", ".dooyod.", "..ddod..");
        Make("ap", "....a...", "...ia...", "..iaa...", ".iaaaaa.", "...aai..", "...ai...", "...a....");
        Make("clock", "..llll..", ".l....l.", "l..w...l", "l..w...l", "l...w..l", "l......l", ".l....l.", "..llll..");
        Make("gem", "...a...", "..aia..", ".aiwia.", "taaiaat", ".taaat.", "..tat..", "...t...");
        Make("organ", "..g...g.", "..fg.gf.", "...ggf..", ".ggfg...", "gf.fg.g.", "f..gggf.", "...f....");
        Make("mark", "a....a....a", "aa...a...aa", "aia.aaa.aia", ".aiaiaiaia.", "..aiaiaia..", "...aiaia...", "....aia....", ".....a.....");
    }
}
