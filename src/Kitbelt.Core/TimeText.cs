namespace Kitbelt.Core;

/// <summary>Writes how long something takes, such as 1 day 2 hours or 45 minutes.</summary>
public static class TimeText
{
    public static string Of(int minutes)
    {
        (int Number, string Name)[] parts =
            [(minutes / 1440, "day"), (minutes / 60 % 24, "hour"), (minutes % 60, "minute")];

        return string.Join(' ', parts.Where(part => part.Number > 0).Select(part => Count(part.Number, part.Name)));
    }

    private static string Count(int number, string name) => number == 1 ? $"1 {name}" : $"{number} {name}s";
}
