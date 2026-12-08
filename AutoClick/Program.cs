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
        bool hoverSmoke = args.Contains("--hover-smoke");
        bool dragSmoke = args.Contains("--drag-smoke");
        bool demo = hoverSmoke || dragSmoke || args.Contains("--ui-smoke");
        using var mutex = new Mutex(true, "Local\\AutoClick.Desktop.SingleInstance", out var first);
        if (!first && !demo) { System.Windows.MessageBox.Show("点点助手已在运行，请从系统托盘打开。"); return; }
        try
        {
            var app = new App { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var config = demo ? DemoConfig() : Store.Load();
            var cursor = System.Windows.Forms.Cursor.Position;
            var area = System.Windows.Forms.Screen.FromPoint(cursor).WorkingArea;
            if (StarterTask.Seed(config, DateTime.Now, area) && !demo) Store.Save(config);
            var panel = new PanelWindow(config, demo);
            if (demo) CaptureSmoke(panel, config, hoverSmoke, dragSmoke);
            app.Run(panel);
        }
        catch (Exception ex)
        {
            if (!demo) System.Windows.MessageBox.Show(ex.Message, "点点助手启动失败");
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

    static void CaptureSmoke(PanelWindow panel, Config config, bool hoverSmoke, bool dragSmoke)
    {
        panel.ContentRendered += async (_, _) =>
        {
            try
            {
                CaptureVisual(panel, "ui-smoke.png");
                if (hoverSmoke) await CheckButtonHover(panel);
                await CheckPanelControls(panel);
                CheckStartErrorDialog(panel, config);
                await CheckPauseControls(panel, config);
                CheckRolePicker(panel, config);
                var preview = panel.PreviewMascot();
                if (panel.ActiveMascotCount != 3)
                    throw new InvalidOperationException("未同时派出三个独立角色");
                await preview;
                await Task.Delay(200);
                if (panel.ActiveMascotCount != 0)
                    throw new InvalidOperationException("试玩结束后仍有未返回的角色");
                if (dragSmoke) await CheckPanelDrag(panel);
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ui-smoke.txt"), "PASS: start time and interval, apply/cancel, rescheduling, task list, node error dialog, disabled node badge, pause, edit and resume, dialog, mascot selection and three independent flights" + (hoverSmoke ? "; pointer hover and disabled buttons" : "") + (dragSmoke ? "; pointer drag after animation" : ""));
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ui-error.txt"), ex.ToString()); Environment.ExitCode = 1; }
            finally { panel.Exit(); }
        };
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extraInfo);

    static async Task CheckPanelDrag(PanelWindow panel)
    {
        var original = System.Windows.Forms.Cursor.Position;
        var area = (FrameworkElement)panel.FindName("TaskDragArea");
        var start = area.PointToScreen(new System.Windows.Point(35, area.ActualHeight / 2));
        var from = new System.Drawing.Point((int)start.X, (int)start.Y);
        var to = new System.Drawing.Point(from.X - 50, from.Y - 35);
        var left = panel.Left;
        var wasTopmost = panel.Topmost;
        panel.Topmost = true;
        panel.Activate();
        try
        {
            System.Windows.Forms.Cursor.Position = from;
            await Task.Delay(120);
            if (!area.IsMouseOver)
                throw new InvalidOperationException($"任务标题无法接收拖动：目标 {from}，指针 {System.Windows.Forms.Cursor.Position}，窗口 {panel.IsActive}");
            await Task.Run(async () =>
            {
                mouse_event(2, 0, 0, 0, UIntPtr.Zero);
                try
                {
                    await Task.Delay(150);
                    System.Windows.Forms.Cursor.Position = to;
                    await Task.Delay(140);
                }
                finally { mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
            });
            if (panel.Left >= left - 10) throw new InvalidOperationException("试玩执行后无法拖动面板");
        }
        finally
        {
            panel.Topmost = wasTopmost;
            if (System.Windows.Forms.Cursor.Position == to || System.Windows.Forms.Cursor.Position == from)
                System.Windows.Forms.Cursor.Position = original;
        }
    }
    static async Task CheckButtonHover(PanelWindow panel)
    {
        var previous = System.Windows.Forms.Cursor.Position;
        System.Drawing.Point? lastTestPosition = null;
        var wasTopmost = panel.Topmost;
        panel.Topmost = true;
        panel.Activate();
        try
        {
            var close = (System.Windows.Controls.Button)panel.FindName("HideButton");
            if (close.ActualWidth != close.ActualHeight || close.ActualHeight != 30)
                throw new InvalidOperationException("托盘按钮未保持为正方形");

            foreach (var name in new[] { "HideButton", "TaskMore", "RunButton" })
            {
                var button = (System.Windows.Controls.Button)(name == "TaskMore"
                    ? FindSelectedTaskElement(panel, name)
                    : panel.FindName(name));
                var point = button.PointToScreen(new System.Windows.Point(5, button.ActualHeight / 2));
                var target = new System.Drawing.Point((int)Math.Round(point.X), (int)Math.Round(point.Y));
                lastTestPosition = target;
                System.Windows.Forms.Cursor.Position = target;
                await Task.Delay(110);
                var overlay = (System.Windows.Controls.Border)button.Template.FindName("Interaction", button);
                var surface = (System.Windows.Controls.Border)button.Template.FindName("Surface", button);
                var tint = (overlay.Background as SolidColorBrush)?.Color.A ?? 0;
                if (Math.Abs(overlay.ActualWidth - surface.ActualWidth) > 2 ||
                    Math.Abs(overlay.ActualHeight - surface.ActualHeight) > 2)
                    throw new InvalidOperationException($"{name} 悬停底色未覆盖按钮");
                if (button.IsEnabled && (!button.IsMouseOver || tint == 0) || !button.IsEnabled && tint != 0)
                    throw new InvalidOperationException($"{name} 悬停触发状态不正确");
                if (name == "HideButton")
                    CaptureVisual(panel, "ui-hover.png");
            }
        }
        finally
        {
            panel.Topmost = wasTopmost;
            if (lastTestPosition == System.Windows.Forms.Cursor.Position)
                System.Windows.Forms.Cursor.Position = previous;
        }
    }

    static void CheckStartErrorDialog(PanelWindow panel, Config config)
    {
        var jobs = (System.Windows.Controls.ListBox)panel.FindName("Jobs");
        jobs.SelectedIndex = 1;
        var node = config.Jobs[1].Nodes[1];
        var position = node.Region;
        var run = (System.Windows.Controls.Button)panel.FindName("RunButton");
        Exception? failure = null;
        try
        {
            node.Region = Rectangle.Empty;
            panel.Dispatcher.BeginInvoke(() =>
            {
                var dialog = panel.OwnedWindows.OfType<PanelDialog>().Single();
                try
                {
                    var message = (System.Windows.Controls.TextBlock)dialog.FindName("Message");
                    if (dialog.Title != "节点 2 · 位置未设置" || !message.Text.Contains($"计划执行：{node.Time:yyyy-MM-dd HH:mm:ss}") ||
                        !message.Text.Contains("执行位置：未框选"))
                        throw new InvalidOperationException("启动弹窗未显示节点编号、计划时间和实际值");
                    CaptureVisual(dialog, "ui-start-error.png");
                }
                catch (Exception ex) { failure = ex; }
                finally { dialog.Close(); }
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            run.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            if (failure != null || Equals(run.Tag, "Running"))
                throw new InvalidOperationException("启动失败未保持待启动状态", failure);
        }
        finally
        {
            node.Region = position;
            jobs.SelectedIndex = 0;
        }
    }

    static object FindSelectedTaskElement(PanelWindow panel, string name)
    {
        var jobs = (System.Windows.Controls.ListBox)panel.FindName("Jobs");
        jobs.UpdateLayout();
        var row = (System.Windows.Controls.ListBoxItem)jobs.ItemContainerGenerator.ContainerFromItem(jobs.SelectedItem);
        var content = (System.Windows.Controls.ContentPresenter)row.Template.FindName("TaskContent", row);
        return content.ContentTemplate.FindName(name, content);
    }

    static async Task CheckPauseControls(PanelWindow panel, Config config)
    {
        var jobs = (System.Windows.Controls.ListBox)panel.FindName("Jobs");
        jobs.SelectedIndex = 1;
        var run = (System.Windows.Controls.Button)panel.FindName("RunButton");
        var badge = (System.Windows.Controls.TextBlock)FindSelectedTaskElement(panel, "TaskBadge");
        var job = config.Jobs[1];
        var nodes = (System.Windows.Controls.StackPanel)panel.FindName("Nodes");
        void ButtonClick() => run.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

        try
        {
            ButtonClick();
            if (!Equals(run.Tag, "Running") || badge.Text != "运行中" || !panel.IsVisible || nodes.IsEnabled)
                throw new InvalidOperationException("启动后未显示暂停按钮和运行标签");
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            CaptureVisual(panel, "ui-running.png");

            ButtonClick();
            if (!Equals(run.Tag, "Paused") || badge.Text != "暂停中" || !nodes.IsEnabled || !Equals(run.Content, "继续 测试任务"))
                throw new InvalidOperationException("暂停标签或继续按钮不正确");
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            CaptureVisual(panel, "ui-paused.png");

            jobs.SelectedIndex = 0;
            if (Equals(run.Tag, "Paused")) throw new InvalidOperationException("暂停状态串到其他任务");
            jobs.SelectedIndex = 1;
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var card = (NodeCard)nodes.Children[0];
            var newTime = DateTime.Today.AddDays(2).AddHours(14).AddMinutes(18);
            void ClickEditor(string name) => ((System.Windows.Controls.Button)card.FindName(name))
                .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            ClickEditor("ScheduleButton");
            var popup = (System.Windows.Controls.Primitives.Popup)card.FindName("SchedulePopup");
            if (!popup.IsOpen) throw new InvalidOperationException("暂停时无法打开开始时间编辑器");
            ((System.Windows.Controls.Calendar)card.FindName("Date")).SelectedDate = newTime.Date;
            ((System.Windows.Controls.TextBox)card.FindName("Clock")).Text = newTime.ToString("HH:mm:ss");
            ClickEditor("ScheduleApplyButton");
            if (job.Nodes[0].Time != newTime || job.Nodes[1].Time != newTime || job.Nodes[2].Time != newTime
                || (job.Nodes[3].Time - newTime).TotalSeconds != 4)
                throw new InvalidOperationException("暂停改期没有保留后续间隔");
            ButtonClick();
            if (!Equals(run.Tag, "Running") || badge.Text != "运行中")
                throw new InvalidOperationException("改期后无法继续运行");
        }
        finally
        {
            // 测试任务在十分钟后执行。关停前禁用此副本，避免写入真实取消记录。
            foreach (var node in job.Nodes) node.Enabled = false;
            panel.EmergencyStop();
        }
        jobs.SelectedIndex = 0;
    }

    static void CheckRolePicker(PanelWindow panel, Config config)
    {
        Exception? failure = null;
        panel.Dispatcher.BeginInvoke(() =>
        {
            var picker = panel.OwnedWindows.OfType<MascotPicker>().Single();
            try
            {
                CaptureVisual(picker, "ui-roles.png");
                var choices = (System.Windows.Controls.Primitives.UniformGrid)picker.FindName("Choices");
                var buttons = choices.Children.OfType<System.Windows.Controls.Button>().ToArray();
                if (buttons.Length != 3 || buttons.Any(item => Equals(item.Tag, MascotRole.Cat)))
                    throw new InvalidOperationException("旧角色仍出现在列表中");
                var button = buttons.Single(item => Equals(item.Tag, MascotRole.WhaleGirl));
                button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            }
            catch (Exception ex) { failure = ex; picker.Close(); }
        }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        panel.ChooseMascot();
        if (failure != null || config.MascotRole != MascotRole.WhaleGirl)
            throw new InvalidOperationException("未应用选择的角色", failure);
    }

    static async Task CheckPanelControls(PanelWindow panel)
    {
        var cards = (System.Windows.Controls.StackPanel)panel.FindName("Nodes");
        var card = (NodeCard)cards.Children[0];
        var picker = (System.Windows.Controls.Primitives.Popup)card.FindName("SchedulePopup");
        var calendar = (System.Windows.Controls.Calendar)card.FindName("Date");
        var original = ((System.Windows.Controls.TextBlock)card.FindName("ScheduleLabel")).Text;
        void Click(string name) => ((System.Windows.Controls.Button)card.FindName(name))
            .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

        Click("ScheduleButton");
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        if (!picker.IsOpen || calendar.ActualHeight < 160)
            throw new InvalidOperationException("日期时间组件未正常显示");
        CaptureVisual((FrameworkElement)picker.Child, "ui-schedule.png");

        var editedDate = calendar.SelectedDate!.Value.AddDays(1);
        var clock = (System.Windows.Controls.TextBox)card.FindName("Clock");
        calendar.SelectedDate = editedDate;
        clock.Text = "10:15:30";
        if (!picker.IsOpen) throw new InvalidOperationException("选择日期时提前关闭弹层");
        Click("ScheduleCancelButton");
        if (picker.IsOpen || ((System.Windows.Controls.TextBlock)card.FindName("ScheduleLabel")).Text != original)
            throw new InvalidOperationException("取消时更新了日期时间");

        Click("ScheduleButton");
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        calendar.SelectedDate = editedDate;
        clock.Text = "25:00:00";
        Click("ScheduleApplyButton");
        if (!picker.IsOpen || ((System.Windows.Controls.TextBlock)card.FindName("ScheduleLabel")).Text != original)
            throw new InvalidOperationException("无效时间可保存");

        var hours = (System.Windows.Controls.ComboBox)card.FindName("Hours");
        hours.IsDropDownOpen = true;
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        if (!picker.IsOpen || !hours.IsDropDownOpen)
            throw new InvalidOperationException("时分秒下拉框未正常展开");
        hours.SelectedIndex = 10;
        hours.IsDropDownOpen = false;
        ((System.Windows.Controls.ComboBox)card.FindName("Minutes")).SelectedIndex = 15;
        ((System.Windows.Controls.ComboBox)card.FindName("Seconds")).SelectedIndex = 30;
        Click("ScheduleApplyButton");
        if (picker.IsOpen || ((System.Windows.Controls.TextBlock)card.FindName("ScheduleLabel")).Text != $"{editedDate:yyyy-MM-dd}  10:15:30")
            throw new InvalidOperationException("日期时间未一起保存");

        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        await CheckReschedule();
        var toggle = (System.Windows.Controls.CheckBox)((NodeCard)cards.Children[0]).FindName("EnabledBox");
        var disabled = (FrameworkElement)toggle.Template.FindName("DisabledBadge", toggle);
        var caption = (System.Windows.Controls.TextBlock)toggle.Template.FindName("Caption", toggle);
        toggle.IsChecked = false;
        toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        if (disabled.Visibility != Visibility.Visible || caption.TextDecorations?.Count > 0)
            throw new InvalidOperationException("停用节点未显示标签或标题仍有删除线");
        toggle.IsChecked = true;
        toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        if (disabled.Visibility != Visibility.Collapsed)
            throw new InvalidOperationException("启用节点后仍显示停用标签");
        var second = (NodeCard)cards.Children[1];
        var gapLabel = (System.Windows.Controls.TextBlock)second.FindName("ScheduleLabel");
        if (gapLabel.Text != "+ 3 秒") throw new InvalidOperationException("修改第一个节点时没有保留间隔");
        ((System.Windows.Controls.Button)second.FindName("ScheduleButton"))
            .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        var gapPopup = (System.Windows.Controls.Primitives.Popup)second.FindName("GapPopup");
        if (!gapPopup.IsOpen) throw new InvalidOperationException("第二个节点未打开间隔选择器");
        var gapInput = (System.Windows.Controls.TextBox)second.FindName("GapValue");
        var applyGap = (System.Windows.Controls.Button)second.FindName("GapApplyButton");
        gapInput.Text = "-1";
        applyGap.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        if (!gapPopup.IsOpen) throw new InvalidOperationException("负间隔被保存");
        gapInput.Text = "8";
        applyGap.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        if (gapPopup.IsOpen || gapLabel.Text != "+ 8 秒") throw new InvalidOperationException("间隔未保存");

        var jobs = (System.Windows.Controls.ListBox)panel.FindName("Jobs");
        if (jobs.Items.Count != 2 || jobs.SelectedIndex != 0)
            throw new InvalidOperationException("任务列表未保留当前任务及内置测试任务");
        var run = (System.Windows.Controls.Button)panel.FindName("RunButton");
        if (!Equals(run.Content, "启动 日常自动操作")) throw new InvalidOperationException("启动按钮未显示选中任务");
        jobs.SelectedIndex = 1;
        if (cards.Children.Count != 5 || cards.Children.OfType<NodeCard>().Count() != 5 || !Equals(run.Content, "启动 测试任务"))
            throw new InvalidOperationException("测试任务未显示五个普通节点卡片");
        for (var i = 1; i <= 2; i++)
        {
            var added = (NodeCard)cards.Children[i];
            if (((System.Windows.Controls.TextBlock)added.FindName("ScheduleLabel")).Text != "+ 0 秒")
                throw new InvalidOperationException("新增点击节点未显示 0 秒间隔");
        }
        var starter = (NodeCard)cards.Children[0];
        var starterPosition = (System.Windows.Controls.TextBlock)starter.FindName("Position");
        if (!starterPosition.Text.StartsWith("位置：(", StringComparison.Ordinal))
            throw new InvalidOperationException("初始化任务没有预填屏幕位置");
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        CaptureVisual(panel, "ui-starter.png");
        var more = (System.Windows.Controls.Button)FindSelectedTaskElement(panel, "TaskMore");
        var badge = (System.Windows.Controls.TextBlock)FindSelectedTaskElement(panel, "TaskBadge");
        var moreCenter = more.TranslatePoint(new System.Windows.Point(0, more.ActualHeight / 2), panel);
        var badgeCenter = badge.TranslatePoint(new System.Windows.Point(0, badge.ActualHeight / 2), panel);
        if (moreCenter.X <= badgeCenter.X || Math.Abs(moreCenter.Y - badgeCenter.Y) > 1 || badge.Text != "未启动")
            throw new InvalidOperationException("任务行右侧的状态和更多按钮不正确");
        jobs.SelectedIndex = 0;

        var dialog = new PanelDialog(panel, panel.Resources, "创建任务", name: "新任务");
        Exception? failure = null;
        dialog.ContentRendered += (_, _) =>
        {
            try
            {
                CaptureVisual(dialog, "ui-dialog.png");
                var editor = (System.Windows.Controls.TextBox)dialog.FindName("Editor");
                var confirm = (System.Windows.Controls.Button)dialog.FindName("ConfirmButton");
                editor.Text = " ";
                if (confirm.IsEnabled) throw new InvalidOperationException("空任务名可确认");
                editor.Text = "桌面任务";
                if (!confirm.IsEnabled) throw new InvalidOperationException("有效任务名无法确认");
                confirm.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            }
            catch (Exception ex) { failure = ex; dialog.Close(); }
        };
        if (dialog.ShowDialog() != true || failure != null || dialog.EnteredName != "桌面任务")
            throw new InvalidOperationException("任务弹窗验证失败", failure);
    }

    static async Task CheckReschedule()
    {
        var node = new Node { Time = DateTime.Now.AddDays(-1) };
        var job = new Job { Nodes = [node] };
        using var scheduler = new Scheduler(new Config { Jobs = [job] });
        try
        {
            if (scheduler.Start(job) || scheduler.IsRunning(job))
                throw new InvalidOperationException("只含过去日期的任务被错误启动");
            node.Time = DateTime.Now.AddDays(2);
            if (!scheduler.Start(job) || !scheduler.IsRunning(job))
                throw new InvalidOperationException("改期后的同一个任务无法再次启动");
            var before = scheduler.PlannedAt(job, node);
            if (!scheduler.Pause(job) || scheduler.IsRunning(job) || !scheduler.IsPaused(job))
                throw new InvalidOperationException("调度器未暂停指定任务");
            await Task.Delay(180);
            if (!scheduler.Resume(job) || !scheduler.IsRunning(job) || scheduler.IsPaused(job) ||
                scheduler.PlannedAt(job, node) < before.AddMilliseconds(140) || node.Time != before)
                throw new InvalidOperationException("暂停时间没有保留到继续运行");
            if (!scheduler.Pause(job)) throw new InvalidOperationException("无法再次暂停");
            node.Time = before.AddDays(2);
            scheduler.NoteTimingChange(job);
            if (scheduler.PlannedOnResume(job, node, DateTime.Now) != node.Time || !scheduler.Resume(job) ||
                scheduler.PlannedAt(job, node) != node.Time)
                throw new InvalidOperationException("编辑后的新时间被旧暂停偏移覆盖");
        }
        finally
        {
            // 隔离测试不生成真实执行记录。
            node.Enabled = false;
        }
    }

    static void CaptureVisual(FrameworkElement element, string name)
    {
        var image = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth), (int)Math.Ceiling(element.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        image.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(Path.Combine(AppContext.BaseDirectory, name));
        encoder.Save(stream);
    }
}






















