using System.Globalization;
using System.Numerics;

namespace Kitbelt.Tools.Calculate;

/// <summary>A number as a fraction, so that 0.1 + 0.2 is 0.3, and a third of 3 is 1.</summary>
internal sealed class Exact : IEquatable<Exact>
{
    /// <summary>About 2,400 digits. Without a limit, 9^9^9 would take all the memory there is.</summary>
    private const int MostBits = 8192;

    private const int Digits = 15;

    public static readonly Exact Zero = new(0);
    public static readonly Exact One = new(1);
    public static readonly Exact Pi = Decimal("3.14159265358979323846264338327950288");

    private readonly BigInteger _top;
    private readonly BigInteger _bottom;

    /// <exception cref="DivideByZeroException">The lower number is 0.</exception>
    /// <exception cref="OverflowException">It has more digits than Kitbelt calculates with.</exception>
    public Exact(BigInteger top, BigInteger bottom)
    {
        if (bottom.IsZero)
        {
            throw new DivideByZeroException();
        }

        var shared = BigInteger.GreatestCommonDivisor(top, bottom) * bottom.Sign;
        _top = top / shared;
        _bottom = bottom / shared;

        if (_top.GetBitLength() > MostBits || _bottom.GetBitLength() > MostBits)
        {
            throw new OverflowException();
        }
    }

    public Exact(BigInteger whole)
        : this(whole, BigInteger.One)
    {
    }

    public bool IsZero => _top.IsZero;

    public bool IsNegative => _top.Sign < 0;

    public bool IsWhole => _bottom.IsOne;

    /// <param name="text">Digits with at most one dot.</param>
    /// <param name="exponent">How many places the dot moves to the right.</param>
    public static Exact Decimal(string text, int exponent = 0)
    {
        var dot = text.IndexOf('.');
        var digits = dot < 0 ? text : text.Remove(dot, 1);
        var places = exponent - (dot < 0 ? 0 : digits.Length - dot);

        if (Math.Abs((long)places) > MostBits)
        {
            throw new OverflowException();
        }

        var whole = BigInteger.Parse(digits, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        return places >= 0 ? new(whole * BigInteger.Pow(10, places)) : new(whole, BigInteger.Pow(10, -places));
    }

    public static Exact operator +(Exact a, Exact b) => new((a._top * b._bottom) + (b._top * a._bottom), a._bottom * b._bottom);

    public static Exact operator -(Exact a, Exact b) => a + -b;

    public static Exact operator -(Exact a) => new(-a._top, a._bottom);

    public static Exact operator *(Exact a, Exact b) => new(a._top * b._top, a._bottom * b._bottom);

    public static Exact operator /(Exact a, Exact b) => new(a._top * b._bottom, a._bottom * b._top);

    /// <summary>What is left, with the sign of the first number, as in most languages.</summary>
    public static Exact operator %(Exact a, Exact b) => a - (b * new Exact((a / b).Cut()));

    public BigInteger Cut() => BigInteger.Divide(_top, _bottom);

    public Exact Floor() => new(IsWhole || !IsNegative ? Cut() : Cut() - 1);

    /// <summary>The closest whole number. A half goes away from zero, as people learn it.</summary>
    public Exact Round() => new(((BigInteger.Abs(_top) * 2) + _bottom) / (_bottom * 2) * _top.Sign);

    /// <exception cref="ArithmeticException">There is no such number, such as the root of -1.</exception>
    public Exact Power(Exact exponent)
    {
        if (!exponent.IsWhole)
        {
            return exponent._bottom == 2 ? Power(new Exact(exponent._top)).Root()
                : Close(Math.Pow(ToDouble(), exponent.ToDouble()));
        }

        var isOne = IsWhole && BigInteger.Abs(_top).IsOne;

        if (IsZero || isOne)
        {
            return exponent.IsZero ? One
                : IsZero ? (exponent.IsNegative ? throw new DivideByZeroException() : Zero)
                : exponent._top.IsEven ? One : this;
        }

        var times = BigInteger.Abs(exponent._top);

        // Looked at first, because the power itself would already take too long.
        if (times > MostBits || times * (Math.Max(_top.GetBitLength(), _bottom.GetBitLength()) - 1) > MostBits)
        {
            throw new OverflowException();
        }

        var top = BigInteger.Pow(_top, (int)times);
        var bottom = BigInteger.Pow(_bottom, (int)times);
        return exponent.IsNegative ? new(bottom, top) : new(top, bottom);
    }

    /// <inheritdoc cref="Power"/>
    public Exact Root()
    {
        if (IsNegative)
        {
            throw new ArithmeticException();
        }

        var square = _top * _bottom;
        var root = Root(square);

        if (root * root == square)
        {
            return new(root, _bottom);
        }

        var more = BigInteger.Pow(10, Digits + 5);
        return new(Root(square * more * more), _bottom * more);
    }

    /// <summary>The result of something that has no exact one, such as a logarithm.</summary>
    /// <inheritdoc cref="Power"/>
    public Exact Through(Func<double, double> function) => Close(function(ToDouble()));

    /// <summary>All digits, or as many as are worth reading.</summary>
    public (string Text, bool IsRounded) Write()
    {
        if (IsWhole)
        {
            return (_top.ToString(CultureInfo.InvariantCulture), false);
        }

        var whole = BigInteger.Abs(Cut());
        var digits = whole.IsZero ? 0 : whole.ToString(CultureInfo.InvariantCulture).Length;

        // Zeros after the dot don't count, or nothing would be left of a very small number.
        var zeros = whole.IsZero ? Math.Max(0, (int)Math.Floor(BigInteger.Log10(_bottom) - BigInteger.Log10(BigInteger.Abs(_top)))) : 0;

        var (number, exponent) = zeros > Digits
            ? ((this * new Exact(BigInteger.Pow(10, zeros + 1))).Write(Digits - 1), -zeros - 1)
            : (Write(Math.Max(2, Digits - digits + zeros)), 0);

        return (exponent == 0 ? number : $"{number}e{exponent}", !Decimal(number, exponent).Equals(this));
    }

    /// <summary>Rounded to so many places, without zeros at the end.</summary>
    public string Write(int places)
    {
        var scaled = (this * new Exact(BigInteger.Pow(10, places))).Round()._top;
        var digits = BigInteger.Abs(scaled).ToString(CultureInfo.InvariantCulture).PadLeft(places + 1, '0');
        var text = places == 0 ? digits : $"{digits[..^places]}.{digits[^places..]}".TrimEnd('0').TrimEnd('.');

        return scaled.Sign < 0 ? "-" + text : text;
    }

    public bool Equals(Exact? other) => other is not null && _top == other._top && _bottom == other._bottom;

    public override bool Equals(object? obj) => Equals(obj as Exact);

    public override int GetHashCode() => HashCode.Combine(_top, _bottom);

    private double ToDouble()
    {
        // Both are made shorter by as much, or the longer one would be infinite.
        const int longest = 1000;
        var extra = (int)Math.Max(0, Math.Max(_top.GetBitLength(), _bottom.GetBitLength()) - longest);
        return (double)(_top >> extra) / (double)(_bottom >> extra);
    }

    private static Exact Close(double number) =>
        double.IsNaN(number) ? throw new ArithmeticException()
        : double.IsInfinity(number) ? throw new OverflowException()
        : number.ToString("E" + (Digits - 1), CultureInfo.InvariantCulture).Split('E') is [var digits, var exponent]
            ? Decimal(digits, int.Parse(exponent, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture))
            : throw new ArithmeticException();

    /// <summary>The whole part of a square root, by the method of Newton.</summary>
    private static BigInteger Root(BigInteger square)
    {
        if (square.IsZero)
        {
            return square;
        }

        var root = BigInteger.One << (int)((square.GetBitLength() + 1) / 2);

        while (true)
        {
            var next = (root + (square / root)) >> 1;

            if (next >= root)
            {
                return root;
            }

            root = next;
        }
    }
}
