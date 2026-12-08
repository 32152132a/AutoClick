using System.Windows;
using Media = System.Windows.Media;

namespace AutoClick;

internal sealed class MascotArt : FrameworkElement
{
    public MascotRole Role { get; set; }
    public int Direction { get; set; } = 1;
    public double Phase { get; set; }
    public bool Click { get; set; }

    static readonly Media.Brush Ink = Brush(0x263C33), Mint = Brush(0xA8E7AB), Green = Brush(0x70BF88);
    static readonly Media.Brush Pale = Brush(0xD9F8C7), Pink = Brush(0xF29C9B);
    static readonly Media.Brush Sky = Brush(0xB4DDF5), Screen = Brush(0x335474), Glow = Brush(0xB9F7EA);
    static readonly Media.Pen Outline = Pen(Ink, 2), Leg = Pen(Ink, 2.5), Ripple = Pen(Brush(0x4EBD85), 2);
    static readonly Media.Geometry Smile = Media.Geometry.Parse("M 19,5 Q 23,11 27,5");

    internal static string NameOf(MascotRole role) => role switch
    {
        MascotRole.Robot => "小机器人",
        MascotRole.WhaleGirl => "鲸鱼娘",
        _ => "小虫"
    };

    protected override void OnRender(Media.DrawingContext dc)
    {
        var bob = Click ? 3 : Math.Sin(Phase) * 2;
        if (Click) dc.DrawEllipse(null, Ripple, new(48, 57), 20, 13);
        dc.PushTransform(new Media.TranslateTransform(48, 33 + bob));
        dc.PushTransform(new Media.ScaleTransform(Direction, Click ? 1.08 : 1, 0, 0));
        switch (Role)
        {
            case MascotRole.Robot: DrawRobot(dc); break;
            case MascotRole.WhaleGirl: WhaleGirlArt.Draw(dc, Phase, Click); break;
            default: DrawBug(dc); break;
        }
        dc.Pop();
        dc.Pop();
    }

    void DrawBug(Media.DrawingContext dc)
    {
        for (var i = 0; i < 5; i++)
        {
            var x = -28 + i * 10;
            var step = Math.Sin(Phase + i * 1.5);
            dc.DrawLine(Leg, new(x, 10), new(x + step * 5, 20 - Math.Max(0, step * 4)));
        }
        for (var i = 0; i < 4; i++)
            dc.DrawEllipse(i % 2 == 0 ? Green : Mint, Outline, new(-29 + i * 11, 4 + Math.Sin(Phase + i) * 2), 11, 11);
        dc.DrawLine(Outline, new(15, -11), new(9, -23));
        dc.DrawLine(Outline, new(25, -11), new(32, -22));
        dc.DrawEllipse(Mint, Outline, new(9, -23), 3, 3);
        dc.DrawEllipse(Mint, Outline, new(32, -22), 3, 3);
        dc.DrawEllipse(Mint, Outline, new(20, 0), 18, 16);
        dc.DrawEllipse(Pale, null, new(15, -8), 7, 3);
        DrawFace(dc, Ink);
    }

    void DrawRobot(Media.DrawingContext dc)
    {
        for (var i = 0; i < 2; i++)
        {
            var x = -20 + i * 21;
            var offset = Math.Sin(Phase + i * Math.PI);
            dc.DrawRoundedRectangle(Screen, Outline, new Rect(x + offset * 4, 12, 11, 9), 3, 3);
        }

        dc.DrawRoundedRectangle(Sky, Outline, new Rect(-26, 1, 31, 13), 5, 5);
        dc.DrawRoundedRectangle(Glow, Outline, new Rect(-20, 5, 9, 5), 2, 2);
        dc.DrawLine(Outline, new(20, -14), new(20, -23));
        dc.DrawEllipse(Glow, Outline, new(20, -24), 3, 3);
        dc.DrawRoundedRectangle(Sky, Outline, new Rect(2, -16, 36, 31), 8, 8);
        dc.DrawRoundedRectangle(Screen, null, new Rect(7, -10, 26, 18), 5, 5);
        dc.DrawEllipse(Glow, null, new(15, -1), 2, Click ? 1 : 3);
        dc.DrawEllipse(Glow, null, new(25, -1), 2, Click ? 1 : 3);
    }

    void DrawFace(Media.DrawingContext dc, Media.Brush eyes)
    {
        dc.DrawEllipse(eyes, null, new(17, 0), 2, Click ? 1 : 3);
        dc.DrawEllipse(eyes, null, new(28, 0), 2, Click ? 1 : 3);
        dc.DrawEllipse(Pink, null, new(13, 6), 3, 1.6);
        dc.DrawEllipse(Pink, null, new(31, 6), 3, 1.6);
        dc.DrawGeometry(null, Outline, Smile);
    }

    static Media.Brush Brush(int rgb)
    {
        var brush = new Media.SolidColorBrush(Media.Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }

    static Media.Pen Pen(Media.Brush brush, double width)
    {
        var pen = new Media.Pen(brush, width);
        pen.StartLineCap = pen.EndLineCap = Media.PenLineCap.Round;
        pen.Freeze();
        return pen;
    }
}


