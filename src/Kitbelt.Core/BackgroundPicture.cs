namespace Kitbelt.Core;

/// <summary>The image a background tool works with. It is only in memory, and gone when Kitbelt quits.</summary>
/// <param name="name">The heading above it.</param>
/// <param name="hint">What to do while there is none.</param>
public sealed class BackgroundPicture(string name, string hint)
{
    private volatile Picture? _value;

    public event Action? Changed;

    public string Name { get; } = name;

    public string Hint { get; } = hint;

    public Picture? Value => _value;

    public void Use(Picture picture)
    {
        _value = picture;
        Changed?.Invoke();
    }
}
