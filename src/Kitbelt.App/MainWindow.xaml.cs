using System.Runtime.InteropServices;
using Kitbelt.Core;
using Kitbelt.Pages;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.Graphics;
using Windows.System;
using Windows.UI.Core;

namespace Kitbelt;

public sealed partial class MainWindow : Window
{
    // Stands for the settings page, as a group or a tool stands for its own.
    private const string Settings = "settings";

    private static nint _handle;

    // The group, the tool or the settings on screen, or null on the home page.
    private object? _shown;
    private Control? _focusedBeforeSearch;

    private bool _maximize;

    /// <param name="last">Where it was the last time.</param>
    public MainWindow(WindowSpot? last)
    {
        InitializeComponent();
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.SetIcon(IconFile);
        MatchWindowButtons();
        SetSize(last);
        AppWindow.Changed += (_, _) => KeepSpot();

        App.Appearance.Add(Root);
        Root.ActualThemeChanged += (_, _) => MatchWindowButtons();
        Root.AddHandler(
            UIElement.PointerPressedEvent,
            new PointerEventHandler(Root_PointerPressed),
            handledEventsToo: true);
        App.Toolbox.Arranged += BuildMenu;
        App.Toolbox.ToolOpened += ShowTool;
        App.Toolbox.SettingsOpened += ShowSettings;

        BuildMenu();
        PageFrame.Navigate(typeof(HomePage));
    }

    /// <summary>Where the user left it. Null when nobody has seen it yet.</summary>
    public WindowSpot? Spot { get; private set; }

    /// <summary>Raised when the user wants to edit the settings.</summary>
    public event Action? SettingsRequested;

    public static string IconFile { get; } = Path.Combine(AppContext.BaseDirectory, "Assets", "Kitbelt.ico");

    /// <summary>Whether the user is in this window, and in no other app.</summary>
    public static bool IsInFront => GetForegroundWindow() == _handle;

    /// <summary>What Windows calls this window.</summary>
    public static nint Handle => _handle;

    /// <summary>Lets the user go on in the window where they were.</summary>
    public static void GiveBack(nint window) => SetForegroundWindow(window);

    /// <summary>Brings the window to the front, wherever it is now.</summary>
    public void Present()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        if (_maximize)
        {
            // Not before, because Windows shows a window with it.
            _maximize = false;
            (AppWindow.Presenter as OverlappedPresenter)?.Maximize();
        }

        Activate();
        SetForegroundWindow(_handle);
    }

    /// <summary>Shows what is wrong above the page, or nothing when there is no message.</summary>
    public void ShowProblem(string title, string? message, bool aboutSettings)
    {
        Problem.Title = title;
        Problem.Message = message;
        Problem.IsOpen = message is not null;
        SettingsButton.Visibility = aboutSettings ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BuildMenu()
    {
        Menu.MenuItems.Clear();
        Menu.MenuItems.Add(MenuItem("Home", "\uE80F", null));

        foreach (var group in App.Toolbox.Catalog.GroupsWithTools)
        {
            if (group == ToolGroups.Mine)
            {
                Menu.MenuItems.Add(new NavigationViewItemSeparator());
            }

            Menu.MenuItems.Add(MenuItem(group.Name, group.Icon, group));
        }

        SelectInMenu();
    }

    private static Type PageOf(Tool tool) => tool switch
    {
        TextTool => typeof(TextPage),
        ListTool => typeof(ListPage),
        ScreenTool => typeof(ScreenPage),
        BackgroundTool => typeof(BackgroundPage),
        PictureTool => typeof(PicturePage),
        PictureSetTool => typeof(PictureSetPage),
        RenameTool => typeof(RenamePage),
        _ => typeof(ToolPage),
    };

    private static NavigationViewItem MenuItem(string name, string icon, ToolGroup? group) =>
        new() { Content = name, Icon = new FontIcon { Glyph = icon }, Tag = group };

    private void Show(Type page, object? content)
    {
        if (!Equals(_shown, content))
        {
            PageFrame.Navigate(page, content);
        }
    }

    private void ShowTool(Tool tool)
    {
        var isAgain = Equals(_shown, tool);
        Show(PageOf(tool), tool);

        if (isAgain)
        {
            // The page doesn't start over, but what is typed next is meant for its search.
            (PageFrame.Content as ListPage)?.TakeFocus();
        }
    }

    private void ShowSettings()
    {
        Show(typeof(SettingsPage), Settings);
        (PageFrame.Content as SettingsPage)?.TakeFocus();
    }

    private void GoBack()
    {
        // Search lies above the page, so it is what goes away first.
        if (SearchLayer.Visibility == Visibility.Visible)
        {
            CloseSearch();
        }
        else if (PageFrame.CanGoBack)
        {
            PageFrame.GoBack();
        }
    }

    private void PageFrame_Navigated(object sender, NavigationEventArgs e)
    {
        _shown = e.Parameter;
        SelectInMenu();
    }

    /// <summary>A tool belongs to a group, so the menu always shows where you are.</summary>
    private void SelectInMenu()
    {
        var group = _shown is Tool tool ? App.Toolbox.Arrangement.Current(tool).Group : _shown as ToolGroup;

        // The group of a hidden tool may not be in the menu. Then nothing is selected.
        Menu.SelectedItem = Equals(_shown, Settings)
            ? Menu.SettingsItem
            : Menu.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(item => Equals(item.Tag, group));
    }

    private void Menu_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.IsSettingsInvoked)
        {
            Show(typeof(SettingsPage), Settings);
        }
        else if (args.InvokedItemContainer is not { } item)
        {
            // Windows also raises it when the selected item leaves the menu, and then there is none.
        }
        else if (item.Tag is ToolGroup group)
        {
            Show(typeof(GroupPage), group);
        }
        else
        {
            Show(typeof(HomePage), null);
        }
    }

    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object args) => Menu.IsPaneOpen = !Menu.IsPaneOpen;

    private void AppTitleBar_BackRequested(TitleBar sender, object args) => GoBack();

    /// <summary>Alt+Left goes back. A text box would take the keys before a shortcut, to move its cursor.</summary>
    private void Root_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control);

        if (e.Key == VirtualKey.Left && e.KeyStatus.IsMenuKeyDown && !control.HasFlag(CoreVirtualKeyStates.Down))
        {
            e.Handled = true;
            GoBack();
        }
    }

    /// <summary>
    /// The search box takes the free part of the title bar, next to the buttons on both sides. In a narrow
    /// window only its icon fits.
    /// </summary>
    private void Root_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        const int iconOnly = 40;
        const int leftButtons = 242;

        // The title bar keeps this many units free for the buttons of Windows, not pixels, at any scaling.
        var room = Math.Min(e.NewSize.Width - leftButtons - AppWindow.TitleBar.RightInset, 400);

        SearchButton.Width = room < 130 ? iconOnly : room;
        SearchText.Visibility = room < 130 ? Visibility.Collapsed : Visibility.Visible;
        SearchShortcut.Visibility = room < 220 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Root_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.GetCurrentPoint(Root).Properties.PointerUpdateKind == PointerUpdateKind.XButton1Pressed)
        {
            GoBack();
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    private void Search_Click(object sender, RoutedEventArgs e) => OpenSearch();

    private void Search_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        OpenSearch();
    }

    private void OpenSearch()
    {
        if (SearchLayer.Visibility == Visibility.Visible)
        {
            Search.FocusQuery();
            return;
        }

        _focusedBeforeSearch = FocusManager.GetFocusedElement(Root.XamlRoot) as Control;
        SearchLayer.Visibility = Visibility.Visible;
        SearchLayer.UpdateLayout();
        Search.Start();
    }

    private void CloseSearch()
    {
        SearchLayer.Visibility = Visibility.Collapsed;
        _focusedBeforeSearch?.Focus(FocusState.Programmatic);
    }

    private void OutsideSearch_Tapped(object sender, TappedRoutedEventArgs e) => CloseSearch();

    /// <summary>Windows draws minimize, maximize and close, and has to know the theme of the app.</summary>
    private void MatchWindowButtons() =>
        AppWindow.TitleBar.PreferredTheme =
            Root.ActualTheme == ElementTheme.Light ? TitleBarTheme.Light : TitleBarTheme.Dark;

    private void KeepSpot()
    {
        if (!AppWindow.IsVisible || AppWindow.Presenter is not OverlappedPresenter presenter)
        {
            return;
        }

        if (presenter.State == OverlappedPresenterState.Restored)
        {
            var (at, size) = (AppWindow.Position, AppWindow.Size);
            Spot = new(at.X, at.Y, size.Width, size.Height, GetDpiForWindow(_handle) / 96.0);
        }
        else if (presenter.State == OverlappedPresenterState.Maximized && Spot is { } spot)
        {
            Spot = spot with { IsMaximized = true };
        }
    }

    /// <summary>
    /// Opens where it was the last time, if that screen is still there. Otherwise in the middle, at a size that shows
    /// the whole menu.
    /// </summary>
    private void SetSize(WindowSpot? last)
    {
        if (last is not null && DisplayArea.GetFromRect(new(last.Left, last.Top, last.Width, last.Height), DisplayAreaFallback.None) is { WorkArea: var there })
        {
            // Only once it is there, Windows says which scaling that screen has.
            AppWindow.Move(new(there.X, there.Y));
            var area = last.On(new(there.X, there.Y, there.Width, there.Height), GetDpiForWindow(_handle) / 96.0);
            AppWindow.MoveAndResize(new(area.Left, area.Top, area.Width, area.Height));
            Spot = last with { Left = area.Left, Top = area.Top, Width = area.Width, Height = area.Height, Scale = GetDpiForWindow(_handle) / 96.0 };
            _maximize = last.IsMaximized;
            SetSmallest();
            return;
        }

        var scale = GetDpiForWindow(_handle) / 96.0;
        var screen = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var width = Math.Min((int)(1100 * scale), screen.Width);
        var height = Math.Min((int)(720 * scale), screen.Height);

        AppWindow.MoveAndResize(new RectInt32(
            screen.X + ((screen.Width - width) / 2),
            screen.Y + ((screen.Height - height) / 2),
            width,
            height));
        SetSmallest();
    }

    private void SetSmallest()
    {
        var scale = GetDpiForWindow(_handle) / 96.0;

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(480 * scale);
            presenter.PreferredMinimumHeight = (int)(400 * scale);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);
}
