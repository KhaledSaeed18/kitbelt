using Kitbelt.Core;
using Kitbelt.Native;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Kitbelt.Controls;

/// <summary>Everything about the look. Each choice shows at once.</summary>
public sealed partial class LookPanel : UserControl
{
    // Never saved. It only opens the box for a color.
    private static readonly LookChoice Own = new("own", "Your own");

    private bool _isFilling;

    public LookPanel()
    {
        InitializeComponent();
        Show();

        Loaded += (_, _) => App.Toolbox.LookChanged += Show;
        Unloaded += (_, _) => App.Toolbox.LookChanged -= Show;
    }

    private static LookSettings Look => App.Toolbox.Look;

    private void Show()
    {
        _isFilling = true;
        Fill(Mode, Core.Look.Modes, Look.Mode);
        Fill(Colors, Core.Look.Colors, Look.Colors);
        Fill(Corners, Core.Look.Corners, Look.Corners);
        Fill(Spacing, Core.Look.Spacings, Look.Spacing);
        FillFonts(TextFont, Look.Font);
        FillFonts(CodeFont, Look.CodeFont);
        FillAccent();
        ResetButton.Visibility = Look == new LookSettings { Others = Look.Others } ? Visibility.Collapsed : Visibility.Visible;
        _isFilling = false;
    }

    private static void Fill(ComboBox box, IReadOnlyList<LookChoice> choices, string value)
    {
        box.ItemsSource ??= choices;

        // A value that can't be used is as good as none.
        box.SelectedItem = Core.Look.Find(value, choices) ?? choices[0];
    }

    private void FillFonts(ComboBox box, string font)
    {
        var fonts = (IReadOnlyList<LookChoice>?)box.ItemsSource
            ?? [new("", "Automatic"), .. InstalledFonts.Names().Select(name => new LookChoice(name, name))];

        if (Core.Look.Find(font, fonts) is null)
        {
            fonts = [.. fonts, new(font, $"{font} (not installed)")];
            box.ItemsSource = null;
        }

        Fill(box, fonts, font);
    }

    private void FillAccent()
    {
        var isOwn = Look.Accent.Length > 0 && Core.Look.Find(Look.Accent, Core.Look.Accents) is null;

        // While someone types their own color, it may be one of the list for a moment.
        if (OwnAccent.FocusState != FocusState.Unfocused && OwnAccentPlace.Visibility == Visibility.Visible)
        {
            return;
        }

        Accent.ItemsSource ??= (LookChoice[])[.. Core.Look.Accents, Own];
        Accent.SelectedItem = isOwn ? Own : Core.Look.Find(Look.Accent, Core.Look.Accents);
        OwnAccent.Text = isOwn ? Look.Accent : "";
        OwnAccentPlace.Visibility = isOwn ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Choice_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_isFilling)
        {
            App.Toolbox.ChooseLook(Look with
            {
                Mode = ValueOf(Mode),
                Colors = ValueOf(Colors),
                Corners = ValueOf(Corners),
                Spacing = ValueOf(Spacing),
                Font = ValueOf(TextFont),
                CodeFont = ValueOf(CodeFont),
            });
        }
    }

    private static string ValueOf(ComboBox box) => ((LookChoice?)box.SelectedItem)?.Value ?? "";

    private void Accent_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isFilling)
        {
            return;
        }

        if (Equals(Accent.SelectedItem, Own))
        {
            // Nothing changes until there is a color.
            OwnAccentPlace.Visibility = Visibility.Visible;
            return;
        }

        App.Toolbox.ChooseLook(Look with { Accent = ValueOf(Accent) });
    }

    private void Accent_DropDownClosed(object? sender, object e)
    {
        if (Equals(Accent.SelectedItem, Own))
        {
            // The list takes the focus once more while it closes.
            DispatcherQueue.TryEnqueue(() => OwnAccent.Focus(FocusState.Programmatic));
        }
    }

    private void OwnAccent_TextChanged(object sender, TextChangedEventArgs e)
    {
        // It is raised a moment later, also when the text was filled in here.
        if (OwnAccent.Text.Trim() != Look.Accent && Rgb.FromHex(OwnAccent.Text) is not null)
        {
            App.Toolbox.ChooseLook(Look with { Accent = OwnAccent.Text.Trim() });
        }
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        App.Toolbox.ChooseLook(new LookSettings { Others = Look.Others });

        // The button is gone now.
        Mode.Focus(FocusState.Programmatic);
    }
}
