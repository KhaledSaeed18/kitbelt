namespace Kitbelt.Core;

/// <summary>What a background tool returns when it has something to tell while it is on.</summary>
public interface IReminder : IDisposable
{
    /// <summary>What to tell now, or null. Called every few seconds, and never on the thread of the window.</summary>
    Alert? Ask();

    /// <summary>When it tells something next, in a few words.</summary>
    string Describe();
}
