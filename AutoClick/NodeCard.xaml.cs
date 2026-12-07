using System.Globalization;
using System.Windows;
using System.Windows.Input;
using UserControl = System.Windows.Controls.UserControl;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace AutoClick;

public partial class NodeCard : UserControl
{
    readonly Node node;
    readonly Action save;
    bool ready;
    internal event Action? ScheduleChanged, DeleteRequested, PickRequested, TestRequested;

    internal NodeCard(Node node, int number, Action save)
    {
        this.node = node;
        this.save = save;
        InitializeComponent();
        EnabledBox.Content = number; EnabledBox.Tag = $"节点 {number}";
        EnabledBox.IsChecked = node.Enabled;
        Date.SelectedDate = node.Time.Date; Date.DisplayDate = node.Time.Date; RefreshDate();
        Clock.Text = node.Time.ToString("HH:mm:ss");
        Kind.ItemsSource = Enum.GetValues<ActionKind>();
        Kind.SelectedItem = node.Action;
        Input.Text = node.Text;
        UpdateTextVisibility();
        RefreshPosition();
        ready = true;
    }

    internal void RefreshPosition() => Position.Text = $"位置：({node.X}, {node.Y})";
    void UpdateTextVisibility() => TextFrame.Visibility = node.Action == ActionKind.输入文字 ? Visibility.Visible : Visibility.Collapsed;

    void RefreshDate() => DateButton.ToolTip = $"执行日期：{node.Time:yyyy-MM-dd}";
    void OpenDate(object sender, RoutedEventArgs e) => DatePopup.IsOpen = true;

    void DateChanged(object sender, RoutedEventArgs e)
    {
        if (!ready || Date.SelectedDate is not DateTime date) return;
        ChangeSchedule(date.Date + node.Time.TimeOfDay); RefreshDate(); DatePopup.IsOpen = false;
    }

    void TimeChanged(object sender, KeyboardFocusChangedEventArgs e) => CommitTime();
    void TimeKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { CommitTime(); e.Handled = true; }
    }
    void CommitTime()
    {
        if (!ready) return;
        if (TimeOnly.TryParseExact(Clock.Text, "HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            ChangeSchedule(node.Time.Date + time.ToTimeSpan());
        Clock.Text = node.Time.ToString("HH:mm:ss");
    }
    void ChangeSchedule(DateTime time)
    {
        if (node.Time == time) return;
        node.Time = time; save(); ScheduleChanged?.Invoke();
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

