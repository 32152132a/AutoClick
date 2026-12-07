using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Media = System.Windows.Media;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;

namespace AutoClick;

internal sealed class Mascot : IDisposable
{
    const int TravelMs = 1500;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    readonly Window window;
    readonly BugArt art = new();
    IntPtr handle;
    Guid nodeId;
    Point origin, target, position, returnStart;
    DateTime planned;
    long returnAt;
    CancellationToken cancellation;
    bool returning;
    bool disposed;

    public Mascot()
    {
        window = new Window
        {
            Width = 96, Height = 88, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = true, Background = Media.Brushes.Transparent, ShowActivated = false,
            Topmost = true, ShowInTaskbar = false, Content = art
        };
        window.SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(window).Handle;
            const int exStyle = -20;
            SetWindowLong(handle, exStyle, GetWindowLong(handle, exStyle) | 0x080000A0);
        };
        timer.Tick += (_, _) => Frame();
    }

    public void Approach(Node node, Point home, CancellationToken token)
    {
        if (disposed || cancellation == token && nodeId == node.Id && timer.IsEnabled) return;
        if (node.Time <= DateTime.Now && !window.IsVisible) return;
        origin = window.IsVisible ? position : home;
        target = new Point(node.X, node.Y);
        planned = node.Time;
        cancellation = token;
        nodeId = node.Id;
        returning = false;
        if (!window.IsVisible) window.Show();
        Frame();
        timer.Start();
    }

    public void Return(Node node, Point home, CancellationToken token, bool success)
    {
        if (disposed || !success || token.IsCancellationRequested)
        {
            Hide();
            return;
        }
        origin = home;
        target = new Point(node.X, node.Y);
        returnStart = target;
        returnAt = Environment.TickCount64;
        cancellation = token;
        nodeId = node.Id;
        returning = true;
        if (!window.IsVisible) window.Show();
        Frame();
        timer.Start();
    }

    void Frame()
    {
        if (cancellation.IsCancellationRequested) { Hide(); return; }
        double progress;
        var click = false;
        if (returning)
        {
            var elapsed = Environment.TickCount64 - returnAt;
            if (elapsed > 1550) { Hide(); return; }
            click = elapsed < 300;
            progress = Math.Clamp((elapsed - 300) / 1250d, 0, 1);
            position = Interpolate(returnStart, origin, progress);
        }
        else
        {
            progress = Math.Clamp(1 - (planned - DateTime.Now).TotalMilliseconds / TravelMs, 0, 1);
            position = Interpolate(origin, target, progress);
        }

        double scale = System.Windows.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;
        SetWindowPos(handle, IntPtr.Zero, position.X - (int)(48 * scale), position.Y - (int)(57 * scale), 0, 0, 0x15);
        art.Direction = (returning && !click ? origin.X - target.X : target.X - origin.X) < 0 ? -1 : 1;
        art.Phase = Environment.TickCount64 / 54d;
        art.Click = click;
        art.InvalidateVisual();
    }

    static Point Interpolate(Point from, Point to, double t)
    {
        t = t * t * (3 - 2 * t);
        return new Point((int)Math.Round(from.X + (to.X - from.X) * t), (int)Math.Round(from.Y + (to.Y - from.Y) * t));
    }

    public void Hide() { timer.Stop(); if (window.IsVisible) window.Hide(); }
    public void Dispose() { disposed = true; Hide(); window.Close(); }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong(IntPtr window, int index, int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}

internal sealed class BugArt : FrameworkElement
{
    public int Direction { get; set; } = 1;
    public double Phase { get; set; }
    public bool Click { get; set; }
    static readonly Media.Brush Ink = Brush(0x263C33), Mint = Brush(0xA8E7AB), Green = Brush(0x70BF88);
    static readonly Media.Brush Pale = Brush(0xD9F8C7), Pink = Brush(0xF29C9B);
    static readonly Media.Pen Outline = new(Ink, 2), Leg = new(Ink, 2.5);
    static readonly Media.Pen Ripple = new(Brush(0x4EBD85), 2);

    protected override void OnRender(Media.DrawingContext dc)
    {
        var bob = Click ? 3 : Math.Sin(Phase) * 2;
        if (Click) dc.DrawEllipse(null, Ripple, new(48, 57), 20, 13);
        dc.PushTransform(new Media.TranslateTransform(48, 33 + bob));
        dc.PushTransform(new Media.ScaleTransform(Direction, Click ? 1.08 : 1, 0, 0));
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
        dc.DrawEllipse(Ink, null, new(17, 0), 2, Click ? 1 : 3);
        dc.DrawEllipse(Ink, null, new(28, 0), 2, Click ? 1 : 3);
        dc.DrawEllipse(Pink, null, new(13, 6), 3, 1.6);
        dc.DrawEllipse(Pink, null, new(31, 6), 3, 1.6);
        dc.DrawArcSmile();
        dc.Pop(); dc.Pop();
    }

    static Media.Brush Brush(int rgb)
    {
        var brush = new Media.SolidColorBrush(Media.Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }
}

internal static class MascotDrawing
{
    public static void DrawArcSmile(this Media.DrawingContext context)
    {
        var smile = new Media.StreamGeometry();
        using (var path = smile.Open())
        {
            path.BeginFigure(new(19, 5), false, false);
            path.QuadraticBezierTo(new(23, 11), new(27, 5), true, false);
        }
        context.DrawGeometry(null, new Media.Pen(Media.Brushes.DarkSlateGray, 1.4), smile);
    }
}
