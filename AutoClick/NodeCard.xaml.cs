using System.Globalization;
using System.Windows;
using System.Windows.Input;
using UserControl = System.Windows.Controls.UserControl;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace AutoClick;

public partial class NodeCard : UserControl
{
    readonly Node node;
    readonly Node? previous;
    readonly Func<DateTime, bool> applyTime;
    readonly Action save;
    bool ready, syncingTime;
    internal event Action? DeleteRequested, PickRequested, TestRequested;

    internal NodeCard(Node node, Node? previous, int number, Action save, Func<DateTime, bool> applyTime)
    {
        this.node = node;
        this.previous = previous;
        this.applyTime = applyTime;
        this.save = save;
        InitializeComponent();
        EnabledBox.Content = number; EnabledBox.Tag = $"节点 {number}";
        EnabledBox.IsChecked = node.Enabled;
        RefreshScheduleLabel();
        Kind.ItemsSource = Enum.GetValues<ActionKind>();
        Kind.SelectedItem = node.Action;
        Input.Text = node.Text;
        UpdateTextVisibility();
        RefreshPosition();
        ready = true;
    }

    internal void RefreshPosition()
    {
        Position.Text = node.HasPosition ? $"位置：({node.X}, {node.Y})" : "尚未设置位置";
        PickButton.Content = node.HasPosition ? "重选" : "框选";
    }
    void UpdateTextVisibility() => TextFrame.Visibility = node.Action == ActionKind.输入文字 ? Visibility.Visible : Visibility.Collapsed;

    void RefreshScheduleLabel()
    {
        ScheduleHeading.Text = previous == null ? "开始时间" : "与上一节点间隔";
        DateIcon.Visibility = previous == null ? Visibility.Visible : Visibility.Collapsed;
        GapIcon.Visibility = previous == null ? Visibility.Collapsed : Visibility.Visible;
        ScheduleLabel.Text = previous == null
            ? node.Time.ToString("yyyy-MM-dd  HH:mm:ss")
            : $"+ {TaskTimeline.GapSeconds(previous, node)} 秒";
        ScheduleButton.ToolTip = $"计划执行：{node.Time:yyyy-MM-dd HH:mm:ss}";
    }

    void OpenSchedule(object sender, RoutedEventArgs e)
    {
        if (previous != null)
        {
            GapValue.Text = TaskTimeline.GapSeconds(previous, node).ToString(CultureInfo.InvariantCulture);
            GapError.Visibility = Visibility.Collapsed;
            GapPopup.IsOpen = true;
            return;
        }
        if (Hours.ItemsSource == null)
        {
            Hours.ItemsSource = NumberOptions(24);
            Minutes.ItemsSource = Seconds.ItemsSource = NumberOptions(60);
        }

        Date.DisplayMode = System.Windows.Controls.CalendarMode.Month;
        Date.SelectedDate = Date.DisplayDate = node.Time.Date;
        Clock.Text = node.Time.ToString("HH:mm:ss");
        UpdateSelectors(TimeOnly.FromDateTime(node.Time));
        ScheduleError.Visibility = Visibility.Collapsed;
        SchedulePopup.IsOpen = true;
    }

    static string[] NumberOptions(int count) =>
        Enumerable.Range(0, count).Select(number => number.ToString("00", CultureInfo.InvariantCulture)).ToArray();

    void ScheduleOpened(object? sender, EventArgs e) => Date.Focus();

    void UpdateSelectors(TimeOnly time)
    {
        syncingTime = true;
        Hours.SelectedIndex = time.Hour;
        Minutes.SelectedIndex = time.Minute;
        Seconds.SelectedIndex = time.Second;
        syncingTime = false;
    }

    void SyncTypedTime(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (SchedulePopup.IsOpen && TryReadTime(out var time))
            UpdateSelectors(time);
    }

    void UpdateClock(object sender, RoutedEventArgs e)
    {
        if (!ready || syncingTime || Hours.SelectedIndex < 0 || Minutes.SelectedIndex < 0 || Seconds.SelectedIndex < 0) return;
        Clock.Text = $"{Hours.SelectedIndex:00}:{Minutes.SelectedIndex:00}:{Seconds.SelectedIndex:00}";
        ScheduleError.Visibility = Visibility.Collapsed;
    }

    bool TryReadTime(out TimeOnly time) =>
        TimeOnly.TryParseExact(Clock.Text, "HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    void ApplySchedule(object sender, RoutedEventArgs e)
    {
        if (Date.SelectedDate is not DateTime date || !TryReadTime(out var time))
        {
            ScheduleError.Text = Date.SelectedDate == null ? "请选择执行日期。" : "请输入有效时间，例如 09:30:00。";
            ScheduleError.Visibility = Visibility.Visible;
            return;
        }

        var scheduledAt = date.Date + time.ToTimeSpan();
        if (!applyTime(scheduledAt))
        {
            ScheduleError.Text = "调整后有节点超出可设置日期。";
            ScheduleError.Visibility = Visibility.Visible;
            return;
        }
        RefreshScheduleLabel();
        CloseSchedule();
    }

    void GapOpened(object? sender, EventArgs e) { GapValue.Focus(); GapValue.SelectAll(); }

    void ApplyGap(object sender, RoutedEventArgs e)
    {
        if (previous == null || !long.TryParse(GapValue.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ||
            seconds < 0 || seconds > (DateTime.MaxValue.Ticks - previous.Time.Ticks) / TimeSpan.TicksPerSecond)
        {
            GapError.Text = "请输入有效的非负整数秒数。";
            GapError.Visibility = Visibility.Visible;
            return;
        }
        if (!applyTime(previous.Time.AddTicks(seconds * TimeSpan.TicksPerSecond)))
        {
            GapError.Text = "调整后有节点超出可设置日期。";
            GapError.Visibility = Visibility.Visible;
            return;
        }
        RefreshScheduleLabel();
        CancelGap(sender, e);
    }

    void CancelGap(object sender, RoutedEventArgs e) { GapPopup.IsOpen = false; ScheduleButton.Focus(); }

    void GapKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) CancelGap(sender, e);
        else if (e.Key == Key.Enter) ApplyGap(sender, e);
        else return;
        e.Handled = true;
    }

    void CancelSchedule(object sender, RoutedEventArgs e) => CloseSchedule();

    void CloseSchedule()
    {
        SchedulePopup.IsOpen = false;
        ScheduleButton.Focus();
    }

    void ScheduleKeyDown(object sender, KeyEventArgs e)
    {
        if (Hours.IsDropDownOpen || Minutes.IsDropDownOpen || Seconds.IsDropDownOpen) return;
        if (e.Key == Key.Escape) CancelSchedule(sender, e);
        else if (e.Key == Key.Enter && Clock.IsKeyboardFocused) ApplySchedule(sender, e);
        else return;
        e.Handled = true;
    }

    void EnabledChanged(object sender, RoutedEventArgs e) { node.Enabled = EnabledBox.IsChecked == true; save(); }
    void KindChanged(object sender, RoutedEventArgs e)
    {
        if (!ready || Kind.SelectedItem is not ActionKind kind) return;
        node.Action = kind; UpdateTextVisibility(); save();
    }
    void InputChanged(object sender, RoutedEventArgs e) { if (ready) { node.Text = Input.Text; save(); } }
    void Delete(object sender, RoutedEventArgs e) => DeleteRequested?.Invoke();
    void Pick(object sender, RoutedEventArgs e) => PickRequested?.Invoke();
    void Test(object sender, RoutedEventArgs e) => TestRequested?.Invoke();
}







