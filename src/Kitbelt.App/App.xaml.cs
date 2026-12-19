using Kitbelt.Core;
using Microsoft.UI.Xaml;

namespace Kitbelt;

public partial class App : Application
{
    private readonly StartOptions _options = StartOptions.From(Environment.GetCommandLineArgs());
    private Window? _window;

    public App()
    {
        InitializeComponent();

        if (_options.Theme is { } theme)
        {
            RequestedTheme = theme;
        }
    }

    public static Toolbox Toolbox { get; private set; } = null!;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        string? problem = null;

        try
        {
            Toolbox = new Toolbox(_options.ToolsFile is { } file ? ToolFile.Read(file) : ToolList.All);
        }
        catch (Exception wrong) when (wrong is ToolFileException or ArgumentException)
        {
            Toolbox = new Toolbox(ToolList.All);
            problem = wrong.Message;
        }

        _window = new MainWindow(problem);
        _window.Activate();
    }
}
