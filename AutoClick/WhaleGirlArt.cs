using System.Windows;
using System.Windows.Media;
using Pen = System.Windows.Media.Pen;
using MediaColor = System.Windows.Media.Color;

namespace AutoClick;

internal static class WhaleGirlArt
{
    static readonly SolidColorBrush Ink = Brush(0x293A66);
    static readonly SolidColorBrush Coat = Brush(0x69A7EC);
    static readonly SolidColorBrush Hood = Brush(0x4470B8);
    static readonly SolidColorBrush Hair = Brush(0xA9CBFF);
    static readonly SolidColorBrush Belly = Brush(0xE4F5FE);
    static readonly SolidColorBrush Skin = Brush(0xFFE8DD);
    static readonly SolidColorBrush Blush = Brush(0xF3A5AD);
    static readonly SolidColorBrush Clip = Brush(0xFFE195);
    static readonly SolidColorBrush Foam = Brush(0xDAF8FF);
    static readonly Pen Outline = MakePen(Ink, 1.8);
    static readonly Pen Bubble = MakePen(Brush(0x4B95CA), 1.4);

    static readonly Geometry Tail = Path("M -20,17 C -27,14 -31,10 -35,6 C -41,9 -46,7 -46,2 C -41,0 -37,0 -35,1 C -37,-3 -34,-7 -29,-8 C -27,-3 -29,1 -31,4 Q -26,9 -20,10 Z");
    static readonly Geometry Cape = Path("M -28,16 C -22,11 -9,4 5,4 Q 22,4 29,12 Q 34,18 25,23 Q 2,32 -23,25 Q -30,23 -28,16 Z");
    static readonly Geometry CapeBelly = Path("M -23,22 Q 3,22 25,16 Q 29,18 25,21 Q 2,29 -22,24 Z");
    static readonly Geometry Fin = Path("M -5,15 Q -1,20 8,22 Q 12,21 10,17 Q 7,14 4,13 Z");
    static readonly Geometry HoodShape = Path("M -9,0 C -15,-10 -9,-22 4,-26 Q 11,-31 25,-27 Q 39,-25 43,-14 Q 47,1 37,7 Q 32,10 26,10 L 1,13 Q -8,11 -9,0 Z");
    static readonly Geometry Locks = Path("M -4,-6 Q -4,-18 10,-19 Q 26,-24 36,-14 Q 39,-9 35,-6 Q 32,-10 27,-12 Q 26,-7 17,-6 Q 19,-10 18,-13 Q 12,-6 4,-5 Q 4,2 8,7 Q 0,12 -4,6 Q -6,0 -4,-6 Z");
    static readonly Geometry Mouth = Path("M 22,3 Q 25,6 28,3");
    static readonly Geometry Star = Path("M 9,-16 L 10,-13 L 13,-13 L 11,-11 L 12,-8 L 9,-10 L 6,-8 L 7,-11 L 5,-13 L 8,-13 Z");

    internal static void Draw(DrawingContext dc, double phase, bool click)
    {
        dc.PushTransform(new RotateTransform(Math.Sin(phase) * 13, -25, 13));
        dc.DrawGeometry(Coat, Outline, Tail);
        dc.Pop();
        dc.DrawGeometry(Coat, Outline, Cape);
        dc.DrawGeometry(Belly, null, CapeBelly);
        dc.PushTransform(new RotateTransform(Math.Sin(phase + .7) * 12, -2, 15));
        dc.DrawGeometry(Hood, Outline, Fin);
        dc.Pop();

        dc.DrawGeometry(Hood, Outline, HoodShape);
        dc.DrawEllipse(Belly, null, new(17, -2), 21, 15);
        dc.DrawEllipse(Skin, null, new(19, -1), 17.5, 12);
        dc.DrawGeometry(Hair, null, Locks);
        dc.DrawGeometry(Clip, null, Star);
        dc.DrawEllipse(Foam, null, new(15, -23), 4.5, 1.25);
        dc.DrawEllipse(Ink, null, new(18, -2), 1.9, click ? .85 : 2.6);
        dc.DrawEllipse(Ink, null, new(30, -2), 1.9, click ? .85 : 2.6);
        dc.DrawEllipse(Blush, null, new(13, 2), 2.6, 1.25);
        dc.DrawEllipse(Blush, null, new(34, 2), 2.6, 1.25);
        dc.DrawGeometry(null, Outline, Mouth);
        if (click)
        {
            dc.DrawEllipse(Foam, Bubble, new(41, -18), 4, 4);
            dc.DrawEllipse(Foam, Bubble, new(35, -27), 2.5, 2.5);
        }
    }

    static Geometry Path(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

    static SolidColorBrush Brush(int rgb)
    {
        var brush = new SolidColorBrush(MediaColor.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }

    static Pen MakePen(SolidColorBrush brush, double width)
    {
        var pen = new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        return pen;
    }
}

