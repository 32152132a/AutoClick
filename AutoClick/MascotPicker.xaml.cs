using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Button = System.Windows.Controls.Button;
using MediaColor = System.Windows.Media.Color;

namespace AutoClick;

public partial class MascotPicker : Window
{
    internal MascotRole SelectedRole { get; private set; }

    internal MascotPicker(Window owner, ResourceDictionary styles, MascotRole current)
    {
        Resources.MergedDictionaries.Add(styles);
        InitializeComponent();
        Owner = owner;
        SelectedRole = current;
        foreach (var role in new[] { MascotRole.Bug, MascotRole.Robot, MascotRole.WhaleGirl })
        {
            var selected = role == current;
            var name = MascotArt.NameOf(role);
            var label = new StackPanel();
            label.Children.Add(new MascotArt { Role = role, Width = 96, Height = 66 });
            label.Children.Add(new TextBlock { Text = name, TextAlignment = TextAlignment.Center, FontWeight = FontWeights.SemiBold });
            label.Children.Add(new TextBlock
            {
                Text = selected ? "当前角色" : "选择",
                TextAlignment = TextAlignment.Center,
                FontSize = 11,
                Margin = new Thickness(0, 4, 0, 0),
                Foreground = new SolidColorBrush(MediaColor.FromRgb(82, 105, 92))
            });
            var button = new Button { Content = label, Tag = role, Margin = new Thickness(2), Padding = new Thickness(4, 7, 4, 7) };
            if (selected)
            {
                button.Background = new SolidColorBrush(MediaColor.FromRgb(230, 244, 235));
                Loaded += (_, _) => button.Focus();
            }
            System.Windows.Automation.AutomationProperties.SetName(button, selected ? $"{name}，当前角色" : name);
            button.Click += (_, _) => { SelectedRole = role; DialogResult = true; };
            Choices.Children.Add(button);
        }
    }
}


