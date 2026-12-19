using Microsoft.UI.Xaml;

namespace Kitbelt;

public partial class App : Application
{
    private readonly StartOptions _options = StartOptions.From(Environment.GetCommandLineArgs());
    private Shell? _shell;

    public App()
    {
        InitializeComponent();

        if (_options.Theme is { } theme)
        {
            RequestedTheme = theme;
        }
    }

    public static Toolbox Toolbox { get; internal set; } = null!;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _shell = new Shell(_options, "Kitbelt");
        _shell.ShowWindow();
    }
}
