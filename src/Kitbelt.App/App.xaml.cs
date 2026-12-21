using Microsoft.UI.Xaml;

namespace Kitbelt;

public partial class App : Application
{
    private readonly StartOptions _options;
    private readonly string _name;
    private Shell? _shell;

    public App(StartOptions options, string name)
    {
        _options = options;
        _name = name;
        InitializeComponent();
        Appearance = new Appearance(isModeFixed: options.Theme is not null);

        if (options.Theme is { } theme)
        {
            RequestedTheme = theme;
        }
    }

    public static Toolbox Toolbox { get; internal set; } = null!;

    public static Appearance Appearance { get; private set; } = null!;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _shell = new Shell(_options, _name);

        if (!_options.IsHidden)
        {
            _shell.ShowWindow();
        }
    }
}
