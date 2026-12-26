namespace Kitbelt.Tools.Calculate;

internal enum UnitKind
{
    Data,
    Time,
    Length,
    Weight,
    Temperature,
}

/// <param name="Size">How many of the smallest one it is, or of one kelvin.</param>
internal sealed record Unit(string Name, UnitKind Kind, Exact Size, params string[] OtherNames)
{
    private static readonly Exact Inch = Exact.Decimal("0.0254");
    private static readonly Exact Pound = Exact.Decimal("453.59237");

    // As in CSS: 96 pixels are an inch, and a rem is what browsers start with.
    public static readonly Unit Pixels = new("px", UnitKind.Length, Inch / Whole(96), "pixel", "pixels");
    public static readonly Unit Rem = new("rem", UnitKind.Length, Inch / Whole(6), "em");
    public static readonly Unit Inches = new("in", UnitKind.Length, Inch, "inch", "inches");
    public static readonly Unit Seconds = new("s", UnitKind.Time, Exact.One, "sec", "secs", "second", "seconds");
    public static readonly Unit Minutes = new("min", UnitKind.Time, Whole(60), "mins", "minute", "minutes");
    public static readonly Unit Hours = new("h", UnitKind.Time, Whole(3600), "hr", "hrs", "hour", "hours");
    public static readonly Unit Days = new("d", UnitKind.Time, Whole(86400), "day", "days");
    public static readonly Unit Celsius = new("°C", UnitKind.Temperature, Exact.One, "C", "celsius") { Zero = Exact.Decimal("273.15") };

    // When capital letters don't fit, the first one counts, so mb is a megabyte.
    private static readonly Unit[] All =
    [
        new("B", UnitKind.Data, Whole(8), "byte", "bytes"),
        .. Bytes("kB", "KiB", 1, "kilobyte"),
        .. Bytes("MB", "MiB", 2, "megabyte"),
        .. Bytes("GB", "GiB", 3, "gigabyte"),
        .. Bytes("TB", "TiB", 4, "terabyte"),
        .. Bytes("PB", "PiB", 5, "petabyte"),
        new("bit", UnitKind.Data, Exact.One, "bits"),
        new("kbit", UnitKind.Data, Whole(1000), "Kb", "kilobit", "kilobits"),
        new("Mbit", UnitKind.Data, Whole(1000).Power(Whole(2)), "Mb", "megabit", "megabits"),
        new("Gbit", UnitKind.Data, Whole(1000).Power(Whole(3)), "Gb", "gigabit", "gigabits"),
        new("ns", UnitKind.Time, Exact.Decimal("1", -9), "nanosecond", "nanoseconds"),
        new("µs", UnitKind.Time, Exact.Decimal("1", -6), "us", "μs", "microsecond", "microseconds"),
        new("ms", UnitKind.Time, Exact.Decimal("1", -3), "millisecond", "milliseconds"),
        Seconds,
        Minutes,
        Hours,
        Days,
        new("weeks", UnitKind.Time, Whole(604800), "week", "wk"),
        Pixels,
        Rem,
        new("pt", UnitKind.Length, Inch / Whole(72), "point", "points"),
        new("mm", UnitKind.Length, Exact.Decimal("0.001"), "millimeter", "millimeters"),
        new("cm", UnitKind.Length, Exact.Decimal("0.01"), "centimeter", "centimeters"),
        new("m", UnitKind.Length, Exact.One, "meter", "meters"),
        new("km", UnitKind.Length, Whole(1000), "kilometer", "kilometers"),
        Inches,
        new("ft", UnitKind.Length, Exact.Decimal("0.3048"), "foot", "feet"),
        new("yd", UnitKind.Length, Exact.Decimal("0.9144"), "yard", "yards"),
        new("mi", UnitKind.Length, Exact.Decimal("1609.344"), "mile", "miles"),
        new("mg", UnitKind.Weight, Exact.Decimal("0.001"), "milligram", "milligrams"),
        new("g", UnitKind.Weight, Exact.One, "gram", "grams"),
        new("kg", UnitKind.Weight, Whole(1000), "kilogram", "kilograms", "kilo", "kilos"),
        new("t", UnitKind.Weight, Whole(1_000_000), "ton", "tons", "tonne", "tonnes"),
        new("oz", UnitKind.Weight, Pound / Whole(16), "ounce", "ounces"),
        new("lb", UnitKind.Weight, Pound, "lbs", "pound", "pounds"),
        Celsius,
        new("°F", UnitKind.Temperature, new(5, 9), "F", "fahrenheit") { Zero = Exact.Decimal("459.67") * new Exact(5, 9) },
        new("K", UnitKind.Temperature, Exact.One, "kelvin"),
    ];

    /// <summary>Where a scale of temperature starts, in kelvins.</summary>
    public Exact Zero { get; init; } = Exact.Zero;

    /// <summary>The unit of 1,000 for one of 1,024, and the other way around.</summary>
    public Unit? Other => Kind != UnitKind.Data || Name.Length < 2 || !Name.EndsWith('B') ? null
        : Find(Name.EndsWith("iB", StringComparison.Ordinal) ? $"{Name[0]}B" : $"{char.ToUpperInvariant(Name[0])}iB");

    public static Unit? Find(string name) =>
        All.FirstOrDefault(unit => unit.Name == name || unit.OtherNames.Contains(name))
        // A single letter means something else as a capital, such as K.
        ?? (name.Length < 2 ? null : All.FirstOrDefault(unit =>
            unit.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || unit.OtherNames.Contains(name, StringComparer.OrdinalIgnoreCase)));

    private static Unit[] Bytes(string name, string other, int power, string word) =>
    [
        new(name, UnitKind.Data, Whole(8) * Whole(1000).Power(Whole(power)), word, word + "s"),
        new(other, UnitKind.Data, Whole(8) * Whole(1024).Power(Whole(power))),
    ];

    private static Exact Whole(int number) => new(number);
}
