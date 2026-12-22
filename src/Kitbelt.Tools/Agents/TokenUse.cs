using System.Globalization;

namespace Kitbelt.Tools.Agents;

/// <summary>How many tokens an agent used.</summary>
/// <param name="In">What the model read for the first time.</param>
/// <param name="Out">What it wrote, with its thinking.</param>
/// <param name="Cached">What it had read before and got from the cache. It is by far the most, and the cheapest.</param>
internal readonly record struct TokenUse(long In, long Out, long Cached)
{
    /// <summary>What was new. The cache would hide everything else.</summary>
    public long New => In + Out;

    public static TokenUse operator +(TokenUse one, TokenUse other) =>
        new(one.In + other.In, one.Out + other.Out, one.Cached + other.Cached);

    /// <summary>Such as 950, 8.2K, 310K or 1.5M.</summary>
    public static string Short(long count)
    {
        var (value, unit) = ((double)count, 0);

        // 999,600 is 1M and not 1000K.
        while (Math.Round(value) >= 1000 && unit < 4)
        {
            value /= 1000;
            unit++;
        }

        return value.ToString(unit > 0 && value < 9.95 ? "0.#" : "0", CultureInfo.InvariantCulture) + " KMBT"[unit].ToString().Trim();
    }
}

/// <summary>One answer of a model.</summary>
/// <param name="Id">The same answer can be in a log several times, and in the log of another session.</param>
/// <param name="Folder">Where its session was started.</param>
internal sealed record AgentAnswer(string Id, string Agent, string? Folder, DateTime Time, TokenUse Use);
