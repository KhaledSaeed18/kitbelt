using Kitbelt.Core;
using Microsoft.UI.Xaml;

namespace Kitbelt;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    public static Toolbox Toolbox { get; private set; } = null!;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Toolbox = new Toolbox(ToolList.All);
        _window = new MainWindow();
        _window.Activate();
    }
}
