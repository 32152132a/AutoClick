using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Media = System.Windows.Media;
using Point = System.Drawing.Point;

namespace AutoClick;

internal sealed class Mascot : IDisposable
{
    internal const int ContactMs = 300;
    internal static readonly TimeSpan MaximumLead = TimeSpan.FromSeconds(10);
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    readonly Window window;
    readonly MascotArt art = new();
    IntPtr handle;
    Point origin, target, position, returnStart;
    DateTime planned;
    long returnAt;
    TimeSpan outbound, inbound;
    CancellationToken cancellation;
    bool returning;
    bool disposed;

    internal event Action? Finished;

    internal Mascot(MascotRole role)
    {
        art.Role = role;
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

    internal void Approach(Point home, Point destination, DateTime due, CancellationToken token)
    {
        origin = home;
        target = destination;
        outbound = due - DateTime.Now;
        planned = due;
        cancellation = token;
        returning = false;
        window.Show();
        Frame();
        if (!disposed) timer.Start();
    }

    internal void Return(Point home, Point destination, CancellationToken token)
    {
        origin = home;
        target = destination;
        returnStart = destination;
        inbound = TravelTime(destination, home);
        returnAt = Environment.TickCount64;
        cancellation = token;
        returning = true;
        if (!window.IsVisible) window.Show();
        Frame();
        if (!disposed) timer.Start();
    }

    void Frame()
    {
        if (cancellation.IsCancellationRequested) { Finished?.Invoke(); return; }
        double progress;
        var click = false;
        if (returning)
        {
            var elapsed = Environment.TickCount64 - returnAt;
            if (elapsed > ContactMs + inbound.TotalMilliseconds) { Finished?.Invoke(); return; }
            click = elapsed < ContactMs;
            progress = Math.Clamp((elapsed - ContactMs) / inbound.TotalMilliseconds, 0, 1);
            position = Interpolate(returnStart, origin, progress);
        }
        else
        {
            progress = Math.Clamp(1 - (planned - DateTime.Now).TotalMilliseconds / Math.Max(1, outbound.TotalMilliseconds), 0, 1);
            position = Interpolate(origin, target, progress);
        }

        double scale = System.Windows.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;
        SetWindowPos(handle, IntPtr.Zero, position.X - (int)(48 * scale), position.Y - (int)(57 * scale), 0, 0, 0x15);
        art.Direction = (returning && !click ? origin.X - target.X : target.X - origin.X) < 0 ? -1 : 1;
        art.Phase = Environment.TickCount64 / 76d;
        art.Click = click;
        art.InvalidateVisual();
    }

    internal static TimeSpan TravelTime(Point from, Point to)
    {
        var x = (double)to.X - from.X;
        var y = (double)to.Y - from.Y;
        var pixels = Math.Sqrt(x * x + y * y);
        return TimeSpan.FromMilliseconds(Math.Clamp(pixels / .26, 850, MaximumLead.TotalMilliseconds));
    }

    static Point Interpolate(Point from, Point to, double t)
    {
        t = t * t * (3 - 2 * t);
        return new Point((int)Math.Round(from.X + (to.X - from.X) * t), (int)Math.Round(from.Y + (to.Y - from.Y) * t));
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        timer.Stop();
        window.Close();
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong(IntPtr window, int index, int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}




