using System.Windows;
using System.Globalization;
using System.Windows.Markup;
using PromptCrew.Client;
using PromptCrew.Desktop.ViewModels;

namespace PromptCrew.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        var culture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(culture.IetfLanguageTag)));
        base.OnStartup(e);
        var settings = DesktopSettings.Load();
        settings.ApiUrl = Environment.GetEnvironmentVariable("PROMPTCREW_API_URL") ?? settings.ApiUrl;
        settings.KeyFile = Environment.GetEnvironmentVariable("PROMPTCREW_KEY_FILE") ?? settings.KeyFile;
        try { _ = CrewClient.Address(settings.ApiUrl); }
        catch (ArgumentException) { settings.ApiUrl = "http://127.0.0.1:5283/"; settings.Warning = "The default API address was restored. Please check connection settings."; }
        var vm = new WorkspaceViewModel(settings);
        MainWindow = new MainWindow(vm); MainWindow.Show();
    }
}
