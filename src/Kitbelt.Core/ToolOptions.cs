namespace Kitbelt.Core;

/// <summary>What the user chose for the options of each tool.</summary>
public sealed class ToolOptions
{
    private Dictionary<string, Dictionary<string, string>> _saved = [];

    /// <summary>Raised when the user chooses something, here or in the settings file.</summary>
    public event Action? Changed;

    /// <summary>What to save: only choices that differ from the default.</summary>
    public Dictionary<string, Dictionary<string, string>> Saved => _saved;

    /// <summary>Takes over what was saved.</summary>
    public void Restore(Dictionary<string, Dictionary<string, string>> saved)
    {
        _saved = saved;
        Changed?.Invoke();
    }

    /// <summary>The choice for every option of a tool. A saved one that doesn't exist counts as the default.</summary>
    public IReadOnlyDictionary<string, string> Of(TextTool tool) =>
        tool.Options.ToDictionary(option => option.Id, option => Find(tool, option) ?? option.Choices[0]);

    public void Choose(TextTool tool, ToolOption option, string choice)
    {
        // A copy, because the old one may be what the settings still hold.
        var saved = _saved.ToDictionary(entry => entry.Key, entry => new Dictionary<string, string>(entry.Value));
        var options = saved.GetValueOrDefault(tool.Id) ?? [];

        if (choice == option.Choices[0])
        {
            options.Remove(option.Id);
        }
        else
        {
            options[option.Id] = choice;
        }

        saved.Remove(tool.Id);

        if (options.Count > 0)
        {
            saved[tool.Id] = options;
        }

        _saved = saved;
        Changed?.Invoke();
    }

    private string? Find(TextTool tool, ToolOption option) =>
        _saved.GetValueOrDefault(tool.Id)?.GetValueOrDefault(option.Id) is { } saved
            ? option.Choices.FirstOrDefault(choice => choice.Equals(saved, StringComparison.OrdinalIgnoreCase))
            : null;
}
