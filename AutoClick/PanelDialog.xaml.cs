using System.Windows;
using System.Windows.Media;

namespace AutoClick;

public partial class PanelDialog : Window
{
    readonly bool editing;
    internal string EnteredName => Editor.Text.Trim();

    internal PanelDialog(Window owner, ResourceDictionary styles, string title, string? name = null,
                         string? message = null, string? destructiveAction = null)
    {
        editing = name != null;
        Resources.MergedDictionaries.Add(styles);
        InitializeComponent();
        Owner = owner;
        Title = title;
        Message.Text = message;
        Message.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
        CancelButton.Visibility = editing || destructiveAction != null ? Visibility.Visible : Visibility.Collapsed;
        if (destructiveAction != null)
        {
            ConfirmButton.Content = destructiveAction;
            ConfirmButton.Background = ConfirmButton.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(162, 54, 62));
            Loaded += (_, _) => CancelButton.Focus();
        }
        if (editing)
        {
            NameField.Visibility = Visibility.Visible;
            Editor.Text = name;
            ConfirmButton.IsEnabled = !string.IsNullOrWhiteSpace(Editor.Text);
            Loaded += (_, _) => { Editor.Focus(); Editor.SelectAll(); };
        }
    }

    void ValidateName(object sender, RoutedEventArgs e)
    {
        if (editing && ConfirmButton != null)
            ConfirmButton.IsEnabled = !string.IsNullOrWhiteSpace(Editor.Text);
    }

    void Confirm(object sender, RoutedEventArgs e) => DialogResult = true;
}

