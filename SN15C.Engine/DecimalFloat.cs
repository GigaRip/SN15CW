// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN15C.Engine;

/// <summary>
/// An HP-15C number: ±d.ddddddddd × 10^exponent, with a ten-digit mantissa and a
/// two-digit exponent. Arithmetic is exact decimal, rounded half-up to ten digits,
/// not IEEE binary.
/// </summary>
/// <param name="Negative">The sign.</param>
/// <param name="Mantissa">Zero, or ten digits in 1_000_000_000...9_999_999_999.</param>
/// <param name="Exponent">Power of ten of the leading mantissa digit, -99...99.</param>
public readonly record struct DecimalFloat(bool Negative, ulong Mantissa, int Exponent)
{
    /// <summary>
    /// The sign, digits and exponent. The record's own text would list every property,
    /// and the ones that are themselves numbers would never end.
    /// </summary>
    public override string ToString() => $"{(Negative ? "-" : "")}{Mantissa}e{Exponent}";

    public static readonly DecimalFloat Zero = default;
    public static readonly DecimalFloat One = new(false, 1_000_000_000, 0);
    public static readonly DecimalFloat Pi = new(false, 3_141_592_654, 0);
    public static readonly DecimalFloat Largest = new(false, 9_999_999_999, 99);

    /// <summary>A whole number.</summary>
    public static DecimalFloat FromInt(long value) =>
        Make(value < 0, (UInt128)(ulong)Math.Abs(value), 0).Value;

    public bool IsZero => Mantissa == 0;

    public DecimalFloat Negated => IsZero ? this : new DecimalFloat(!Negative, Mantissa, Exponent);

    public DecimalFloat Magnitude => new(false, Mantissa, Exponent);

    /// <summary>-1, 0 or 1.</summary>
    public int Sign => IsZero ? 0 : (Negative ? -1 : 1);

    public static UInt128 Pow10(int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        UInt128 result = 1u;
        for (var i = 0; i < n; i++) result *= 10u;
        return result;
    }

    /// <summary>
    /// Rounds <c>coefficient × 10^scale</c> to ten digits. Overflow clamps to
    /// ±9.999999999 × 10^99; underflow becomes zero.
    /// </summary>
    public static (DecimalFloat Value, bool Overflow) Make(bool negative, UInt128 coefficient, int scale)
    {
        if (coefficient == 0u) return (Zero, false);
        var count = 0;
        for (var probe = coefficient; probe != 0u; probe /= 10u) count++;
        if (count > 10)
        {
            var divisor = Pow10(count - 10);
            var remainder = coefficient % divisor;
            coefficient /= divisor;
            if (remainder * 2u >= divisor) coefficient += 1u;
            scale += count - 10;
            if (coefficient == Pow10(10))
            {
                coefficient /= 10u;
                scale += 1;
            }
        }
        else if (count < 10)
        {
            coefficient *= Pow10(10 - count);
            scale -= 10 - count;
        }
        var exponent = scale + 9;
        if (exponent > 99) return (new DecimalFloat(negative, 9_999_999_999, 99), true);
        if (exponent < -99) return (Zero, false);
        return (new DecimalFloat(negative, (ulong)coefficient, exponent), false);
    }

    // ---- Arithmetic ----

    public static (DecimalFloat Value, bool Overflow) Add(DecimalFloat a, DecimalFloat b)
    {
        if (a.IsZero) return (b, false);
        if (b.IsZero) return (a, false);
        var (big, small) = a.Exponent >= b.Exponent ? (a, b) : (b, a);
        var gap = big.Exponent - small.Exponent;
        // Beyond this the smaller operand cannot reach the rounding digit.
        if (gap > 20) return (big, false);
        var bigCoefficient = (UInt128)big.Mantissa * Pow10(gap);
        var smallCoefficient = (UInt128)small.Mantissa;
        var scale = small.Exponent - 9;
        if (big.Negative == small.Negative)
            return Make(big.Negative, bigCoefficient + smallCoefficient, scale);
        if (bigCoefficient >= smallCoefficient)
            return Make(big.Negative, bigCoefficient - smallCoefficient, scale);
        return Make(small.Negative, smallCoefficient - bigCoefficient, scale);
    }

    public static (DecimalFloat Value, bool Overflow) Subtract(DecimalFloat a, DecimalFloat b) => Add(a, b.Negated);

    public static (DecimalFloat Value, bool Overflow) Multiply(DecimalFloat a, DecimalFloat b) =>
        Make(a.Negative != b.Negative, (UInt128)a.Mantissa * (UInt128)b.Mantissa, a.Exponent + b.Exponent - 18);

    /// <summary>Returns null when dividing by zero.</summary>
    public static (DecimalFloat Value, bool Overflow)? Divide(DecimalFloat a, DecimalFloat b)
    {
        if (b.IsZero) return null;
        return Make(
            a.Negative != b.Negative,
            (UInt128)a.Mantissa * Pow10(20) / (UInt128)b.Mantissa,
            a.Exponent - b.Exponent - 20);
    }

    /// <summary>The whole-number square root of a value, found from a floating-point estimate.</summary>
    internal static UInt128 IntegerSquareRoot(UInt128 value)
    {
        var root = (UInt128)Math.Sqrt((double)value);
        while (root * root > value) root -= 1u;
        while ((root + 1u) * (root + 1u) <= value) root += 1u;
        return root;
    }

    /// <summary>Returns null for a negative argument.</summary>
    public DecimalFloat? SquareRoot()
    {
        if (Negative) return null;
        if (IsZero) return Zero;
        var coefficient = (UInt128)Mantissa;
        var scale = Exponent - 9;
        if (scale % 2 != 0)
        {
            coefficient *= 10u;
            scale -= 1;
        }
        coefficient *= Pow10(20);
        return Make(false, IntegerSquareRoot(coefficient), scale / 2 - 10).Value;
    }

    /// <summary>-1, 0 or 1 as <paramref name="a"/> is less than, equal to or greater than <paramref name="b"/>.</summary>
    public static int Compare(DecimalFloat a, DecimalFloat b)
    {
        if (a.Sign != b.Sign) return a.Sign < b.Sign ? -1 : 1;
        if (a.IsZero) return 0;
        int larger;
        if (a.Exponent != b.Exponent) larger = a.Exponent > b.Exponent ? 1 : -1;
        else if (a.Mantissa != b.Mantissa) larger = a.Mantissa > b.Mantissa ? 1 : -1;
        else return 0;
        return a.Negative ? -larger : larger;
    }

    // ---- Parts ----

    /// <summary>The whole part, keeping the sign.</summary>
    public DecimalFloat IntegerPart
    {
        get
        {
            if (Exponent < 0) return Zero;
            if (Exponent >= 9) return this;
            var unit = (ulong)Pow10(9 - Exponent);
            return new DecimalFloat(Negative, Mantissa / unit * unit, Exponent);
        }
    }

    /// <summary>What is left after the whole part is taken away, keeping the sign.</summary>
    public DecimalFloat FractionalPart => Subtract(this, IntegerPart).Value;

    public bool IsInteger => FractionalPart.IsZero;

    /// <summary>The whole part of the magnitude, or null if it is too large for a 64-bit integer.</summary>
    public long? IntegerMagnitude
    {
        get
        {
            if (Exponent < 0) return 0;
            if (Exponent > 17) return null;
            if (Exponent <= 9) return (long)(Mantissa / (ulong)Pow10(9 - Exponent));
            return (long)((UInt128)Mantissa * Pow10(Exponent - 9));
        }
    }

    /// <summary>The whole part with its sign, or null if it is too large for a 64-bit integer.</summary>
    public long? IntegerValue => IntegerMagnitude is { } size ? (Negative ? -size : size) : null;

    /// <summary>The mantissa's ten digits rounded to <paramref name="digits"/> significant ones.</summary>
    public DecimalFloat RoundedToSignificantDigits(int digits)
    {
        if (IsZero || digits >= 10) return this;
        var unit = (ulong)Pow10(10 - Math.Max(digits, 1));
        var rounded = (Mantissa + unit / 2) / unit * unit;
        return Make(Negative, rounded, Exponent - 9).Value;
    }

    /// <summary>Rounded to <paramref name="places"/> digits after the decimal point.</summary>
    public DecimalFloat RoundedToDecimalPlaces(int places)
    {
        if (IsZero) return this;
        var digits = Exponent + 1 + places;
        if (digits >= 10) return this;
        if (digits < 0) return Zero;
        if (digits == 0)
        {
            // Only the digit before the first one can come out of the rounding.
            return Mantissa >= 5_000_000_000 ? new DecimalFloat(Negative, 1_000_000_000, Exponent + 1) : Zero;
        }
        return RoundedToSignificantDigits(digits);
    }

    // ---- Conversion ----

    public DD ToDD()
    {
        if (IsZero) return DD.Zero;
        var coefficient = new DD((double)Mantissa);
        var power = Exponent - 9;
        var size = power >= 0 ? coefficient * DD.PowersOfTen[power] : coefficient / DD.PowersOfTen[-power];
        return Negative ? size.Negated : size;
    }

    public double ToDouble() => ToDD().Hi;

    /// <summary>
    /// The ten-digit number nearest to <paramref name="value"/>. Past the largest number it is the
    /// largest number, with the overflow flag set; too small to hold, it is zero.
    /// </summary>
    public static (DecimalFloat Value, bool Overflow) Rounded(DD value)
    {
        if (double.IsNaN(value.Hi)) return (Zero, false);
        if (value.Hi == 0) return (Zero, false);
        var negative = value.Hi < 0;
        var largest = new DecimalFloat(negative, 9_999_999_999, 99);
        if (!double.IsFinite(value.Hi)) return (largest, true);
        var size = value.Magnitude;
        var exponent = (int)Math.Floor(Math.Log10(size.Hi));
        if (exponent > 110) return (largest, true);
        if (exponent < -110) return (Zero, false);

        DD Scaled(int e)
        {
            var power = e - 9;
            return power >= 0 ? size / DD.PowersOfTen[power] : size * DD.PowersOfTen[-power];
        }

        var digits = Scaled(exponent);
        if (digits < new DD(1e9))
        {
            exponent -= 1;
            digits = Scaled(exponent);
        }
        else if (!(digits < new DD(1e10)))
        {
            exponent += 1;
            digits = Scaled(exponent);
        }
        var whole = Math.Round(digits.Hi, MidpointRounding.AwayFromZero);
        var fraction = (digits.Hi - whole) + digits.Lo;
        if (fraction >= 0.5) whole += 1;
        else if (fraction < -0.5) whole -= 1;
        return Make(negative, (UInt128)whole, exponent - 9);
    }

    public static (DecimalFloat Value, bool Overflow) Rounded(double value) => Rounded(new DD(value));

    // ---- Display ----

    public enum Format
    {
        Fix, Sci, Eng,
    }

    /// <summary>LCD cells for the number in FIX, SCI or ENG with <paramref name="places"/> digits.</summary>
    public LcdCell[] Cells(Format format, int places)
    {
        switch (format)
        {
            case Format.Fix:
                if (FixedParts(places) is { } fixedParts)
                    return Layout(Negative, fixedParts.Integer, fixedParts.Fraction, null);
                return ScientificCells(places);
            case Format.Sci:
                return ScientificCells(places);
            default:
                return EngineeringCells(places);
        }
    }

    /// <summary>
    /// The number rounded for FIX, or null if it needs an exponent: too large for the
    /// display, or so small that every digit shown would be zero.
    /// </summary>
    private (string Integer, string Fraction)? FixedParts(int places)
    {
        if (IsZero) return ("0", new string('0', places));
        if (Exponent >= 10) return null;
        places = Math.Min(places, 10 - Math.Max(Exponent + 1, 1));
        var drop = 9 - Exponent - places;
        if (drop > 10) return null;
        var divisor = (ulong)Pow10(drop);
        var rounded = (Mantissa + divisor / 2) / divisor;
        if (rounded == 0) return null;
        var text = rounded.ToString();
        if (text.Length > 10)
        {
            if (places <= 0) return null;
            text = text[..^1];
            places -= 1;
        }
        if (text.Length < places + 1) text = new string('0', places + 1 - text.Length) + text;
        return (text[..^places], text[^places..]);
    }

    /// <summary>Scientific notation rounds to <paramref name="places"/> decimals but has room to show only six.</summary>
    private LcdCell[] ScientificCells(int places)
    {
        if (IsZero)
            return Layout(false, "0", new string('0', Math.Min(places, 6)), (false, "00"));
        var (digits, exponent, unrounded) = RoundedMantissa(places + 1);
        var text = Padded(digits, 10);
        var shown = unrounded ? 6 : Math.Min(places, 6);
        return Layout(
            Negative, text[..1], text.Substring(1, Math.Min(shown, text.Length - 1)),
            (exponent < 0, Padded((ulong)Math.Abs(exponent), 2)));
    }

    /// <summary>Engineering notation shows <paramref name="places"/> digits after the first, with the exponent a multiple of three.</summary>
    private LcdCell[] EngineeringCells(int places)
    {
        if (IsZero)
            return Layout(false, "0", new string('0', Math.Min(places, 6)), (false, "00"));
        var (digits, exponent, unrounded) = RoundedMantissa(places + 1);
        var text = Padded(digits, 10);
        // Floor division, so that negative exponents also step down to a multiple of three.
        var shown = exponent - ((exponent % 3) + 3) % 3;
        var integerDigits = exponent - shown + 1;
        var total = unrounded ? 7 : Math.Min(Math.Max(places + 1, integerDigits), 7);
        return Layout(
            Negative, text[..integerDigits], text.Substring(integerDigits, total - integerDigits),
            (shown < 0, Padded((ulong)Math.Abs(shown), 2)));
    }

    /// <summary>
    /// The mantissa rounded to a number of significant digits, with the exponent that
    /// goes with it. A number that would round up out of range is left unrounded, and is
    /// then shown with all seven digits the display has room for.
    /// </summary>
    private (ulong Digits, int Exponent, bool Unrounded) RoundedMantissa(int significantDigits)
    {
        var count = Math.Min(Math.Max(significantDigits, 1), 10);
        var unit = (ulong)Pow10(10 - count);
        var digits = (Mantissa + unit / 2) / unit * unit;
        var exponent = Exponent;
        if (digits >= 10_000_000_000)
        {
            if (exponent == 99) return (Mantissa, exponent, true);
            digits /= 10;
            exponent += 1;
        }
        return (digits, exponent, false);
    }

    public static string Padded(ulong value, int width) => value.ToString().PadLeft(width, '0');

    /// <summary>Left-justified mantissa with digit separators, plus an optional exponent in the last three cells.</summary>
    public static LcdCell[] Layout(
        bool negative, string integer, string fraction, (bool Negative, string Digits)? exponent, bool showsPoint = true)
    {
        var cells = Lcd.BlankCells();
        if (negative) cells[0].Char = '-';
        var last = exponent == null ? 10 : 7;
        var position = 1;
        for (var index = 0; index < integer.Length && position <= last; index++)
        {
            cells[position].Char = integer[index];
            var remaining = integer.Length - 1 - index;
            if (remaining == 0) cells[position].Dot = showsPoint;
            else if (remaining % 3 == 0) cells[position].Comma = true;
            position += 1;
        }
        foreach (var digit in fraction)
        {
            if (position > last) break;
            cells[position].Char = digit;
            position += 1;
        }
        if (exponent is { } shown)
        {
            if (shown.Negative) cells[8].Char = '-';
            var digits = shown.Digits.Length > 2 ? shown.Digits[^2..] : shown.Digits;
            for (var offset = 0; offset < digits.Length; offset++) cells[9 + offset].Char = digits[offset];
        }
        return cells;
    }
}

/// <summary>Keystrokes of a number while it is being keyed in.</summary>
public sealed class NumberEntry
{
    /// <summary>Digits as typed, with at most one ".".</summary>
    public string Mantissa = "";
    public bool Negative;
    /// <summary>Two exponent digits once EEX has been pressed.</summary>
    public string? Exponent;
    public bool ExponentNegative;

    public NumberEntry Clone() => (NumberEntry)MemberwiseClone();

    private (string Integer, string Fraction) Parts
    {
        get
        {
            var pieces = Mantissa.Split('.');
            var integer = pieces[0];
            return (integer.Length == 0 ? "0" : integer, pieces.Length > 1 ? pieces[1] : "");
        }
    }

    public int DigitCount => Mantissa.Count(char.IsAsciiDigit);
    public int IntegerDigitCount => Parts.Integer.Length;

    public DecimalFloat Value => Evaluated.Value;

    /// <summary>The number keyed so far, and whether it has gone past 9.999999999 × 10^99.</summary>
    public (DecimalFloat Value, bool Overflow) Evaluated
    {
        get
        {
            var (integer, fraction) = Parts;
            var scale = -fraction.Length;
            if (Exponent != null)
            {
                var power = int.TryParse(Exponent, out var parsed) ? parsed : 0;
                scale += ExponentNegative ? -power : power;
            }
            var coefficient = UInt128.TryParse(integer + fraction, out var digits) ? digits : 0u;
            return DecimalFloat.Make(Negative, coefficient, scale);
        }
    }

    public LcdCell[] Cells
    {
        get
        {
            var (integer, fraction) = Parts;
            if (Exponent != null)
            {
                // Digits that would run into the exponent field are hidden but kept.
                if (integer.Length > 7) integer = integer[..7];
                var room = 7 - integer.Length;
                if (fraction.Length > room) fraction = fraction[..room];
            }
            // No decimal point shows until the point key has been pressed.
            return DecimalFloat.Layout(
                Negative, integer, fraction, Exponent != null ? (ExponentNegative, Exponent) : null,
                showsPoint: Mantissa.Contains('.'));
        }
    }
}
