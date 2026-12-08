using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using Button = System.Windows.Controls.Button;
using MessageBox = System.Windows.MessageBox;

namespace AutoClick;

internal sealed class HistoryWindow : Window
{
    readonly System.Windows.Controls.DataGrid grid = new() { IsReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridSelectionMode.Single };
    readonly Guid? jobId;

    public HistoryWindow(Guid? jobId, ResourceDictionary styles)
    {
        Resources.MergedDictionaries.Add(styles);
        this.jobId = jobId;
        Title = "执行记录";
        Width = 850;
        Height = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var layout = new DockPanel { Margin = new Thickness(12) };
        var actions = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(actions, Dock.Top);
        layout.Children.Add(actions);
        layout.Children.Add(grid);
        Content = layout;
        void Add(string title, Action action)
        {
            var button = new Button { Content = title, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 6, 0) };
            button.Click += (_, _) =>
            {
                try { action(); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Title); }
            };
            actions.Children.Add(button);
        }
        Add("全部", () => Refresh(false));
        Add("当前任务", () => Refresh(true));
        Add("查看截图", () => Open(false));
        Add("打开目录", () => Open(true));
        Add("清理历史", () =>
        {
            if (MessageBox.Show(this, "清理全部执行日志？截图会保留。", Title, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            var directory = Path.Combine(Store.Root, "Logs");
            if (Directory.Exists(directory))
                foreach (var file in Directory.EnumerateFiles(directory, "*.jsonl")) File.Delete(file);
            Refresh(false);
        });
        foreach (var (name, property) in new[] { ("任务", "Task"), ("计划时间", "Planned"), ("执行时间", "Actual"), ("延迟秒数", "DelaySeconds"), ("操作", "Action"), ("结果", "Status"), ("错误", "Error") })
            grid.Columns.Add(new DataGridTextColumn { Header = name, Binding = new System.Windows.Data.Binding(property) });
        Refresh(false);
    }

    void Refresh(bool onlyCurrent) => grid.ItemsSource = Store.History().Where(r => !onlyCurrent || r.JobId == jobId).OrderByDescending(r => r.Actual ?? r.Planned).ToList();

    void Open(bool folder)
    {
        if (grid.SelectedItem is not Record record || !File.Exists(record.Screenshot)) return;
        Process.Start(new ProcessStartInfo(folder ? Path.GetDirectoryName(record.Screenshot)! : record.Screenshot) { UseShellExecute = true });
    }
}


