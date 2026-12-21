using System.Globalization;
using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace Kitbelt;

/// <summary>
/// Gives the app its look, also while it runs. What is on screen stays there, with everything typed into it.
/// </summary>
/// <param name="isModeFixed">Whether the start options already say light or dark.</param>
public sealed class Appearance(bool isModeFixed)
{
    // WinUI calls the dark one Default. High contrast never gets colors here: they are up to the user of Windows.
    private const string Dark = "Default";
    private const string Light = "Light";
    private const string HighContrast = "HighContrast";

    private static readonly string[] CornerKeys =
    [
        "ControlCornerRadius",
        "OverlayCornerRadius",
        "NavigationViewContentGridCornerRadius",
        "ListViewItemCornerRadius",
        "ComboBoxItemCornerRadius",
        "ComboBoxDropDownButtonBackgroundCornerRadius",
        "ComboBoxHiglightBorderCornerRadius",
        "InfoBarActionButtonCornerRadius",
    ];

    // The names are from WinUI, except for those that App.xaml has too.
    private static readonly (string Key, object Value)[] CompactSizes =
    [
        ("PagePadding", new Thickness(20, 12, 20, 20)),
        ("RowPadding", new Thickness(12, 3, 12, 3)),
        ("ButtonPadding", new Thickness(11, 2, 11, 3)),
        ("TextControlThemeMinHeight", 26.0),
        ("TextControlThemePadding", new Thickness(10, 2, 6, 3)),
        ("ComboBoxMinHeight", 26.0),
        ("ComboBoxPadding", new Thickness(12, 2, 0, 3)),
        ("ComboBoxItemThemePadding", new Thickness(11, 3, 11, 4)),
        ("MenuFlyoutItemThemePadding", new Thickness(11, 4, 11, 5)),
        ("ListViewItemMinHeight", 32.0),
        ("NavigationViewItemOnLeftMinHeight", 28.0),
    ];

    private readonly List<FrameworkElement> _windows = [];
    private ResourceDictionary? _chosen;
    private LookSettings _settings = new();
    private Look _look = Look.From(new());
    private bool _isWaiting;

    public bool IsSquare => _look.IsSquare;

    /// <summary>Light or dark for something that opens above a window and doesn't get it from there.</summary>
    public ElementTheme Mode => isModeFixed ? ElementTheme.Default : _look.IsDark switch
    {
        null => ElementTheme.Default,
        true => ElementTheme.Dark,
        false => ElementTheme.Light,
    };

    /// <summary>Keeps the look of a window up to date.</summary>
    /// <param name="content">Everything in the window.</param>
    public void Add(FrameworkElement content)
    {
        _windows.Add(content);
        content.RequestedTheme = Mode;
    }

    /// <summary>Uses this look from now on. Returns what is wrong with it.</summary>
    public IReadOnlyList<string> Use(LookSettings settings)
    {
        if (settings != _settings)
        {
            _settings = settings;
            _look = Look.From(settings);

            if (_windows.Count == 0)
            {
                UseResources();
            }
            else if (!_isWaiting)
            {
                // With every arrow key in a list the look changes. WinUI stops drawing the window when that
                // happens too often in a row, so what comes meanwhile is shown together.
                _isWaiting = true;
                ShowSoon();
            }
        }

        return _look.Problems;
    }

    private async void ShowSoon()
    {
        await Task.Delay(100);
        _isWaiting = false;
        UseResources();

        foreach (var window in _windows)
        {
            // Controls only look for their resources again when light turns into dark, or back.
            window.RequestedTheme =
                window.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
            window.RequestedTheme = Mode;
        }
    }

    /// <summary>
    /// Puts what was chosen after everything else, because the last one wins. The originals stay as they
    /// are: WinUI doesn't let anyone change all of them, and so the usual look comes back by itself.
    /// </summary>
    private void UseResources()
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;

        // A new one each time. Clearing one that is in use can end the app.
        if (_chosen is not null)
        {
            dictionaries.Remove(_chosen);
        }

        _chosen = Choose();
        IReadOnlyList<BrushColor> colors =
        [
            .. _look.IsTerracotta ? TerracottaColors.All : [],
            .. _look.Accent is { } accent ? AccentShades.From(accent).Brushes : [],
        ];

        if (colors.Count > 0)
        {
            _chosen.ThemeDictionaries[Dark] = Paint(Dark, colors, color => color.Dark);
            _chosen.ThemeDictionaries[Light] = Paint(Light, colors, color => color.Light);

            // Without one of its own, high contrast would get the dark colors.
            _chosen.ThemeDictionaries[HighContrast] = new ResourceDictionary();
        }

        dictionaries.Add(_chosen);
    }

    private ResourceDictionary Paint(string mode, IReadOnlyList<BrushColor> colors, Func<BrushColor, string> colorOf)
    {
        var theme = new ResourceDictionary();

        foreach (var color in colors)
        {
            var brush = new SolidColorBrush(ColorOf(colorOf(color)));

            foreach (var name in BrushNames.Of(color.Brush))
            {
                theme[name] = brush;
            }
        }

        if (_look.Accent is not null)
        {
            theme["TextControlBorderBrushFocused"] = UnderlineIn(
                ((SolidColorBrush)theme["AccentFillColorDefaultBrush"]).Color, mode);
        }

        return theme;
    }

    /// <summary>The frame of a text box with the cursor: gray, and at the bottom in the accent color.</summary>
    private static LinearGradientBrush UnderlineIn(Color accent, string mode) => new()
    {
        MappingMode = BrushMappingMode.Absolute,
        StartPoint = new Point(0, 0),
        EndPoint = new Point(0, 2),
        RelativeTransform = new ScaleTransform { ScaleY = -1, CenterY = 0.5 },
        GradientStops =
        {
            new GradientStop { Offset = 1, Color = accent },
            new GradientStop { Offset = 1, Color = ColorOf(mode == Dark ? "#12ffffff" : "#0f000000") },
        },
    };

    private ResourceDictionary Choose()
    {
        var wanted = new ResourceDictionary();

        // With another font after it, for letters it doesn't have and for when it isn't installed.
        if (_look.Font is { } font)
        {
            wanted["ContentControlThemeFontFamily"] = new FontFamily($"{font}, Segoe UI Variable, Segoe UI");
        }

        if (_look.CodeFont is { } codeFont)
        {
            wanted["CodeFontFamily"] = new FontFamily($"{codeFont}, Cascadia Mono, Consolas");
        }

        if (_look.IsSquare)
        {
            foreach (var key in CornerKeys)
            {
                wanted[key] = new CornerRadius(0);
            }
        }

        if (_look.IsCompact)
        {
            foreach (var (key, size) in CompactSizes)
            {
                wanted[key] = size;
            }
        }

        return wanted;
    }

    private static Color ColorOf(string hex)
    {
        var number = uint.Parse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        var alpha = hex.Length == 7 ? byte.MaxValue : (byte)(number >> 24);
        return Color.FromArgb(alpha, (byte)(number >> 16), (byte)(number >> 8), (byte)number);
    }
}
