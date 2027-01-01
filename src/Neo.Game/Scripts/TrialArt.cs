using Godot;
using Neo.Core;
using System;

namespace Neo.Game;

public partial class TrialGame
{
    private static readonly Color Plum = C("251932"), Violet = C("42274a"), Rust = C("854252");
    private static readonly string[] Hero = [
        "      ######", "     #wWWWWW#", "    #mwWWWWWW#", "    #mwWWWWWW#",
        "    #smwwwwww#", "     #smwm##w#", "      #mm#W#", "       ####",
        "    ##rrrrrr##", "   #wwyyyyyyww#", "   #mwrrrrrrwm#", "  #mw#wwwwwm#wm#",
        "  #wm#mmWwmw#mw#", " #wm# #mymw# #mw#", " #yy# #mwmw# #yy#",
        " #sm##rryrrr##ms#", " ### #ryWyrm# ###", "     #rr#rrr#",
        "    #wm# #mw#", "    #wm# #mw#", "    #yy# #yy#", "   #rrr# #rrr#",
        "   ##### #####"
    ];
    private static readonly string[][] Beasts = [
        ["      ###  ###", "   ###ll####ll###", "  #lmmlllllllmmm#"," ##mmmmmllmmmmms##",
         "#l##mssmmmssmm##ll#", "#m##srrsssrrss##mm#", "#s# #ss###sss#  #s#",
         "## #m#w# #w#sm#  ##","  #m# w   w #sm#","  ##         ###"],
        ["#                 #","##    #     #    ##","#l##  ##   ##  ##l#","#mll###m###m###llm#",
         " #mmmmllmmmllmmmm#"," #msmmmrmrmrmmsms#","  #s##msssss##ss#","  ## #sw#ws#  #s#",
         "  #   #mmm#    ##","       #s#"],
        ["      ##   ##", "   ###ll###ll##", "  #wllmmlllmmll#"," #llmmssmmmssmml#",
         "#mmssllmmllmmmssm#","###mmmsssssssmm###"," #m##syy#yys##m#"," #ms#smmmmmss#ms#",
         "#llm##sssss##mml#","####         ####"],
        ["      #   #","   # #y# #y# #","  #y##mm#mm##y#","  #mmlwwlllmmm#",
         "   #mllmmmllm#"," ###msymsmysm###"," #m##sssssss##m#"," #ms#wywywyw#sm#",
         " #ly##mmmmm##yl#","#ym# #rrrrr# #my#","### #mm# #mm# ###","   ####   ####"],
        ["         ######","        #lyyyml#","       #mm###mm#","       #ym# #ly#"," #      ##  #my#  #",
         "#l##   #####mm# ##l#","#ml#  #lmllmml# #lm#","#my###mmmyymmmm###y#"," #mmmsrrssssrrsmmm#",
         "  ###msswsswssm###","   #lm#ww##ww#ml#","  #mm# #w  w# #mm#","  ###          ###"],
        ["   #     #     #","  #y#   #y#   #y#"," #my####lyl####ym#"," #mlmmlywwwylmmlm#",
         "  #mmmmmlylmmmmm#","  ##lmmmsysmmml##"," #yl#syysssyys#ly#","#mlm##smyyyms##mlm#",
         "#mm# #mmwwwmm# #mm#","#ys##mlllylllm##sy#","#mm##mmywwwymm##mm#","#lm# #mmywymm# #ml#",
         "#yy# #smmymms# #yy#","#mm# #llm#mll# #mm#","### #mmm# #mmm# ###","    ####   ####"]
    ];

    private void Stamp(string[] rows, float x, float y, int px, Color mid, Color light, bool flash = false)
    {
        for (int j = 0; j < rows.Length; j++)
            for (int i = 0; i < rows[j].Length; i++)
            {
                var p = rows[j][i];
                if (p == ' ') continue;
                Color color = p switch
                {
                    '#' => C("130f21"),
                    's' => mid.Darkened(.5f),
                    'l' => light,
                    'm' => mid,
                    'w' => C("dcd7e2"),
                    'W' => C("fff5db"),
                    'r' => Red.Darkened(.17f),
                    _ => Gold
                };
                Fill(x + i * px, y + j * px, px, px, flash && p != '#' ? White : color);
            }
    }

    private void CaveArt(int stage)
    {
        Color glow = stage switch { 2 => Mint, 3 => Red, 4 => Gold, _ => Blue };
        Fill(0, 0, 1280, 720, Ink);
        Fill(0, 0, 1280, 410, Plum);
        for (int i = 0; i < 160; i++)
        {
            float dist = Math.Abs(i - 93);
            int top = 12 + (int)(dist * .58f + Math.Sin(i * .48) * 2);
            if (top < 41) Fill(i * 8, top * 8, 8, (41 - top) * 8, glow.Darkened(.69f));
            if (top < 33) Fill(i * 8, top * 8 + 64, 8, (33 - top) * 8, glow.Darkened(.4f));
            int h = 6 + (int)(4 * Math.Sin(i * .65) + dist * .26f);
            Fill(i * 8, 0, 8, h * 8, Violet);
            Fill(i * 8, 0, 8, (int)(h * .7) * 8, C("181329"));
            int rock = (int)(dist * .18f + Math.Sin(i * .31) * 2 + 3);
            Fill(i * 8, 328 - rock * 8, 8, rock * 8, C("36213d"));
        }
        Fill(0, 328, 1280, 82, C("261c35"));
        for (int i = 0; i < 68; i++)
        {
            Fill(i * 179 % 1280, 328 + i * 37 % 19 * 4, 12 + i % 7 * 8, 4, i % 4 == 0 ? Rust : Violet);
            int y = 316 - (int)(clock * 8 + i * 53) % 240;
            Fill(i * 173 % 1280, y, 3, 3, glow.Darkened(i % 3 * .25f));
        }
        for (int i = 0; i < 12; i++)
        {
            int x = i < 6 ? 235 + i * 17 : 1160 + (i - 6) * 18, h = 15 + i * 19 % 67;
            Fill(x, 365 - h, 10, h, glow.Darkened(.55f));
            Fill(x, 359 - h, 6, h, glow.Darkened(.24f));
            Fill(x, 355 - h, 5, 10, glow);
        }
    }

    private static string[] Weapon(Shape shape) => shape switch
    {
        Shape.Spear => ["      w", "     wl", "    wll", "    ll", "   l", "  l", " l", "l"],
        Shape.Hammer => ["  wlllll", "  lmmmml", "  lmmmml", "  llllll", "    l", "   l", "  l", " l"],
        Shape.Axe => ["   w  l", "  wllll", "  llllm", "   l lm", "  l  ll", " l", "l"],
        Shape.Shield => ["  lll  ", "llwwwll", "lmmwmml", "lmmwmml", " lmwm l", "  lll", "   l"],
        _ => ["     ll", "    lwl", "   lwl", "l lwl", " lml", " yl l", "y"]
    };

    private void Portrait(Relic relic, int center, int bottom, int p, bool live)
    {
        float t = live && Busy ? MathF.Sin(MathF.PI * elapsed / duration) : 0;
        bool hit = live && beat?.Kind == EventKind.Damage;
        bool attack = live && beat?.Kind is EventKind.Strike or EventKind.Riposte;
        int x = center - p * 9 + (int)(t * (hit ? -10 : attack ? 20 : 0));
        int y = bottom - p * 23 + (int)(Math.Sin(clock * 3) * 3);
        Stamp(Hero, x, y, p, C("817f9d"), White, hit && t > .6f);
        if (relic == Relic.Ring)
        {
            if (live && View.Form != Shape.None)
                Stamp(Weapon(View.Form), x + 14 * p, y + 5 * p, 6, Rust, Gold);
            for (int i = 0; i < 6; i++)
            {
                float a = clock * 1.6f + i * 1.0472f;
                int ox = (int)(center + Math.Cos(a) * 86), oy = (int)(y + p * 14 + Math.Sin(a) * 28);
                Fill(ox - 7, oy, 16, 6, Gold.Darkened(.4f));
                Fill(ox - 3, oy - 4, 8, 6, live && View.Shards <= i ? Gold : White);
            }
        }
        if (relic == Relic.Cannon)
            foreach (int dx in new[] { 0, 14 })
                Stamp(["#####", "#lll#", "#mmm#", "#yry#", "#sss#", "#####"], x + dx * p, y + 12 * p, p, Rust, Gold);
        if (relic == Relic.Armor)
            Stamp(["##         ##", "#l#########l#", "#mlmmmlmmmlm#", " ##mmmymmm##", "  #slwwwls#", "   #mmymm#", "    #sss#"],
                x + 3 * p, y + 8 * p, p, C("553579"), Lilac);
    }
}
