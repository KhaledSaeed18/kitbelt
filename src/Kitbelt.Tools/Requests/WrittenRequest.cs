namespace Kitbelt.Tools.Requests;

/// <summary>An HTTP request, as the user wrote it.</summary>
internal sealed record WrittenRequest(string Method, string Address, IReadOnlyList<KeyValuePair<string, string>> Headers, string? Body)
{
    /// <summary>What stands behind ### in a file with several of them.</summary>
    public string? Name { get; init; }

    /// <summary>The body, when it has to stay byte for byte.</summary>
    public byte[]? Bytes { get; init; }

    /// <summary>The value of a header, or null.</summary>
    public string? this[string header] => Headers.FirstOrDefault(one => one.Key.Equals(header, StringComparison.OrdinalIgnoreCase)).Value;
}

/// <param name="position">Where the mistake is, counted in characters.</param>
internal sealed class RequestMistake(string message, int position) : Exception(message)
{
    public int Position => position;

    public bool InField { get; init; }
}
