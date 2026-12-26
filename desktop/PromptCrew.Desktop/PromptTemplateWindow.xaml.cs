using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PromptCrew.Client;
using PromptCrew.Core;
using PromptCrew.Desktop.ViewModels;

namespace PromptCrew.Desktop;

public partial class PromptTemplateWindow : Window
{
    private readonly WorkspaceViewModel _workspace;
    public TemplateComposer Composer { get; }
    public PromptTemplateWindow(WorkspaceViewModel workspace)
    {
        InitializeComponent(); _workspace = workspace; Composer = workspace.CreateTemplateComposer(); DataContext = Composer;
        Width = Math.Min(1120, SystemParameters.WorkArea.Width - 40); Height = Math.Min(830, SystemParameters.WorkArea.Height - 40);
        Destination.Text = workspace.CurrentEmployeeLabel + " · " + workspace.QuickTaskLabel + " · " + workspace.ParentLabel;
        Closed += (_, _) => workspace.Persist();
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) { DialogResult = false; e.Handled = true; } };
    }
    private void CloseClicked(object sender, RoutedEventArgs e) => DialogResult = false;
    private void ResetClicked(object sender, RoutedEventArgs e) => Composer.ResetFields();
    public bool Apply()
    {
        if (!Composer.CanApply) return false;
        try { _workspace.ApplyPromptTemplate(Composer.Input, Composer.ReplaceExisting); return true; }
        catch (Exception e) when (e is CrewException or InvalidOperationException or IOException or UnauthorizedAccessException)
        { MessageBox.Show(this, ConnectionFeedback.Describe(e), "Template not applied", MessageBoxButton.OK, MessageBoxImage.Information); return false; }
    }
    private void ApplyClicked(object sender, RoutedEventArgs e) { if (Apply()) DialogResult = true; }
    public void ShowPreview() => ComposerTabs.SelectedIndex = 1;
    public void Capture(string path)
    {
        UpdateLayout(); var content = (FrameworkElement)Content;
        var target = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth), (int)Math.Ceiling(content.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        target.Render(content); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(target));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!); using var stream = File.Create(path); encoder.Save(stream);
    }
}
