using Godot;

namespace Neo.Game;

public abstract partial class PixelCanvas : Node2D
{
    protected static Color C(string hex) => new(hex);
    protected static readonly Color Ink = C("0a101b"), Panel = C("141f30"), Line = C("314256"),
        White = C("edf1e7"), Muted = C("a1b4c6"), Mint = C("69ebc5"), Red = C("ff8879"),
        Gold = C("ffbf68"), Blue = C("78dcff"), Green = C("bde98b"), Lilac = C("e2abef");
    protected readonly SystemFont font = new() { FontNames = ["Microsoft YaHei", "Noto Sans SC", "SimHei"], FontWeight = 500 };
    protected readonly SystemFont titleFont = new() { FontNames = ["Microsoft YaHei", "Noto Sans SC", "SimHei"], FontWeight = 700 };
    protected static Rect2 R(float x, float y, float w, float h) => new(x, y, w, h);
    protected void Fill(float x, float y, float w, float h, Color color) => DrawRect(R(x, y, w, h), color);
    protected void Box(Rect2 area, Color color, Color border)
    {
        DrawRect(area, color);
        DrawRect(area, border, false, 1);
    }

    protected void Text(string text, float x, float baseline, int size, Color color, float width = -1, bool bold = false)
    {
        DrawString(bold ? titleFont : font, new(x, baseline), text,
            width < 0 ? HorizontalAlignment.Left : HorizontalAlignment.Center, width, size, color);
    }
}
