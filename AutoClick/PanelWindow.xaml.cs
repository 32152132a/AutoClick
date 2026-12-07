using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Point = System.Drawing.Point;
using MessageBox = System.Windows.MessageBox;

namespace AutoClick;

public partial class PanelWindow : Window
{
    readonly Config config;
    readonly Scheduler scheduler;
    readonly Mascot mascot = new();
    readonly Forms.NotifyIcon tray;
    readonly bool demo;
    HwndSource? source;
    bool exiting, hotkey, picking;
    CancellationTokenSource? preview;
    bool pendingRender;
    Point home;

    Job? Current => Jobs.SelectedItem as Job;

    internal PanelWindow(Config config, bool demo = false)
    {
        this.config = config;
        this.demo = demo;
        scheduler = new(config);
        tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application, Text = "AutoClick", Visible = !demo };
        InitializeComponent();
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("打开面板", null, (_, _) => Restore());
        menu.Items.Add("停止所有任务", null, (_, _) => EmergencyStop());
        menu.Items.Add("退出程序", null, (_, _) => Exit());
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => Restore();
        scheduler.Changed += RefreshState;
        scheduler.Approaching += (node, token) => Animate(() => mascot.Approach(node, Home(), token));
        scheduler.Finished += (node, token, success) => Animate(() => mascot.Return(node, Home(), token, success));
        SourceInitialized += (_, _) =>
        {
            source = (HwndSource)PresentationSource.FromVisual(this);
            source.AddHook(WindowMessage);
            hotkey = !demo && Native.RegisterHotKey(source.Handle, 1, 0x4003, 0x7B);
            if (!demo && !hotkey) tray.ShowBalloonTip(3000, "AutoClick", "紧急停止快捷键不可用，请使用托盘菜单停止任务。", Forms.ToolTipIcon.Warning);
        };
        Loaded += (_, _) => DockAtCorner();
        Closing += (_, e) => { if (!exiting) { e.Cancel = true; Hide(); } };
        RefreshJobs();
    }

    void Animate(Action update)
    {
        if (exiting || picking || !SystemParameters.ClientAreaAnimation) return;
        try { update(); }
        catch (Exception ex) { mascot.Hide(); System.Diagnostics.Trace.WriteLine(ex); }
    }

    void DockAtCorner()
    {
        var area = Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        var fromDevice = source!.CompositionTarget!.TransformFromDevice;
        var corner = fromDevice.Transform(new System.Windows.Point(area.Right, area.Bottom));
        MaxHeight = Math.Max(280, area.Height / dpi.DpiScaleY - 24);
        Left = corner.X - Width - 10;
        Top = corner.Y - ActualHeight - 10;
    }

    Point Home()
    {
        if (IsVisible)
        {
            var point = PointToScreen(new System.Windows.Point(38, 36));
            home = new((int)point.X, (int)point.Y);
        }
        if (home.IsEmpty)
        {
            var bounds = Forms.Screen.PrimaryScreen!.WorkingArea;
            home = new(bounds.Right - 56, bounds.Bottom - 38);
        }
        return home;
    }

    void Restore() { Show(); Activate(); Home(); }
    void HidePanel(object sender, RoutedEventArgs e) { Home(); Hide(); }
    void DragHeader(object sender, System.Windows.Input.MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed) DragMove(); }
    IntPtr WindowMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == 0x312 && wParam == (IntPtr)1) { EmergencyStop(); handled = true; }
        return IntPtr.Zero;
    }
    internal void Exit()
    {
        if (exiting) return;
        exiting = true;
        preview?.Cancel();
        scheduler.Dispose();
        mascot.Dispose();
        if (hotkey) Native.UnregisterHotKey(source!.Handle, 1);
        tray.ContextMenuStrip?.Dispose();
        tray.Dispose();
        Close();
    }

    bool Save()
    {
        if (demo) return true;
        try { Store.Save(config); return true; }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "保存失败"); return false; }
    }
    void RefreshJobs(Job? select = null)
    {
        Jobs.ItemsSource = config.Jobs.ToArray();
        Jobs.SelectedItem = select ?? config.Jobs.FirstOrDefault();
        Render();
    }
    void SelectTask(object sender, RoutedEventArgs e) => Render();
    void RefreshState()
    {
        if (exiting) return;
        var count = config.Jobs.Count(scheduler.IsRunning);
        Status.Text = count == 0 ? "已就绪" : $"{count} 项运行中";
        tray.Text = "AutoClick · " + Status.Text;
        var running = Current is Job job && scheduler.IsRunning(job);
        RunButton.Tag = running ? "Running" : null;
        StopAllButton.IsEnabled = count > 0;
        RunButton.IsEnabled = running || Current is { Enabled: true } current && current.Nodes.Any(n => n.Enabled);
        Nodes.IsEnabled = !running;
    }

    void Render()
    {
        Nodes.Children.Clear();
        if (Current is not Job job || job.Nodes.Count == 0)
            Nodes.Children.Add(new TextBlock { Text = Current == null ? "创建任务后即可添加节点。" : "添加节点，框选桌面上的操作位置。", Margin = new Thickness(4, 18, 4, 0), Foreground = System.Windows.Media.Brushes.DimGray });
        else
        {
            int number = 0;
            foreach (var node in job.Nodes.OrderBy(n => n.Time).ThenBy(n => n.Order))
            {
                var card = new NodeCard(node, ++number, () => { Save(); RefreshState(); });
                card.ScheduleChanged += () =>
                {
                    if (pendingRender) return;
                    pendingRender = true;
                    Dispatcher.BeginInvoke(() => { pendingRender = false; Render(); }, DispatcherPriority.Background);
                };
                card.DeleteRequested += () => { job.Nodes.Remove(node); Save(); Render(); };
                card.PickRequested += async () => { var region = await PickRegion(); if (region is { } bounds) { node.Region = bounds; Save(); card.RefreshPosition(); } };
                card.TestRequested += async () => await TestPosition(node);
                Nodes.Children.Add(card);
            }
        }
        RefreshState();
    }

    void CreateTask(object sender, RoutedEventArgs e)
    {
        var name = AskName("创建任务", "新任务");
        if (name == null) return;
        var job = new Job { Name = name };
        config.Jobs.Add(job); Save(); RefreshJobs(job);
    }

    async void AddNode(object sender, RoutedEventArgs e)
    {
        if (Current == null) CreateTask(sender, e);
        if (Current is not Job job || !Editable(job)) return;
        if (await PickRegion() is not { } region) return;
        job.Nodes.Add(new Node { Region = region }); Save(); Render();
        if (Nodes.Children.Count > 0 && Nodes.Children[Nodes.Children.Count - 1] is FrameworkElement last) last.BringIntoView();
    }
    bool Editable(Job job)
    {
        if (!scheduler.IsRunning(job)) return true;
        MessageBox.Show(this, "请先停止当前任务。", "AutoClick"); return false;
    }

    async Task<System.Drawing.Rectangle?> PickRegion()
    {
        if (config.Jobs.Any(scheduler.IsRunning)) { MessageBox.Show(this, "请先停止运行中的任务。", "AutoClick"); return null; }
        preview?.Cancel(); Home(); picking = true; mascot.Hide(); Hide();
        try { await Task.Delay(180); return SelectionForm.Pick(); }
        finally { picking = false; if (!exiting) Restore(); }
    }
    async Task TestPosition(Node node)
    {
        if (config.Jobs.Any(scheduler.IsRunning)) { MessageBox.Show(this, "请先停止运行中的任务。", "AutoClick"); return; }
        preview?.Cancel(); Home(); picking = true; mascot.Hide(); Hide();
        try
        {
            await Task.Delay(180);
            if (exiting) return;
            Native.Move(node.X, node.Y);
            using var highlight = new HighlightForm(node.X, node.Y);
            highlight.Show(); await Task.Delay(1000);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "测试位置"); }
        finally { picking = false; if (!exiting) Restore(); }
    }

    void ToggleTask(object sender, RoutedEventArgs e)
    {
        if (Current is not Job job) return;
        if (scheduler.IsRunning(job)) scheduler.Stop(job);
        else if (Save())
        {
            preview?.Cancel(); Home(); scheduler.Start(job); Hide();
        }
    }

    void StopAll(object sender, RoutedEventArgs e) => EmergencyStop();
    void EmergencyStop() { preview?.Cancel(); mascot.Hide(); scheduler.StopAll(); }
    void OpenMenu(object sender, RoutedEventArgs e)
    {
        var menu = new System.Windows.Controls.ContextMenu { PlacementTarget = More };
        void Add(string title, Action run)
        {
            var item = new System.Windows.Controls.MenuItem { Header = title };
            item.Click += (_, _) => run();
            menu.Items.Add(item);
        }
        if (Current is Job job)
        {
            Add("重命名", () => { if (!Editable(job)) return; var name = AskName("重命名", job.Name); if (name != null) { job.Name = name; Save(); RefreshJobs(job); } });
            Add(job.Enabled ? "禁用任务" : "启用任务", () => { if (Editable(job)) { job.Enabled = !job.Enabled; Save(); RefreshState(); } });
            Add("删除任务", () => {
                if (Editable(job) && MessageBox.Show(this, "删除此任务和它的全部节点？", "确认删除", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                { config.Jobs.Remove(job); Save(); RefreshJobs(); }
            });
            menu.Items.Add(new Separator());
        }
        Add("执行记录", ShowHistory);
        Add("截图目录", () => { using var dialog = new Forms.FolderBrowserDialog { InitialDirectory = config.ScreenshotDirectory }; if (dialog.ShowDialog() == Forms.DialogResult.OK) { config.ScreenshotDirectory = dialog.SelectedPath; Save(); } });
        Add("试玩小虫动画", async () => await PreviewMascot());
        Add("退出程序", Exit);
        menu.IsOpen = true;
    }

    internal async Task PreviewMascot()
    {
        if (config.Jobs.Any(scheduler.IsRunning)) return;
        preview?.Cancel();
        using var run = new CancellationTokenSource();
        preview = run;
        var start = Home();
        var area = Forms.Screen.FromPoint(start).WorkingArea;
        var node = new Node { Time = DateTime.Now.AddMilliseconds(1500), Region = new(Math.Max(area.Left + 55, start.X - 245), Math.Max(area.Top + 65, start.Y - 145), 0, 0) };
        try
        {
            mascot.Approach(node, start, run.Token);
            await Task.Delay(1500, run.Token);
            mascot.Return(node, start, run.Token, true);
            await Task.Delay(1650, run.Token);
        }
        catch (OperationCanceledException) when (run.IsCancellationRequested) { }
        finally { if (preview == run) preview = null; }
    }

    string? AskName(string title, string value)
    {
        var editor = new System.Windows.Controls.TextBox { Text = value, Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(7) };
        var ok = new System.Windows.Controls.Button { Content = "确定", IsDefault = true, Padding = new Thickness(14, 6, 14, 6) };
        var content = new StackPanel { Margin = new Thickness(18) };
        content.Children.Add(editor); content.Children.Add(ok);
        var dialog = new Window { Owner = this, Title = title, Width = 290, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        ok.Click += (_, _) => { if (!string.IsNullOrWhiteSpace(editor.Text)) dialog.DialogResult = true; };
        dialog.Loaded += (_, _) => { editor.SelectAll(); editor.Focus(); };
        return dialog.ShowDialog() == true ? editor.Text.Trim() : null;
    }

    void ShowHistory()
    {
        try { new HistoryWindow(Current?.Id) { Owner = this }.Show(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "执行记录"); }
    }
}




