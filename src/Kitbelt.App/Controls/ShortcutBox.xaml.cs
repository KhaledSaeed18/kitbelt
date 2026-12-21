using Kitbelt.Core;
using Kitbelt.Native;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Kitbelt.Controls;

/// <summary>Takes a shortcut by pressing it. One that can't work is refused at once, with the reason.</summary>
public sealed partial class ShortcutBox : UserControl
{
    private Tool? _owner;
    private KeyCatcher? _catcher;

    public ShortcutBox()
    {
        InitializeComponent();
    }

    /// <summary>Raised when the user chose another one, or none.</summary>
    public event Action? Changed;

    public Shortcut? Value { get; private set; }

    /// <param name="owner">The tool it opens, or null for search.</param>
    public void Show(string header, Tool? owner, Shortcut? value)
    {
        Keys.Header = header;
        _owner = owner;
        Set(value);
    }

    private void Set(Shortcut? value)
    {
        Value = value;
        Keys.Text = value?.ToString() ?? "";
        ClearButton.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        Say(null);
    }

    private void Choose(Shortcut? value)
    {
        var isNew = value != Value;
        Set(value);

        if (isNew)
        {
            Changed?.Invoke();
        }
    }

    private void Try(Shortcut shortcut)
    {
        if (App.Toolbox.ObjectionTo(shortcut, _owner) is { } objection)
        {
            Say(objection);
        }
        else
        {
            Choose(shortcut);
        }
    }

    private void Say(string? problem)
    {
        Problem.Text = problem ?? "";
        Problem.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Keys_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Back or VirtualKey.Delete)
        {
            e.Handled = true;
            Choose(null);
        }
    }

    private void Keys_GotFocus(object sender, RoutedEventArgs e) => _catcher ??= new KeyCatcher(Catch);

    private void Keys_LostFocus(object sender, RoutedEventArgs e) => StopCatching();

    private void Box_Unloaded(object sender, RoutedEventArgs e) => StopCatching();

    private void StopCatching()
    {
        _catcher?.Dispose();
        _catcher = null;
    }

    private bool Catch(ShortcutModifiers modifiers, int key)
    {
        // The box keeps the focus of its window while the user is in another app.
        if (!MainWindow.IsInFront)
        {
            return false;
        }

        // Windows waits for the answer, so the work comes after it.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (Shortcut.From(modifiers, key) is { } shortcut)
            {
                Try(shortcut);
            }
            else
            {
                Say("Use a letter, a digit or F1 to F12 with the other keys.");
            }
        });

        return true;
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        Choose(null);

        // The button is gone now.
        Keys.Focus(FocusState.Programmatic);
    }
}
