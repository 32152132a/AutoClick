using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using App = System.Windows.Application;
using Rectangle = System.Drawing.Rectangle;

namespace AutoClick;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--self-test")) { SelfTest.Run(); return; }
        System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
        System.Windows.Forms.Application.EnableVisualStyles();
        bool demo = args.Contains("--ui-smoke");
        using var mutex = new Mutex(true, "Local\\AutoClick.Desktop.SingleInstance", out var first);
        if (!first && !demo) { System.Windows.MessageBox.Show("AutoClick 已在运行，请从系统托盘打开。"); return; }
        try
        {
            var app = new App { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var panel = new PanelWindow(demo ? DemoConfig() : Store.Load(), demo);
            if (demo) CaptureSmoke(panel);
            app.Run(panel);
        }
        catch (Exception ex)
        {
            if (!demo) System.Windows.MessageBox.Show(ex.Message, "AutoClick 启动失败");
            else { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ui-error.txt"), ex.ToString()); Environment.ExitCode = 1; }
        }
    }

    static Config DemoConfig() => new()
    {
        Jobs = [new Job { Name = "日常自动操作", Nodes = [
            new Node { Region = new Rectangle(480, 300, 80, 40), Time = DateTime.Today.AddHours(21) },
            new Node { Region = new Rectangle(810, 440, 80, 40), Time = DateTime.Today.AddHours(21).AddSeconds(3), Action = ActionKind.输入文字, Text = "开始工作" }
        ] }]
    };

    static void CaptureSmoke(PanelWindow panel)
    {
        panel.ContentRendered += async (_, _) =>
        {
            try
            {
                var image = new RenderTargetBitmap((int)panel.ActualWidth, (int)panel.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                image.Render(panel);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var stream = File.Create(Path.Combine(AppContext.BaseDirectory, "ui-smoke.png"));
                encoder.Save(stream);
                await panel.PreviewMascot();
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ui-smoke.txt"), "PASS: WPF panel and desktop mascot preview");
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ui-error.txt"), ex.ToString()); Environment.ExitCode = 1; }
            finally { panel.Exit(); }
        };
    }
}

