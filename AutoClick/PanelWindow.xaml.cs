using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Point = System.Drawing.Point;


namespace AutoClick;

public partial class PanelWindow : Window
{
    readonly Config config;

    readonly Scheduler scheduler;
    readonly MascotFleet mascot = new();
    readonly Forms.NotifyIcon tray;
    readonly bool demo;
    HwndSource? source;
    bool exiting, hotkey, picking;
    CancellationTokenSource? preview;

    bool pendingRender;
    Point home;

    Job? Current => (Jobs.SelectedItem as TaskOption)?.Job;


    internal PanelWindow(Config config, bool demo = false)
    {
        this.config = config;
        this.demo = demo;
        mascot.Role = Enum.IsDefined(config.MascotRole) ? config.MascotRole : MascotRole.Bug;
        scheduler = new(config);
        tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application, Text = "点点助手", Visible = !demo };
        InitializeComponent();
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("打开面板", null, (_, _) => Restore());
        menu.Items.Add("退出程序", null, (_, _) => Exit());
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => Restore();
        scheduler.Changed += RefreshState;
        scheduler.Approaching += (node, at, token) => Animate(() => mascot.Approach(node, Home(), token, at));
        scheduler.BeforeInput += HideIfCoveringTarget;
        scheduler.Finished += (node, token, success) => Animate(() => mascot.Return(node, Home(), token, success));
        SourceInitialized += (_, _) =>
        {
            source = (HwndSource)PresentationSource.FromVisual(this);
            source.AddHook(WindowMessage);
            hotkey = !demo && Native.RegisterHotKey(source.Handle, 1, 0x4003, 0x7B);
            if (!demo && !hotkey) tray.ShowBalloonTip(3000, "点点助手", "紧急停止快捷键不可用，请使用托盘菜单停止任务。", Forms.ToolTipIcon.Warning);
        };
        Loaded += (_, _) => DockAtCorner();
        Closing += (_, e) => { if (!exiting) { e.Cancel = true; Hide(); } };
        RefreshJobs();
    }

    void Animate(Action update)
    {
        if (exiting || picking || !SystemParameters.ClientAreaAnimation) return;
        try { update(); }
        catch (Exception ex) { System.Diagnostics.Trace.WriteLine(ex); }
    }

    void HideIfCoveringTarget(Node node)
    {
        if (!IsVisible) return;
        var bounds = new Rect(PointToScreen(new System.Windows.Point()),
            PointToScreen(new System.Windows.Point(ActualWidth, ActualHeight)));
        if (!bounds.Contains(new System.Windows.Point(node.X, node.Y))) return;
        Home();
        Hide();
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
    void DragHeader(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;
        e.Handled = true;
        DragMove();
        Home();
    }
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
        catch (Exception ex) { ShowNotice("保存失败", ex.Message); return false; }
    }
    void RefreshJobs(Job? select = null)
    {
        var options = config.Jobs.Select(job => new TaskOption(job)).ToArray();
        EmptyTaskMenu.Visibility = options.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Jobs.ItemsSource = options;
        Jobs.SelectedItem = options.FirstOrDefault(option => option.Job == select) ?? options.FirstOrDefault();
        Render();
    }

    void SelectTask(object sender, RoutedEventArgs e) => Render();

    bool HasRunningTask => config.Jobs.Any(scheduler.IsRunning);

    void RefreshState()
    {
        if (exiting) return;
        var count = config.Jobs.Count(scheduler.IsRunning);
        tray.Text = count == 0 ? "点点助手" : $"点点助手 · {count} 项任务运行中";
        if (Jobs.ItemsSource is IEnumerable<TaskOption> options)
            foreach (var option in options)
                option.Badge = scheduler.IsRunning(option.Job) ? "运行中" : scheduler.IsPaused(option.Job) ? "暂停中" : option.Job.Enabled ? "未启动" : "已禁用";

        var job = Current;
        var running = job != null && scheduler.IsRunning(job);
        var paused = job != null && scheduler.IsPaused(job);
        RunButton.Tag = running ? "Running" : paused ? "Paused" : null;
        RunButton.Content = job == null ? "启动任务" : $"{(running ? "暂停" : paused ? "继续" : "启动")} {job.Name}";
        RunButton.ToolTip = job?.Name;
        RunButton.IsEnabled = !picking && job != null;
        AddNodeButton.IsEnabled = !running && !picking;
        Nodes.IsEnabled = !running && !picking;
        TaskContext.Text = job == null ? "请选择任务" : $"所属任务：{job.Name}";
    }

    void Render()
    {
        Nodes.Children.Clear();
        var job = Current;
        if (job == null || job.Nodes.Count == 0)
        {
            Nodes.Children.Add(new TextBlock
            {
                Text = job == null ? "创建任务后即可添加节点。" : "添加节点，框选桌面上的操作位置。",
                Margin = new Thickness(4, 18, 4, 0),
                Foreground = System.Windows.Media.Brushes.DimGray
            });
        }
        else
        {
            var ordered = TaskTimeline.InOrder(job);
            for (var i = 0; i < ordered.Length; i++)
            {
                var index = i;
                var node = ordered[index];
                var card = new NodeCard(node, index == 0 ? null : ordered[index - 1], index + 1,
                    () => { Save(); RefreshState(); },
                    time =>
                    {
                        if (node.Time == time) return true;
                        if (!TaskTimeline.ShiftFollowing(ordered, index, time)) return false;
                        scheduler.NoteTimingChange(job);
                        Save();
                        ScheduleRender();
                        return true;
                    });
                card.DeleteRequested += () => { job.Nodes.Remove(node); Save(); Render(); };
                card.PickRequested += async () => { var region = await PickRegion(); if (region is { } bounds) { node.Region = bounds; Save(); card.RefreshPosition(); } };
                card.TestRequested += async () => await TestPosition(node);
                Nodes.Children.Add(card);
            }
        }
        RefreshState();
    }

    void ScheduleRender()
    {
        if (pendingRender) return;
        pendingRender = true;
        Dispatcher.BeginInvoke(() => { pendingRender = false; Render(); }, DispatcherPriority.Background);
    }

    sealed class TaskOption(Job job) : System.ComponentModel.INotifyPropertyChanged
    {
        public Job Job { get; } = job;
        public string Name => Job.Name;
        public string Badge
        {
            get;
            set
            {
                if (field == value) return;
                field = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Badge)));
            }
        } = "";
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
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
        var last = TaskTimeline.InOrder(job).LastOrDefault();
        var node = new Node { Region = region };
        if (last != null)
        {
            var delay = Math.Min(5L * TimeSpan.TicksPerSecond, DateTime.MaxValue.Ticks - last.Time.Ticks);
            node.Time = last.Time.AddTicks(delay);
        }
        job.Nodes.Add(node);
        Save();
        Render();
        if (Nodes.Children.Count > 0 && Nodes.Children[Nodes.Children.Count - 1] is FrameworkElement lastCard) lastCard.BringIntoView();
    }
    bool Editable(Job job)
    {
        if (!scheduler.IsRunning(job)) return true;
        ShowNotice("任务正在运行", "请先暂停当前任务，再编辑节点。"); return false;
    }

    async Task<System.Drawing.Rectangle?> PickRegion()
    {
        if (HasRunningTask || picking) { ShowNotice("任务正在运行", "请先停止运行中的任务。"); return null; }
        preview?.Cancel(); Home(); picking = true; mascot.HideAll(); Hide();
        try { await Task.Delay(180); return SelectionForm.Pick(); }
        finally { picking = false; if (!exiting) Restore(); }
    }
    async Task TestPosition(Node node)
    {

        if (picking) return;
        if (HasRunningTask) { ShowNotice("任务正在运行", "请先停止运行中的任务。"); return; }
        if (!node.IsOnScreen)
        {
            ShowNotice("请先框选位置", "这个节点还没有可点击的屏幕位置。");
            return;
        }

        preview?.Cancel();
        mascot.HideAll();
        var homePoint = Home();
        using var run = new CancellationTokenSource();
        preview = run;
        picking = true;
        Hide();
        try
        {
            await Task.Delay(160, run.Token);
            var travel = Mascot.TravelTime(homePoint, new Point(node.X, node.Y));
            var test = new Node { Region = node.Region, Action = node.Action, Time = DateTime.Now + travel };
            var animate = SystemParameters.ClientAreaAnimation;
            if (animate) mascot.Approach(test, homePoint, run.Token);
            await Task.Delay(animate ? travel : TimeSpan.FromMilliseconds(250), run.Token);
            run.Token.ThrowIfCancellationRequested();
            if (!test.IsOnScreen)
                throw new InvalidOperationException("屏幕位置已改变，请重新框选。");
            Native.Move(test.X, test.Y);
            run.Token.ThrowIfCancellationRequested();
            Native.Click(test.Action == ActionKind.右键点击);
            if (animate)
            {
                mascot.Return(test, homePoint, run.Token, true);
                await Task.Delay(travel + TimeSpan.FromMilliseconds(310), run.Token);
            }
        }
        catch (OperationCanceledException) when (run.IsCancellationRequested) { }
        catch (Exception ex) { if (!exiting) { Restore(); ShowNotice("测试位置", ex.Message); } }
        finally
        {
            if (preview == run) preview = null;
            mascot.HideAll();
            picking = false;
            if (!exiting) Restore();
        }
    }

    void ToggleTask(object sender, RoutedEventArgs e)
    {
        if (Current is not Job job || picking) return;
        if (scheduler.IsRunning(job))
        {
            scheduler.Pause(job);
            return;
        }
        if (scheduler.IsPaused(job))
        {
            if (TaskStartValidation.Check(job, DateTime.Now, scheduler) is { } resumeIssue)
            {
                ShowStartIssue(resumeIssue);
                return;
            }
            if (!Save()) return;
            if (!scheduler.Resume(job))
            {
                if (TaskStartValidation.Check(job, DateTime.Now, scheduler) is { } latestResumeIssue)
                    ShowStartIssue(latestResumeIssue);
                else
                    ShowNotice("无法继续", "请确认系统处于可用状态。");
            }
            return;
        }
        if (TaskStartValidation.Check(job, DateTime.Now) is { } issue)
        {
            ShowStartIssue(issue);
            return;
        }

        if (!Save()) return;
        preview?.Cancel();
        Home();
        if (!scheduler.Start(job))
        {
            if (TaskStartValidation.Check(job, DateTime.Now) is { } latestIssue)
                ShowStartIssue(latestIssue);
            else
                ShowNotice("暂时无法启动", "调度器暂不可用，请在系统恢复后重试。");
            return;
        }
    }

    void ShowStartIssue(StartIssue issue)
    {
        ShowNotice(issue.Title, issue.Message);
        if (issue.NodeNumber is int number && number <= Nodes.Children.Count &&
            Nodes.Children[number - 1] is FrameworkElement card)
            card.BringIntoView();
    }

    internal void EmergencyStop() { preview?.Cancel(); mascot.HideAll(); scheduler.StopAll(); }

    void OpenMenu(object sender, RoutedEventArgs e)
    {
        var anchor = (System.Windows.Controls.Button)sender;
        var menu = new System.Windows.Controls.ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, VerticalOffset = 4, Style = (Style)FindResource("PanelMenu") };
        void Add(string title, Action run)
        {
            var item = new System.Windows.Controls.MenuItem { Header = title, Style = (Style)FindResource("PanelMenuItem") };
            item.Click += (_, _) => run();
            menu.Items.Add(item);
        }
        if (anchor.DataContext is TaskOption option)
        {
            var job = option.Job;
            if (scheduler.IsRunning(job) || scheduler.IsPaused(job)) Add("结束当前任务", () => scheduler.Stop(job));
            Add("重命名", () => { if (!Editable(job)) return; var name = AskName("重命名", job.Name); if (name != null) { job.Name = name; Save(); RefreshJobs(job); } });
            Add(job.Enabled ? "禁用任务" : "启用任务", () => { if (Editable(job)) { job.Enabled = !job.Enabled; Save(); RefreshState(); } });
            Add("删除任务", () => {
                if (Editable(job) && new PanelDialog(this, Resources, "删除任务？", message: $"「{job.Name}」和它的全部节点将被删除。", destructiveAction: "删除").ShowDialog() == true)
                { scheduler.Stop(job); config.Jobs.Remove(job); Save(); RefreshJobs(); }
            });
            menu.Items.Add(new Separator());
        }
        Add("执行记录", ShowHistory);
        Add("截图目录", () => { using var dialog = new Forms.FolderBrowserDialog { InitialDirectory = config.ScreenshotDirectory }; if (dialog.ShowDialog() == Forms.DialogResult.OK) { config.ScreenshotDirectory = dialog.SelectedPath; Save(); } });
        Add($"切换角色 · {MascotArt.NameOf(mascot.Role)}", ChooseMascot);
        Add("试玩 3 个角色", async () => await PreviewMascot());
        Add("退出程序", Exit);
        menu.IsOpen = true;
    }

    internal void ChooseMascot()
    {
        if (HasRunningTask || picking)
        {
            ShowNotice("暂不能切换角色", "请先结束演示或停止运行中的任务。");
            return;
        }
        preview?.Cancel();
        mascot.HideAll();
        var picker = new MascotPicker(this, Resources, mascot.Role);
        if (picker.ShowDialog() != true || picker.SelectedRole == mascot.Role) return;
        var previous = config.MascotRole;
        config.MascotRole = picker.SelectedRole;
        if (Save())
            mascot.Role = picker.SelectedRole;
        else
            config.MascotRole = previous;
    }

    internal int ActiveMascotCount => mascot.ActiveCount;

    internal async Task PreviewMascot()
    {
        if (HasRunningTask || picking) return;
        preview?.Cancel();
        mascot.HideAll();
        using var run = new CancellationTokenSource();
        preview = run;
        var start = Home();
        var area = Forms.Screen.FromPoint(start).WorkingArea;
        var offsets = new[] { new Point(-155, -65), new Point(-260, -105), new Point(-350, -40) };
        var takeoff = DateTime.Now.AddMilliseconds(45);
        var trips = offsets.Select(offset =>
        {
            var target = new Point(Math.Clamp(start.X + offset.X, area.Left, area.Right - 1),
                                   Math.Clamp(start.Y + offset.Y, area.Top, area.Bottom - 1));
            var travel = Mascot.TravelTime(start, target);
            return (Node: new Node { Time = takeoff + travel, Region = new(target.X, target.Y, 0, 0) }, Travel: travel);
        }).ToArray();

        try
        {
            foreach (var trip in trips)
                mascot.Approach(trip.Node, start, run.Token, departNow: true);

            await Task.WhenAll(trips.Select(async trip =>
            {
                var remaining = trip.Node.Time - DateTime.Now;
                if (remaining > TimeSpan.Zero) await Task.Delay(remaining, run.Token);
                run.Token.ThrowIfCancellationRequested();
                mascot.Return(trip.Node, start, run.Token, true);
            }));
            await Task.Delay(trips.Max(trip => trip.Travel) + TimeSpan.FromMilliseconds(Mascot.ContactMs + 60), run.Token);
        }
        catch (OperationCanceledException) when (run.IsCancellationRequested) { }
        finally { if (preview == run) preview = null; }
    }

    string? AskName(string title, string value)
    {
        var dialog = new PanelDialog(this, Resources, title, name: value);
        return dialog.ShowDialog() == true ? dialog.EnteredName : null;
    }

    void ShowNotice(string title, string message) =>
        new PanelDialog(this, Resources, title, message: message).ShowDialog();

    void ShowHistory()
    {
        try { new HistoryWindow(Current?.Id, Resources) { Owner = this }.Show(); }
        catch (Exception ex) { ShowNotice("执行记录", ex.Message); }
    }
}























