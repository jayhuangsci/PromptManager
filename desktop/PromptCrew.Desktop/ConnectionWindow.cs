using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using PromptCrew.Client;
using PromptCrew.Desktop.ViewModels;

namespace PromptCrew.Desktop;

public sealed class ConnectionWindow : Window
{
    private CancellationTokenSource? _request;
    public ConnectionWindow(WorkspaceViewModel workspace)
    {
        Title = "Connection Settings · PromptCrew"; Width = 640; Height = 510; MinWidth = 520; MinHeight = 470;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brushes.White; FontFamily = new("Segoe UI");
        var panel = new StackPanel { Margin = new Thickness(26) };
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        panel.Children.Add(new TextBlock { Text = "Connect your workspace", FontSize = 25, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = "Use HTTP for local services and HTTPS for remote services.", Foreground = Brushes.DimGray, Margin = new Thickness(0, 10, 0, 22) });
        panel.Children.Add(new TextBlock { Text = "API base URL", Margin = new Thickness(0, 0, 0, 7) });
        var url = new TextBox { Text = workspace.Settings.ApiUrl }; panel.Children.Add(url);
        panel.Children.Add(new TextBlock { Text = "API key file · only the path is saved", Margin = new Thickness(0, 16, 0, 7) });
        var key = new TextBox { Text = workspace.Settings.KeyFile }; panel.Children.Add(key);
        var browse = new Button { Content = "Choose key file", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 14) };
        panel.Children.Add(browse);
        browse.Click += (_, _) => { var dialog = new OpenFileDialog { Title = "Select an API key file" }; if (dialog.ShowDialog(this) == true) key.Text = dialog.FileName; };
        var timeoutRow = new StackPanel { Orientation = Orientation.Horizontal }; panel.Children.Add(timeoutRow);
        timeoutRow.Children.Add(new TextBlock { Text = "Request timeout (seconds)", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
        var timeout = new TextBox { Text = workspace.Settings.TimeoutSeconds.ToString(), Width = 80 }; timeoutRow.Children.Add(timeout);
        var row = new WrapPanel { Margin = new Thickness(0, 20, 0, 0) }; panel.Children.Add(row);
        var test = new Button { Content = "Test connection", Margin = new Thickness(0, 0, 10, 0) }; row.Children.Add(test);
        var connect = new Button { Content = "Verify & save", Background = new SolidColorBrush(Color.FromRgb(210, 245, 128)), Margin = new Thickness(0, 0, 10, 0) }; row.Children.Add(connect);
        var cancel = new Button { Content = "Cancel test", IsEnabled = false }; row.Children.Add(cancel);
        cancel.Click += (_, _) => _request?.Cancel();
        var status = new TextBlock { Text = workspace.ConnectionState, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 0), Foreground = Brushes.DarkOliveGreen }; panel.Children.Add(status);
        async Task Execute(bool save)
        {
            if (_request != null) return;
            using var request = new CancellationTokenSource(); _request = request;
            test.IsEnabled = connect.IsEnabled = browse.IsEnabled = url.IsEnabled = key.IsEnabled = timeout.IsEnabled = false; cancel.IsEnabled = true;
            status.Text = "Checking the address, API key, and project access…";
            try
            {
                if (!int.TryParse(timeout.Text, out var seconds)) throw new ArgumentException("Timeout must be between 1 and 120 seconds.");
                if (save) await workspace.ChangeConnection(url.Text, key.Text, seconds, request.Token);
                else await workspace.TestConnectionAsync(url.Text, key.Text, seconds, request.Token);
                status.Text = save ? "Connection verified and saved." : "Connection successful. The API key is valid. Settings have not been saved.";
                if (save) DialogResult = true;
            }
            catch (Exception e) when (e is not OutOfMemoryException) { status.Text = ConnectionFeedback.Describe(e, request.IsCancellationRequested); }
            finally { _request = null; test.IsEnabled = connect.IsEnabled = browse.IsEnabled = url.IsEnabled = key.IsEnabled = timeout.IsEnabled = true; cancel.IsEnabled = false; }
        }
        test.Click += async (_, _) => await Execute(false);
        connect.Click += async (_, _) => await Execute(true);
        Closed += (_, _) => _request?.Cancel();
    }
}
