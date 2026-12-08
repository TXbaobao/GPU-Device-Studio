using System.Windows;
using System.Windows.Media;

namespace GpuManager.Views;

public partial class ConfirmDialog : Window
{
    public ConfirmDialog(string title, string message, string? detail, string confirmText, bool danger)
    {
        InitializeComponent();
        Icon = AppIcon.Load();

        TitleText.Text = title;
        MessageText.Text = message;
        DetailText.Text = detail ?? "";
        DetailText.Visibility = string.IsNullOrWhiteSpace(detail) ? Visibility.Collapsed : Visibility.Visible;
        ConfirmButton.Content = confirmText;

        if (danger)
        {
            AccentBar.Background = FindResource("DangerBrush") as Brush;
            ConfirmButton.Background = FindResource("DangerBrush") as Brush;
        }
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
