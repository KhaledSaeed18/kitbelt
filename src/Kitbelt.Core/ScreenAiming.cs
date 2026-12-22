namespace Kitbelt.Core;

/// <summary>Whether the user aims with a screen tool right now, so nothing else should be at the pointer.</summary>
public static class ScreenAiming
{
    // Read by threads that aren't the one of the window.
    private static volatile bool _isOn;

    public static bool IsOn
    {
        get => _isOn;
        set => _isOn = value;
    }
}
