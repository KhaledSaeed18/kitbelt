using Kitbelt.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Kitbelt.Controls;

/// <summary>A window to write a text and give it a name.</summary>
public sealed partial class TextDialog : ContentDialog
{
    private const double MostWidth = 480;
    private const double MostHeight = 280;

    // What the window needs around the boxes, so that all of it fits on a small one.
    private const double WidthAround = 72;
    private const double HeightAround = 340;

    private readonly TextDraft _draft;
    private readonly string _firstText;
    private bool _isWarned;

    public TextDialog(TextDraft draft, XamlRoot root)
    {
        InitializeComponent();
        RequestedTheme = App.Appearance.Mode;
        XamlRoot = root;

        _draft = draft;
        Title = draft.Title;
        PrimaryButtonText = draft.SaveName;
        TextName.Header = draft.NameTitle;
        TextName.Text = draft.Name;
        TextName.PlaceholderText = draft.NameHint;
        Written.PlaceholderText = draft.TextHint;

        TextName.Visibility = draft.CanBeNamed ? Visibility.Visible : Visibility.Collapsed;
        TextHeader.Text = draft.LineName ?? draft.TextName;
        AutomationProperties.SetName(Written, TextHeader.Text);
        Written.AcceptsReturn = draft.LineName is null;

        Written.Text = draft.Text;
        // The box ends lines in its own way.
        _firstText = Written.Text;

        Fit();
        root.Changed += Root_Changed;
        Closed += (_, _) => root.Changed -= Root_Changed;

        // The text is what gets pasted or changed. The name is one step back.
        if (draft.LineName is null)
        {
            // After a key, the window gives the focus to its first box, whatever is asked for. So it isn't one yet.
            TextName.IsTabStop = false;
            Written.GotFocus += (_, _) => TextName.IsTabStop = true;
            Opened += (_, _) => Written.Focus(FocusState.Programmatic);
        }
        else
        {
            Opened += (_, _) => TextName.Focus(FocusState.Programmatic);
        }

        TextName.TextChanged += (_, _) => Forget();
        Written.TextChanged += (_, _) => Forget();
    }

    public bool IsSaved { get; private set; }

    private void Root_Changed(XamlRoot sender, XamlRootChangedEventArgs args) => Fit();

    private void Fit()
    {
        Boxes.Width = Math.Clamp(XamlRoot.Size.Width - WidthAround, 240, MostWidth);

        if (_draft.LineName is null)
        {
            Written.Height = Math.Clamp(XamlRoot.Size.Height - HeightAround, 96, MostHeight);
        }
    }

    private async void Save_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        // Windows may ask for an administrator first, and until then the window mustn't look frozen.
        var wait = args.GetDeferral();
        var (name, text) = (TextName.Text, Written.Text);
        IsPrimaryButtonEnabled = false;

        try
        {
            if (await Task.Run(() => _draft.Save(name, text)) is { } problem)
            {
                args.Cancel = true;
                Tell(problem);
            }
            else
            {
                IsSaved = true;
            }
        }
        catch (Exception problem)
        {
            args.Cancel = true;
            Tell($"That didn't work. {problem.Message}");
        }
        finally
        {
            IsPrimaryButtonEnabled = true;
            wait.Complete();
        }
    }

    /// <summary>Esc is pressed quickly, and a long text would be gone.</summary>
    private void Dialog_Closing(ContentDialog sender, ContentDialogClosingEventArgs args)
    {
        if (args.Result == ContentDialogResult.None && !_isWarned && (Written.Text != _firstText || TextName.Text != _draft.Name))
        {
            args.Cancel = true;
            Tell("This isn't saved yet. Cancel again to throw it away.");
            _isWarned = true;
        }
    }

    private void Tell(string message)
    {
        Problem.Text = message;
        Problem.Visibility = Visibility.Visible;
    }

    private void Forget()
    {
        _isWarned = false;
        Problem.Visibility = Visibility.Collapsed;
    }
}
