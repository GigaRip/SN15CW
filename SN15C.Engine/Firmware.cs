// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN15C.Engine;

/// <summary>Something the calculator itself reports or gives up on, as against a bug in the engine.</summary>
public abstract class EngineException : Exception
{
    protected EngineException(string message) : base(message) { }
}

/// <summary>
/// The mathematics of the HP-15C as its firmware does it: thirteen-digit decimal
/// arithmetic, the digit-by-digit kernels built on it, and the functions that use them.
/// Everything here is integer arithmetic that follows the microcode step by step, so
/// the answers agree with the calculator in every digit.
/// </summary>
public static partial class Firmware
{
    /// <summary>An Error display. <see cref="Code"/> is the number shown.</summary>
    public sealed class Failure(int code) : EngineException($"Error {code}")
    {
        public int Code { get; } = code;

        /// <summary>Error 0: an improper mathematical operation.</summary>
        public static Failure ImproperOperation() => new(0);
    }

    /// <summary>What a Complex-mode function leaves in X.</summary>
    /// <param name="Re">The real part, or that of X as it was if there was an Error.</param>
    /// <param name="Im">The imaginary part, or that of X as it was if there was an Error.</param>
    /// <param name="Overflow">Set when either part went past 9.999999999 × 10^99 and was held there.</param>
    /// <param name="Error">The number of the Error shown, if any.</param>
    public readonly record struct ComplexResult(DecimalFloat Re, DecimalFloat Im, bool Overflow = false, int? Error = null);

    /// <summary>The unit of angles.</summary>
    public enum AngleMode
    {
        Degrees, Radians, Grads,
    }

    public const ulong TenTo12 = 1_000_000_000_000;
    public const ulong TenTo13 = 10_000_000_000_000;
    public const ulong TenTo14 = 100_000_000_000_000;

    /// <summary>Powers of ten that fit in 64 bits: 10^0 to 10^19.</summary>
    public static readonly ulong[] PowersOfTen = MakePowersOfTen();

    private static ulong[] MakePowersOfTen()
    {
        var powers = new ulong[20];
        powers[0] = 1;
        for (var i = 1; i < powers.Length; i++) powers[i] = powers[i - 1] * 10;
        return powers;
    }

    /// <summary><paramref name="value"/> with its last <paramref name="count"/> digits dropped.</summary>
    public static ulong DroppingDigits(ulong value, int count) =>
        count < PowersOfTen.Length ? value / PowersOfTen[count] : 0;

    /// <summary><c>a - b</c> in a fourteen-digit register, where a borrow off the top is lost.</summary>
    public static ulong SubtractIn14Digits(ulong a, ulong b) => (a % TenTo14 + TenTo14 - b % TenTo14) % TenTo14;

    /// <summary>Division rounding toward minus infinity.</summary>
    public static int FloorDivide(int a, int b)
    {
        var quotient = a / b;
        return a % b != 0 && (a < 0) != (b < 0) ? quotient - 1 : quotient;
    }

    /// <summary>
    /// A number as the firmware holds it part-way through a calculation: a sign, a
    /// thirteen-digit mantissa and a power of ten. A ten-digit number is the same with
    /// the last three digits zero. The sign and the exponent of a zero are kept as the
    /// firmware leaves them, because a few routines look at them.
    /// </summary>
    /// <param name="Negative">The sign.</param>
    /// <param name="Mantissa">Zero, or thirteen digits in 1_000_000_000_000...9_999_999_999_999.</param>
    /// <param name="Exponent">Power of ten of the leading mantissa digit.</param>
    public readonly record struct Number(bool Negative, ulong Mantissa, int Exponent)
    {
        public static readonly Number Zero = default;
        public static readonly Number One = new(false, TenTo12, 0);
        public static readonly Number MinusOne = new(true, TenTo12, 0);
        public static readonly Number Two = new(false, 2 * TenTo12, 0);
        public static readonly Number Four = new(false, 4 * TenTo12, 0);
        public static readonly Number Half = new(false, 5 * TenTo12, -1);
        public static readonly Number Ninety = new(false, 9 * TenTo12, 1);
        /// <summary>Ninety with its exponent one lower, as the degree conversions use it.</summary>
        public static readonly Number Nine = new(false, 9 * TenTo12, -1);

        /// <summary>A ten-digit number, exactly.</summary>
        public Number(DecimalFloat value)
            : this(!value.IsZero && value.Negative, value.Mantissa * 1000, value.IsZero ? 0 : value.Exponent) { }

        /// <summary>A whole number.</summary>
        public static Number FromInt(long value) => new(DecimalFloat.FromInt(value));

        public bool IsZero => Mantissa == 0;

        /// <summary>
        /// The ten leading digits as a stored number. The last three digits are dropped,
        /// not rounded, and the exponent must already be in range.
        /// </summary>
        public DecimalFloat ToDecimalFloat()
        {
            var digits = Mantissa / 1000;
            return digits == 0 ? DecimalFloat.Zero : new DecimalFloat(Negative, digits, Exponent);
        }

        /// <summary>The sign changed, even that of a zero.</summary>
        public Number SignFlipped => this with { Negative = !Negative };

        /// <summary>The number with the opposite sign. Zero stays a plain zero.</summary>
        public Number Negated => IsZero ? Zero : SignFlipped;

        /// <summary>The sign cleared.</summary>
        public Number Magnitude => this with { Negative = false };

        /// <summary>The same digits and exponent with the sign given.</summary>
        public Number WithSign(bool negative) => this with { Negative = negative };

        /// <summary>The exponent changed by <paramref name="shift"/>: the number times a power of ten.</summary>
        public Number Scaled(int shift) => this with { Exponent = Exponent + shift };

        /// <summary>The whole part of a ten-digit number, toward zero.</summary>
        public Number IntegerPart
        {
            get
            {
                if (Mantissa == 0 || Exponent < 0) return Zero;
                if (Exponent >= 12) return this;
                var cut = PowersOfTen[12 - Exponent];
                return new Number(Negative, Mantissa - Mantissa % cut, Exponent);
            }
        }

        /// <summary>Whether a ten-digit number has no fraction.</summary>
        public bool IsWhole
        {
            get
            {
                if (Mantissa == 0) return true;
                if (Exponent < 0) return false;
                if (Exponent >= 12) return true;
                return Mantissa % PowersOfTen[12 - Exponent] == 0;
            }
        }

        // ---- Thirteen-digit arithmetic ----

        /// <summary>
        /// Exponents live in a three-digit ten's complement field, so they wrap around
        /// outside -500...499.
        /// </summary>
        public static int WrapExponent(int exponent)
        {
            var shifted = (exponent + 500) % 1000;
            return (shifted < 0 ? shifted + 1000 : shifted) - 500;
        }

        /// <summary>
        /// Turns the raw result of an operation, of up to fourteen digits, into a number
        /// of thirteen digits: one digit is dropped from the right if there are fourteen,
        /// and leading zeros are shifted out. A zero result keeps the exponent it has.
        /// </summary>
        public static Number Normalized(bool negative, ulong raw, int exponent)
        {
            var value = raw;
            if (value >= TenTo13)
            {
                value /= 10;
                exponent += 1;
            }
            if (value == 0) return new Number(false, 0, WrapExponent(exponent));
            while (value < TenTo12)
            {
                value *= 10;
                exponent -= 1;
            }
            return new Number(negative, value, WrapExponent(exponent));
        }

        /// <summary>
        /// Rounded half up to ten digits, the value every arithmetic routine also leaves
        /// for storing. The exponent is not checked.
        /// </summary>
        public Number RoundedToTen
        {
            get
            {
                var digits = Mantissa / 1000;
                var exponent = Exponent;
                if (Mantissa % 1000 >= 500)
                {
                    digits += 1;
                    if (digits == 10_000_000_000)
                    {
                        digits = 1_000_000_000;
                        exponent += 1;
                    }
                }
                return digits == 0 ? Zero : new Number(Negative, digits * 1000, exponent);
            }
        }

        /// <summary>
        /// The range check of a ten-digit result: past the largest number it becomes the
        /// largest number with <paramref name="overflow"/> set, and too small to hold it becomes zero.
        /// </summary>
        public Number RangeChecked(ref bool overflow)
        {
            if (Mantissa == 0) return Zero;
            if (Exponent > 99)
            {
                overflow = true;
                return new Number(Negative, 9_999_999_999_000, 99);
            }
            return Exponent < -99 ? Zero : this;
        }

        /// <summary>
        /// The sum. The smaller number is shifted right to line up with the larger one and
        /// loses the digits that fall off. When the signs differ the larger number first
        /// gains a fourteenth digit, and the smaller one is rounded away from zero as it
        /// is shifted.
        /// </summary>
        public static Number Add(Number x, Number y)
        {
            if (x.Mantissa == 0) return Normalized(y.Negative, y.Mantissa, y.Exponent);
            if (y.Mantissa == 0) return Normalized(x.Negative, x.Mantissa, x.Exponent);
            Number small, big;
            if (y.Exponent < x.Exponent) (small, big) = (y, x);
            else if (x.Exponent < y.Exponent) (small, big) = (x, y);
            else if (x.Mantissa < y.Mantissa) (small, big) = (x, y);
            else (small, big) = (y, x);
            var shift = big.Exponent - small.Exponent;
            var exponent = big.Exponent;
            if (small.Negative == big.Negative)
            {
                var shifted = shift < 13 ? small.Mantissa / PowersOfTen[shift] : 0;
                return Normalized(big.Negative, big.Mantissa + shifted, exponent);
            }
            if (shift == 0) return Normalized(big.Negative, big.Mantissa - small.Mantissa, exponent);
            shift -= 1;
            ulong taken = 0;
            if (shift < 13)
            {
                var divisor = PowersOfTen[shift];
                taken = (small.Mantissa + divisor - 1) / divisor;
            }
            return Normalized(big.Negative, 10 * big.Mantissa - taken, exponent - 1);
        }

        /// <summary>
        /// The product before it is brought to thirteen digits. The firmware multiplies by
        /// one digit of <paramref name="y"/> at a time, from the last, and drops a digit of the running
        /// total at every step, so the last digit can depend on the order of the operands.
        /// </summary>
        public static (bool Negative, ulong Raw, int Exponent) MultiplyRaw(Number x, Number y)
        {
            ulong total = 0;
            var multiplier = y.Mantissa;
            for (var i = 0; i < 13; i++)
            {
                total = total / 10 + x.Mantissa * (multiplier % 10);
                multiplier /= 10;
            }
            return (x.Negative != y.Negative, total, x.Exponent + y.Exponent);
        }

        /// <summary>The product, with <paramref name="x"/> the multiplicand and <paramref name="y"/> the multiplier.</summary>
        public static Number Multiply(Number x, Number y)
        {
            var product = MultiplyRaw(x, y);
            return Normalized(product.Negative, product.Raw, product.Exponent);
        }

        /// <summary>
        /// Thirteen quotient digits of <c>a / b</c>, found a digit at a time. Each digit is the
        /// count of subtractions kept in one decimal digit, so only its last digit stays
        /// if the dividend is ten or more times the divisor.
        /// </summary>
        public static ulong QuotientDigits(ulong a, ulong b)
        {
            var remainder = a;
            ulong quotient = 0;
            for (var i = 0; i < 13; i++)
            {
                quotient = quotient * 10 + remainder / b % 10;
                remainder = remainder % b * 10;
            }
            return quotient;
        }

        /// <summary>The quotient, cut off after thirteen digits. A zero divisor is Error 0.</summary>
        public static Number Divide(Number x, Number y)
        {
            if (y.Mantissa == 0) throw Failure.ImproperOperation();
            var dividend = x.Mantissa;
            var exponent = x.Exponent - y.Exponent;
            if (dividend < y.Mantissa)
            {
                dividend *= 10;
                exponent -= 1;
            }
            return Normalized(x.Negative != y.Negative, QuotientDigits(dividend, y.Mantissa), exponent);
        }

        /// <summary>
        /// The quotient as the divide routine leaves it, cut off after thirteen digits but
        /// with any leading zeros still in place: when <paramref name="x"/> is not normalized, neither is
        /// the result. A divisor with nothing in its ten leading digits is Error 0.
        /// </summary>
        public static Number DivideRaw(Number x, Number y)
        {
            if (y.Mantissa / 1000 == 0) throw Failure.ImproperOperation();
            var dividend = x.Mantissa;
            var exponent = x.Exponent - y.Exponent;
            if (dividend < y.Mantissa)
            {
                dividend *= 10;
                exponent -= 1;
            }
            return new Number(x.Negative != y.Negative, QuotientDigits(dividend, y.Mantissa), exponent);
        }

        /// <summary>Twice the number, dropping the digit that falls off the end.</summary>
        public Number Doubled
        {
            get
            {
                var mantissa = Mantissa * 2;
                var exponent = Exponent;
                if (mantissa >= TenTo13)
                {
                    mantissa /= 10;
                    exponent += 1;
                }
                return new Number(Negative, mantissa, exponent);
            }
        }
    }

    // ---- Exponential ----

    /// <summary>ln 10.</summary>
    public const ulong Ln10 = 2_302_585_092_994;

    /// <summary>ln(1 + 10^-j) × 10^(13 + j) for j = 0...6.</summary>
    private static readonly ulong[] LnOnePlusPowers =
    [
        6_931_471_805_600, 9_531_017_980_433, 9_950_330_853_168, 9_995_003_330_835,
        9_999_500_033_331, 9_999_950_000_333, 9_999_995_000_003,
    ];

    private static bool AllZero(int[] counts)
    {
        foreach (var count in counts)
            if (count != 0) return false;
        return true;
    }

    private static bool AllZero(ulong[] counts)
    {
        foreach (var count in counts)
            if (count != 0) return false;
        return true;
    }

    /// <summary>
    /// Turns a small remainder r, with mantissa <paramref name="a"/> and exponent <paramref name="exponent"/>, into
    /// r / (1 - r/2). It is left alone when r/2 is too small to change 1 in its
    /// thirteenth digit.
    /// </summary>
    private static (ulong Mantissa, int Exponent) SecondOrder(ulong a, int exponent)
    {
        var half = DroppingDigits(5 * a, -exponent);
        if (half == 0) return (a, exponent);
        var divisor = TenTo13 - half;
        exponent += 1;
        if (a < divisor)
        {
            a *= 10;
            exponent -= 1;
        }
        return (Number.QuotientDigits(a, divisor), exponent);
    }

    /// <summary>
    /// e^x for a thirteen-digit x. The exponent of the result is not range-checked:
    /// past the range of the machine the result is 9.999999999999 with exponent 199
    /// or -200.
    /// </summary>
    public static Number Exponential(Number x) => ExponentialPair(x, minusOne: false).Power;

    /// <summary>e^x together with e^x - 1 kept accurate for small x.</summary>
    public static (Number Power, Number PowerMinusOne) ExponentialAndMinusOne(Number x) =>
        ExponentialPair(x, minusOne: true);

    /// <summary>
    /// The body of e^x. The argument is split into a multiple of ln 10, counts of
    /// ln(1 + 10^-j) for j = 0...6 and a small remainder; the result is then built up
    /// by multiplying by (1 + 10^-j) that many times, which takes only shifts and
    /// adds. With <paramref name="minusOne"/> the remainder gets a second-order correction, and
    /// e^x - 1 is returned as well.
    /// </summary>
    private static (Number Power, Number PowerMinusOne) ExponentialPair(Number x, bool minusOne)
    {
        var negative = x.Negative;
        var a = x.Mantissa;
        var e = x.Exponent;
        var counts = new int[7];
        var tens = 0;
        // A fourteen-digit argument is cut to thirteen digits when it is below 1.
        while (e < 0 && a >= TenTo13)
        {
            a /= 10;
            e += 1;
        }
        int j;
        int cx;
        if (e >= 0)
        {
            // The whole part of x / ln 10, a digit for each step of the exponent.
            while (true)
            {
                while (a >= Ln10)
                {
                    a -= Ln10;
                    tens += 1;
                }
                a *= 10;
                e -= 1;
                if (e < 0) break;
                tens *= 10;
                if (tens >= 1000) return ExponentialOverflow(negative);
            }
            if (tens >= 200) return ExponentialOverflow(negative);
            j = 0;
            cx = -1;
        }
        else
        {
            cx = e;
            j = -e - 1;
        }
        // Pseudo-division: x is the sum of counts[j] × ln(1 + 10^-j) and a remainder.
        if (j <= 6)
        {
            while (true)
            {
                while (a >= LnOnePlusPowers[j])
                {
                    a -= LnOnePlusPowers[j];
                    counts[j] += 1;
                }
                if (j == 6) break;
                a *= 10;
                cx -= 1;
                j += 1;
            }
        }
        if (minusOne) (a, cx) = SecondOrder(a, cx);
        // Pseudo-multiplication: a holds (y - 1) × 10^(13 + j).
        j = 6;
        while (true)
        {
            if (tens == 0 && AllZero(counts)) return ExponentialNearOne(negative, a, cx);
            while (counts[j] > 0)
            {
                counts[j] -= 1;
                a = (a + a / PowersOfTen[j] + TenTo13) % TenTo14;
            }
            cx += 1;
            a /= 10;
            j -= 1;
            if (j < 0) break;
        }
        var y = new Number(false, a + TenTo12, tens);
        if (negative) y = Number.Divide(Number.One, y);
        return (y, Number.Add(y, Number.MinusOne));
    }

    /// <summary>The result of e^x when it is out of range.</summary>
    private static (Number Power, Number PowerMinusOne) ExponentialOverflow(bool negative)
    {
        var y = new Number(false, TenTo13 - 1, negative ? -200 : 199);
        return (y, Number.Add(y, Number.MinusOne));
    }

    /// <summary>
    /// The end of e^x when the result is 1 + v with v = e^|x| - 1 small. For a negative
    /// x, v becomes -v / (1 + v), or just -v when 1 + v would not differ from 1.
    /// </summary>
    private static (Number Power, Number PowerMinusOne) ExponentialNearOne(bool negative, ulong a, int exponent)
    {
        var v = new Number(false, a, exponent);
        if (negative)
        {
            var shifted = DroppingDigits(a, -exponent);
            if (shifted != 0)
            {
                var divisor = shifted + TenTo12;
                var dividend = a;
                var e = exponent;
                if (dividend < divisor)
                {
                    dividend *= 10;
                    e -= 1;
                }
                v = new Number(true, Number.QuotientDigits(dividend, divisor), e);
            }
            else
            {
                v = new Number(true, a, exponent);
            }
        }
        return (Number.Add(v, Number.One), v);
    }

    /// <summary>e^(u × v), using all fourteen digits of the product when it has them.</summary>
    public static Number ExponentialOfProduct(Number u, Number v)
    {
        var product = Number.MultiplyRaw(u, v);
        if (product.Raw >= TenTo13) return Exponential(new Number(product.Negative, product.Raw, product.Exponent));
        return Exponential(Number.Normalized(product.Negative, product.Raw, product.Exponent));
    }

    /// <summary>
    /// y^x for a thirteen-digit y that is not negative, as e^(x ln y). The exponent of
    /// the result is not range-checked. Zero to a power that is not positive is Error 0.
    /// </summary>
    public static Number Power(Number y, Number x)
    {
        if (y.Mantissa == 0)
        {
            if (x.Mantissa == 0 || x.Negative) throw Failure.ImproperOperation();
            return Number.Zero;
        }
        return ExponentialOfProduct(NaturalLog(y), x);
    }

    // ---- Square root ----

    /// <summary>
    /// The square root to thirteen digits, a digit at a time: the trial value is
    /// subtracted from five times the number for as long as it fits, growing by one in
    /// the digit being found each time. A negative number is Error 0.
    /// </summary>
    public static Number SquareRoot(Number x)
    {
        if (x.Negative && x.Mantissa != 0) throw Failure.ImproperOperation();
        if (x.Mantissa == 0) return Number.Zero;
        var a = 5 * x.Mantissa;
        if (x.Exponent % 2 == 0) a /= 10;
        var c = 5 * PowersOfTen[11];
        var place = 12;
        while (true)
        {
            while (a >= c)
            {
                a -= c;
                c += PowersOfTen[place];
            }
            a *= 10;
            if (place == 0) break;
            // The trailing 5 of the trial value moves one place right, and is lost at the end.
            var unit = PowersOfTen[place];
            c = c / unit * unit + c % unit / 10;
            place -= 1;
        }
        return new Number(false, c, FloorDivide(x.Exponent, 2));
    }

    // ---- Natural logarithm ----

    /// <summary>ln x for a thirteen-digit x. Zero or a negative number is Error 0.</summary>
    public static Number NaturalLog(Number x)
    {
        var m = x.Mantissa;
        var e = x.Exponent;
        if (x.Negative || m == 0) throw Failure.ImproperOperation();
        if (e != 0)
        {
            // ln x = e ln 10 + ln m: the mantissa is driven up to 10.
            return LogSeries(TenTo13 - m, firstStep: 0, tens: e < 0 ? -e - 1 : e, negative: e < 0);
        }
        var a = m - TenTo12;
        if (a == 0) return Number.Zero;
        // 1 <= x < 10: ln x = -ln(1 - u) with u = (x - 1) / x.
        var ux = 0;
        while (a < TenTo12)
        {
            a *= 10;
            ux -= 1;
        }
        if (a < m)
        {
            a *= 10;
            ux -= 1;
        }
        return LogOfComplement(Number.QuotientDigits(a, m), ux, negative: false);
    }

    /// <summary>ln(1 + x) for a thirteen-digit x, accurate when x is small.</summary>
    public static Number NaturalLogOnePlus(Number x)
    {
        var m = x.Mantissa;
        var e = x.Exponent;
        if (e >= -1) return NaturalLog(Number.Add(x, Number.One));
        if (x.Negative) return LogOfComplement(m, e, negative: true);
        var shifted = DroppingDigits(m, -e);
        if (shifted != 0)
        {
            // u = x / (1 + x).
            var divisor = shifted + TenTo12;
            if (m < divisor)
            {
                m *= 10;
                e -= 1;
            }
            m = Number.QuotientDigits(m, divisor);
        }
        return LogOfComplement(m, e, negative: false);
    }

    /// <summary>
    /// -ln(1 - u) for u with mantissa <paramref name="a"/> and exponent <paramref name="ux"/>, which is below zero; the
    /// result is negated if <paramref name="negative"/>.
    /// </summary>
    private static Number LogOfComplement(ulong a, int ux, bool negative)
    {
        if (ux <= -8)
        {
            var (mantissa, exponent) = SecondOrder(a, ux);
            return Number.Normalized(negative, mantissa, exponent);
        }
        return LogSeries(a, firstStep: -ux - 1, tens: 0, negative: negative);
    }

    /// <summary>
    /// The body of the logarithm. <paramref name="start"/> is the distance of the mantissa from 10, or
    /// of 1 - u from 1, times 10^firstStep. It is multiplied by (1 + 10^-j) for as long
    /// as the distance stays positive, and the logarithms of those factors are then
    /// added up. <paramref name="tens"/> is the number of times ln 10 is to be added.
    /// </summary>
    private static Number LogSeries(ulong start, int firstStep, int tens, bool negative)
    {
        var a = start;
        var counts = new ulong[7];
        var j = firstStep;
        while (j < 7)
        {
            while (true)
            {
                var next = a + a / PowersOfTen[j];
                if (next < TenTo13) break;
                a = next - TenTo13;
                counts[j] += 1;
            }
            a *= 10;
            j += 1;
        }
        var cx = -7;
        a /= 10;
        if (tens == 0) (a, cx) = SecondOrder(a, cx);
        j = 6;
        while (true)
        {
            a += counts[j] * LnOnePlusPowers[j];
            counts[j] = 0;
            cx += 1;
            if (tens == 0 && AllZero(counts)) break;
            if (j == 0)
            {
                // Round to thirteen digits and bring in the exponent, a decimal digit at a time.
                a = (a + a % 10) / 10;
                if (!negative) a = SubtractIn14Digits(Ln10, a);
                while (true)
                {
                    a += (ulong)(tens % 10) * Ln10;
                    tens /= 10;
                    cx += 1;
                    if (tens == 0) break;
                    a /= 10;
                }
                break;
            }
            j -= 1;
            a /= 10;
        }
        if (a >= TenTo13) a /= 10;
        else cx -= 1;
        return Number.Normalized(negative, a, cx);
    }

    // ---- Trigonometry ----

    /// <summary>π/4.</summary>
    public const ulong QuarterPi = 7_853_981_633_975;
    /// <summary>π/2, 1.570796326795.</summary>
    public const ulong HalfPi = 2 * QuarterPi / 10;
    /// <summary>2π, 6.283185307180.</summary>
    public const ulong TwoPi = 8 * QuarterPi / 10;
    public static readonly Number HalfPiNumber = new(false, HalfPi, 0);
    /// <summary>π as twice the mantissa of π/2.</summary>
    public static readonly Number PiNumber = new(false, 2 * HalfPi, 0);

    /// <summary>atan(10^-j) × 10^(13 + j) for j = 1...6. There is no entry for j = 0.</summary>
    private static readonly ulong[] ArcTangentOfPowers =
    [
        0, 9_966_865_249_116, 9_999_666_686_665, 9_999_996_666_669,
        9_999_999_966_667, 9_999_999_999_667, 9_999_999_999_997,
    ];

    /// <summary>The status bits the trigonometric routines are entered with.</summary>
    [Flags]
    public enum TrigStatus
    {
        None = 0,
        /// <summary>The angle is in radians.</summary>
        Radians = 1 << 4,
        /// <summary>Without <see cref="Radians"/>, the angle is in grads. With neither, it is in degrees.</summary>
        Grads = 1 << 5,
        /// <summary>The result is to be negative.</summary>
        Negate = 1 << 6,
        /// <summary>A quarter turn is to be added to the result.</summary>
        AddQuarterTurn = 1 << 7,
        /// <summary>The result is to be taken from a quarter turn.</summary>
        Complement = 1 << 10,
        /// <summary>The arc sine is wanted, not the arc tangent.</summary>
        ArcSine = 1 << 12,
        /// <summary>Status bit 13, which changes how a negative argument is treated.</summary>
        Bit13 = 1 << 13,
    }

    /// <summary>The bits that give the unit of angles.</summary>
    public static TrigStatus StatusOf(AngleMode mode) => mode switch
    {
        AngleMode.Degrees => TrigStatus.None,
        AngleMode.Radians => TrigStatus.Radians | TrigStatus.Grads,
        _ => TrigStatus.Grads,
    };

    /// <summary>The cosine and sine of a thirteen-digit angle in radians or in degrees.</summary>
    public static (Number Cosine, Number Sine) CosineAndSine(Number x, bool degrees = false)
    {
        var parts = Rectangular(x, null, degrees ? AngleMode.Degrees : AngleMode.Radians);
        return (parts.First, parts.Second);
    }

    /// <summary>The quadrant bookkeeping of an angle while it is being reduced.</summary>
    public sealed class Quadrant
    {
        /// <summary>The result, or the first of two results, is to be negative.</summary>
        public bool Negate;
        /// <summary>The second of two results is to be negative.</summary>
        public bool NegateSecond;
        /// <summary>The complement of the angle is in use: sine and cosine change places.</summary>
        public bool Exchange;
        /// <summary>
        /// Two results are wanted, or one whose sign follows the sine and cosine.
        /// Without it the function has a period of half a turn, like the tangent.
        /// </summary>
        public bool TwoSigns = true;

        /// <summary>One quarter turn has been taken off the angle.</summary>
        public void QuarterTurn()
        {
            if (!Exchange)
            {
                Exchange = true;
                Negate = !Negate;
            }
            else
            {
                Exchange = false;
                if (TwoSigns) NegateSecond = !NegateSecond;
                else Negate = !Negate;
            }
        }
    }

    /// <summary>
    /// The magnitude of an angle, given as a mantissa and an exponent in the unit of
    /// <paramref name="mode"/>, reduced to between 0 and π/4 radians. It is taken modulo a full turn,
    /// exactly, a digit at a time; then quarter turns are taken off, each one noted
    /// in <paramref name="quadrant"/>; and above an eighth of a turn the complement is used.
    /// </summary>
    public static Number ReducedAngle(ulong mantissa, int exponent, AngleMode mode, Quadrant quadrant)
    {
        var a = mantissa;
        var e = exponent;
        ulong full;
        ulong quarter;
        ulong eighth;
        int turns;
        var radians = mode == AngleMode.Radians;
        if (radians)
        {
            (full, quarter, eighth) = (TwoPi, HalfPi, QuarterPi);
            turns = e >= 0 ? e + 1 : 0;
        }
        else
        {
            // Grads become degrees by taking off a tenth.
            if (mode == AngleMode.Grads) a -= a / 10;
            // The mantissa of 360 is 3.6 here; the reduced angle is degrees / 100.
            (full, quarter, eighth) = (3_600_000_000_000, 9_000_000_000_000, 4_500_000_000_000);
            if (e >= 2)
            {
                turns = e - 1;
            }
            else if (e == 1)
            {
                a /= 10;
                turns = 1;
            }
            else
            {
                turns = 0;
                e -= 2;
            }
        }
        bool fold;
        if (turns > 0)
        {
            for (var turn = 0; turn < turns; turn++)
            {
                a %= full;
                a *= 10;
            }
            if (radians) a /= 10;
            while (a >= quarter)
            {
                a -= quarter;
                quadrant.QuarterTurn();
            }
            if (radians) a *= 10;
            e = -1;
            fold = true;
        }
        else
        {
            fold = radians && e == -1;
        }
        // Above an eighth of a turn the complement is used and the parts change places.
        if (fold && a >= eighth)
        {
            a = 2 * eighth - a;
            quadrant.Exchange = !quadrant.Exchange;
        }
        var theta = Number.Normalized(false, a, e);
        if (!radians) theta = Number.Multiply(Number.Divide(theta, Number.Nine), HalfPiNumber);
        return theta;
    }

    /// <summary>
    /// r cos(angle) and r sin(angle) to thirteen digits; r is left out when <paramref name="radius"/>
    /// is null. The angle is reduced to an eighth of a turn, noting the quadrant, and
    /// the two parts are made from the tangent t of what is left, as r / sqrt(1 + t²)
    /// and t times that.
    /// </summary>
    public static (Number First, Number Second) Rectangular(Number angle, Number? radius, AngleMode mode)
    {
        var quadrant = new Quadrant { NegateSecond = angle.Negative };
        var theta = ReducedAngle(angle.Mantissa, angle.Exponent, mode, quadrant);
        var tangent = ReducedTangent(theta);
        // A tangent below the range of the machine counts as zero under the root.
        var squared = tangent.Exponent < -99 ? Number.Zero : Number.Multiply(tangent, tangent);
        var secant = SquareRoot(Number.Add(squared, Number.One));
        var first = Number.Divide(radius ?? Number.One, secant);
        var second = Number.Multiply(first, tangent);
        if (quadrant.Exchange) (first, second) = (second, first);
        if (quadrant.NegateSecond) second = second.SignFlipped;
        if (quadrant.Negate) first = first.SignFlipped;
        return (first, second);
    }

    /// <summary>
    /// The two parts of the vector whose slope is the tangent of a reduced angle
    /// with mantissa <paramref name="mantissa"/> and exponent <paramref name="exponent"/>, which is from -7 to -1. The
    /// angle is split into counts of atan(10^-j) and a remainder, and a vector is
    /// turned back through those angles with shifts and adds. The tangent is then
    /// sine / cosine × 10^-j, where the cosine already has the 1 taken off that the
    /// firmware removes from its top digit.
    /// </summary>
    private static (ulong Sine, ulong Cosine, int J) TangentParts(ulong mantissa, int exponent)
    {
        var a = mantissa;
        // Pseudo-division by atan(10^-j).
        int first;
        if (exponent == -1)
        {
            first = 1;
            a *= 10;
        }
        else
        {
            first = -exponent - 1;
        }
        var counts = new int[7];
        while (first < 7)
        {
            while (a >= ArcTangentOfPowers[first])
            {
                a -= ArcTangentOfPowers[first];
                counts[first] += 1;
            }
            a *= 10;
            first += 1;
        }
        // Pseudo-multiplication: xx is the sine part times 10^j, yy the cosine part.
        var xx = a / 100;
        var yy = TenTo12;
        var j = 6;
        while (true)
        {
            while (counts[j] > 0)
            {
                counts[j] -= 1;
                (xx, yy) = (xx + yy, SubtractIn14Digits(yy, xx / PowersOfTen[2 * j]));
            }
            var lowerAreZero = true;
            for (var index = 0; index < j; index++)
                if (counts[index] != 0) lowerAreZero = false;
            if (lowerAreZero) break;
            j -= 1;
            xx /= 10;
        }
        return (xx, SubtractIn14Digits(yy, 1), j);
    }

    /// <summary>
    /// The tangent of a reduced angle, from 0 to π/4, to thirteen digits. A very
    /// small angle is its own tangent.
    /// </summary>
    public static Number ReducedTangent(Number theta)
    {
        var e = theta.Exponent;
        if (theta.Mantissa == 0 || e <= -8 || e >= 0) return theta;
        var (xx, divisor, j) = TangentParts(theta.Mantissa, e);
        if (divisor < 1000) throw Failure.ImproperOperation();
        var exponent = -j;
        if (xx < divisor)
        {
            xx *= 10;
            exponent -= 1;
        }
        return new Number(false, Number.QuotientDigits(xx, divisor), exponent);
    }

    /// <summary>What the cotangent of a zero angle comes to: a number past the range of the machine.</summary>
    public static readonly Number InfiniteTangent = new(false, 9_999_999_999_100, 100);

    /// <summary>
    /// The cotangent of a reduced angle, from 0 to π/4. A very small angle gives its
    /// reciprocal, and a zero angle a number past the range of the machine.
    /// </summary>
    public static Number ReducedCotangent(Number theta)
    {
        if (theta.Mantissa == 0) return InfiniteTangent;
        if (theta.Exponent <= -8) return Number.Divide(Number.One, theta);
        var (divisor, dividend, exponent) = TangentParts(theta.Mantissa, theta.Exponent);
        if (divisor / 1000 == 0) return InfiniteTangent;
        if (dividend < divisor)
        {
            dividend *= 10;
            exponent -= 1;
        }
        var quotient = (UInt128)dividend * (UInt128)TenTo12 / (UInt128)divisor;
        return new Number(false, quotient > (UInt128)ulong.MaxValue ? ulong.MaxValue : (ulong)quotient, exponent);
    }

    /// <summary>
    /// The arc tangent as the argument of a complex number needs it. <paramref name="ratio"/> is
    /// |im / re|; the result is negative with <paramref name="negate"/>, and <paramref name="addQuarterTurn"/> and
    /// <paramref name="complement"/> are both set when the real part is negative.
    /// </summary>
    public static Number ArcTangent(Number ratio, bool negate, bool addQuarterTurn, bool complement, bool degrees)
    {
        var status = degrees ? TrigStatus.None : TrigStatus.Radians | TrigStatus.Grads;
        if (negate) status |= TrigStatus.Negate;
        if (addQuarterTurn) status |= TrigStatus.AddQuarterTurn;
        if (complement) status |= TrigStatus.Complement;
        return ArcTangent(ratio, status);
    }

    /// <summary>
    /// The arc tangent, or with <see cref="TrigStatus.ArcSine"/> the arc sine, of the magnitude of a
    /// thirteen-digit number, in the unit and with the fix-ups the status bits ask
    /// for. <paramref name="signInC"/> is the sign of the argument as the caller left it, for the entry
    /// point that sets the fix-up bits from it.
    ///
    /// An argument above 1 is replaced by its reciprocal and the result taken from a
    /// quarter turn. A vector is turned toward the axis through atan(10^-j), counting
    /// the turns, and the angle is the sum of those angles and of what is left.
    /// </summary>
    public static Number ArcTangent(Number t, TrigStatus status, bool signInC = false)
    {
        if (signInC)
        {
            status |= TrigStatus.Negate;
            if (status.HasFlag(TrigStatus.Bit13) && status.HasFlag(TrigStatus.Complement))
            {
                status &= ~TrigStatus.Complement;
                status &= ~TrigStatus.Negate;
                status |= TrigStatus.AddQuarterTurn;
            }
        }
        var a = t.Mantissa;
        var e = t.Exponent;
        Number? theta = null;
        if (a == 0)
        {
            theta = Number.Zero;
        }
        else if (e < 0)
        {
            if (status.HasFlag(TrigStatus.ArcSine))
            {
                // asin x = atan(x / sqrt((1 - x)(1 + x))).
                var product = Number.Multiply(Number.Add(t, Number.MinusOne), Number.Add(t, Number.One));
                var ratio = Number.Divide(t.Magnitude, SquareRoot(product.Magnitude));
                if (ratio.Exponent >= 0)
                {
                    ratio = Number.Divide(Number.One, ratio);
                    status ^= TrigStatus.Complement;
                    if (ratio.Exponent == 0) theta = new Number(false, QuarterPi, -1);
                }
                (a, e) = (ratio.Mantissa, ratio.Exponent);
            }
        }
        else if (e == 0 && a == TenTo12)
        {
            if (status.HasFlag(TrigStatus.ArcSine))
            {
                status ^= TrigStatus.Complement;
                theta = Number.Zero;
            }
            else
            {
                theta = new Number(false, QuarterPi, -1);
            }
        }
        else
        {
            if (status.HasFlag(TrigStatus.ArcSine)) throw Failure.ImproperOperation();
            // atan x = π/2 - atan(1/x).
            var reciprocal = Number.Divide(Number.One, new Number(false, a, e));
            status ^= TrigStatus.Complement;
            if (reciprocal.Exponent == 0) theta = new Number(false, QuarterPi, -1);
            (a, e) = (reciprocal.Mantissa, reciprocal.Exponent);
        }
        Number result;
        if (theta is { } known)
        {
            result = known;
        }
        else if (e <= -7)
        {
            // A very small number is its own arc tangent.
            result = new Number(false, a, e);
        }
        else
        {
            // Vectoring: yy is the sine part times 10^i, xc the cosine part.
            var counts = new ulong[7];
            var yy = a;
            var xc = TenTo12;
            var i = -e;
            while (i < 7)
            {
                while (yy >= xc)
                {
                    (yy, xc) = (yy - xc, xc + yy / PowersOfTen[2 * i]);
                    counts[i] += 1;
                }
                yy *= 10;
                i += 1;
            }
            var sum = Number.QuotientDigits(yy, xc);
            i = 6;
            while (true)
            {
                sum = (sum + counts[i] * ArcTangentOfPowers[i]) / 10;
                counts[i] = 0;
                if (AllZero(counts)) break;
                i -= 1;
            }
            result = Number.Normalized(false, sum, -i);
        }
        if (status.HasFlag(TrigStatus.Complement)) result = Number.Add(result.SignFlipped, HalfPiNumber);
        if (status.HasFlag(TrigStatus.AddQuarterTurn)) result = Number.Add(result, HalfPiNumber);
        if (!status.HasFlag(TrigStatus.Radians))
        {
            // A quarter turn is 100 grads, and nine tenths of that in degrees.
            result = Number.Divide(new Number(result.Negative, result.Mantissa, result.Exponent + 2), HalfPiNumber);
            if (!status.HasFlag(TrigStatus.Grads)) result = Number.Multiply(result, Number.Nine);
        }
        if (status.HasFlag(TrigStatus.Negate)) result = result.WithSign(true);
        return result;
    }

    /// <summary>The angle of x + iy, for thirteen-digit parts, in the unit the status bits give.</summary>
    public static Number Argument(Number x, Number y, TrigStatus status)
    {
        status &= ~(TrigStatus.Negate | TrigStatus.AddQuarterTurn | TrigStatus.Complement);
        if (x.Mantissa < 1000)
        {
            if (y.Mantissa < 1000) return Number.Zero;
            if (status.HasFlag(TrigStatus.Radians)) return new Number(y.Negative, HalfPi, 0);
            if (status.HasFlag(TrigStatus.Grads)) return new Number(y.Negative, TenTo12, 2);
            return Number.Ninety.WithSign(y.Negative);
        }
        if (x.Negative) status |= TrigStatus.AddQuarterTurn | TrigStatus.Complement;
        var ratio = Number.Divide(y, x.Magnitude);
        if (ratio.Negative) status |= TrigStatus.Negate;
        status |= TrigStatus.Bit13;
        return ArcTangent(ratio, status);
    }

    // ---- Complex results ----

    /// <summary>Both parts are range-checked, and either overflowing sets the flag.</summary>
    public static ComplexResult ToComplexResult(Number re, Number im)
    {
        var overflow = false;
        var imaginary = im.RangeChecked(ref overflow);
        var real = re.RangeChecked(ref overflow);
        return new ComplexResult(real.ToDecimalFloat(), imaginary.ToDecimalFloat(), overflow, null);
    }

    /// <summary>Runs a function of X. An Error leaves X as it was.</summary>
    private static ComplexResult Guarded(DecimalFloat xRe, DecimalFloat xIm, Func<Number, Number, (Number, Number)> body)
    {
        try
        {
            var (re, im) = body(new Number(xRe), new Number(xIm));
            return ToComplexResult(re, im);
        }
        catch (Failure failure)
        {
            return new ComplexResult(xRe, xIm, false, failure.Code);
        }
    }

    /// <summary>(u + iv)(a + ib) with thirteen-digit parts.</summary>
    public static (Number Re, Number Im) ComplexProduct(Number u, Number v, Number a, Number b)
    {
        var re = Number.Add(Number.Multiply(u, a), Number.Multiply(v, b.SignFlipped));
        var im = Number.Add(Number.Multiply(u, b), Number.Multiply(v, a));
        return (re, im);
    }

    /// <summary>a² + b², with the square of b the first operand of the addition.</summary>
    public static Number SumOfSquares(Number a, Number b) => Number.Add(Number.Multiply(b, b), Number.Multiply(a, a));

    /// <summary>sqrt(a² + b²) to thirteen digits.</summary>
    public static Number Modulus(Number a, Number b) => SquareRoot(SumOfSquares(a, b));

    /// <summary>
    /// ln|z| and arg z to thirteen digits for a ten-digit z = re + i im. Below 0.7 in
    /// the real part it is half the logarithm of re² + im²; otherwise half of
    /// ln(1 + u) with u = (re + 1)(re - 1) + im², which keeps its accuracy near 1.
    /// </summary>
    public static (Number LogModulus, Number Argument) LogModulusAndArgument(Number re, Number im, TrigStatus status)
    {
        var threshold = new Number(true, 6_999_999_999_000, -1);
        Number logOfSquare;
        if (Number.Add(threshold, re.Magnitude).Negative)
        {
            logOfSquare = NaturalLog(SumOfSquares(im, re));
        }
        else
        {
            var u = Number.Add(
                Number.Multiply(Number.Add(re, Number.One), Number.Add(re, Number.MinusOne)), Number.Multiply(im, im));
            logOfSquare = NaturalLogOnePlus(u);
        }
        var angle = Argument(re, im, status);
        return (Number.Multiply(logOfSquare, Number.Half), angle);
    }

    // ---- Complex exponentials and powers ----

    /// <summary>e^u (cos v + i sin v) for thirteen-digit u and v, both parts rounded to ten digits.</summary>
    private static (Number, Number) ExponentialPolar(Number u, Number v)
    {
        var size = Exponential(u);
        var (cosine, sine) = CosineAndSine(v);
        return (Number.Multiply(size, cosine).RoundedToTen, Number.Multiply(sine, size).RoundedToTen);
    }

    /// <summary>e^z.</summary>
    public static ComplexResult ComplexExp(DecimalFloat re, DecimalFloat im) => Guarded(re, im, ExponentialPolar);

    /// <summary>10^z, as e^(z ln 10). With a zero imaginary part the real routine is used.</summary>
    public static ComplexResult ComplexTenToX(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (x, y) =>
        {
            var ln10Number = new Number(false, Ln10, 0);
            if (y.Mantissa == 0) return (ExponentialOfProduct(ln10Number, x).RoundedToTen, Number.Zero);
            var product = ComplexProduct(ln10Number, Number.Zero, x, y);
            return ExponentialPolar(product.Re, product.Im);
        });

    /// <summary>y^x for complex y and x.</summary>
    public static ComplexResult ComplexPower(DecimalFloat yRe, DecimalFloat yIm, DecimalFloat xRe, DecimalFloat xIm) =>
        Guarded(xRe, xIm, (xre, xim) =>
        {
            var yre = new Number(yRe);
            var yim = new Number(yIm);
            if ((yre.Mantissa != 0 || yim.Mantissa != 0) && xim.Mantissa != 0)
            {
                // A complex exponent: e^(x ln y), with angles in radians.
                var log = LogModulusAndArgument(yre, yim, StatusOf(AngleMode.Radians));
                var product = ComplexProduct(log.LogModulus, log.Argument, xre, xim);
                return ExponentialPolar(product.Re, product.Im);
            }
            if (yim.Mantissa != 0)
            {
                // A complex base and a real exponent: the same with the angle kept in degrees.
                var log = LogModulusAndArgument(yre, yim, StatusOf(AngleMode.Degrees));
                var product = ComplexProduct(log.LogModulus, log.Argument, xre, xim);
                var length = Exponential(product.Re);
                var (cos, sin) = CosineAndSine(product.Im, degrees: true);
                return (Number.Multiply(length, cos).RoundedToTen, Number.Multiply(sin, length).RoundedToTen);
            }
            // A real base, zero included; the imaginary part of the exponent is then ignored.
            var angle = Argument(yre, yim, StatusOf(AngleMode.Degrees));
            var size = Power(yre.Magnitude, xre);
            var (cosine, sine) = CosineAndSine(Number.Multiply(xre, angle), degrees: true);
            return (Number.Multiply(size, cosine).RoundedToTen, Number.Multiply(size, sine).RoundedToTen);
        });

    // ---- Complex trigonometric and hyperbolic functions ----

    /// <summary>
    /// sinh y and cosh y to thirteen digits for a ten-digit y. The sine comes from
    /// e^|y| - 1 = w as (w + w / (w + 1)) / 2, and the cosine from it as sqrt(1 + sinh²).
    /// </summary>
    private static (Number Sinh, Number Cosh) SinhAndCosh(Number y)
    {
        var sinh = y;
        if (y.Mantissa != 0 && y.Exponent > -8)
        {
            var (power, powerMinusOne) = ExponentialAndMinusOne(y.Magnitude);
            var sum = Number.Add(powerMinusOne, Number.Divide(powerMinusOne, power));
            sinh = Number.Multiply(sum, Number.Half).WithSign(y.Negative);
        }
        return (sinh, HypotenuseWithOne(sinh));
    }

    /// <summary>sqrt(1 + v²), or |v| when v is beyond the range of the machine.</summary>
    private static Number HypotenuseWithOne(Number v)
    {
        if (v.Mantissa / 1000 != 0 && v.Exponent > 99) return v.Magnitude;
        if (v.Mantissa / 1000 != 0 && v.Exponent < -99) return Number.One;
        return SquareRoot(Number.Add(Number.Multiply(v, v), Number.One));
    }

    /// <summary>sin(x + iy) for ten-digit x and y, the parts rounded but not range-checked.</summary>
    private static (Number, Number) Sine(Number x, Number y)
    {
        var (sinh, cosh) = SinhAndCosh(y);
        var (cosine, sine) = CosineAndSine(x);
        return (Number.Multiply(sine, cosh).RoundedToTen, Number.Multiply(cosine, sinh).RoundedToTen);
    }

    /// <summary>cos(x + iy).</summary>
    private static (Number, Number) Cosine(Number x, Number y)
    {
        var (sinh, cosh) = SinhAndCosh(y);
        var (cosine, sine) = CosineAndSine(x);
        return (Number.Multiply(cosine, cosh).RoundedToTen, Number.Multiply(sinh, sine).RoundedToTen.SignFlipped);
    }

    /// <summary>tan(x + iy).</summary>
    private static (Number, Number) Tangent(Number x, Number y)
    {
        var (sinh, cosh) = SinhAndCosh(y);
        var (cosine, sine) = CosineAndSine(x);
        var p = Number.Multiply(cosine, sine);
        var q = Number.Multiply(sinh, cosh);
        var d = Number.Add(Number.Multiply(sinh, sinh), Number.Multiply(cosine, cosine));
        return (Number.Divide(p, d).RoundedToTen, Number.Divide(q, d).RoundedToTen);
    }

    public static ComplexResult ComplexSin(DecimalFloat re, DecimalFloat im) => Guarded(re, im, Sine);

    public static ComplexResult ComplexCos(DecimalFloat re, DecimalFloat im) => Guarded(re, im, Cosine);

    public static ComplexResult ComplexTan(DecimalFloat re, DecimalFloat im) => Guarded(re, im, Tangent);

    /// <summary>The hyperbolic functions work on iz = -im + i re; sinh and tanh then multiply by -i.</summary>
    public static ComplexResult ComplexSinh(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (x, y) =>
        {
            var (real, imaginary) = Sine(y.SignFlipped, x);
            return (imaginary, real.SignFlipped);
        });

    public static ComplexResult ComplexCosh(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (x, y) => Cosine(y.SignFlipped, x));

    public static ComplexResult ComplexTanh(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (x, y) =>
        {
            var (real, imaginary) = Tangent(y.SignFlipped, x);
            return (imaginary, real.SignFlipped);
        });

    // ---- Complex arithmetic and roots ----

    /// <summary>y + x.</summary>
    public static ComplexResult ComplexAdd(DecimalFloat yRe, DecimalFloat yIm, DecimalFloat xRe, DecimalFloat xIm) =>
        Guarded(xRe, xIm, (xre, xim) =>
            (Number.Add(xre, new Number(yRe)).RoundedToTen, Number.Add(xim, new Number(yIm)).RoundedToTen));

    /// <summary>y - x, as (-x) + y.</summary>
    public static ComplexResult ComplexSubtract(DecimalFloat yRe, DecimalFloat yIm, DecimalFloat xRe, DecimalFloat xIm) =>
        Guarded(xRe, xIm, (xre, xim) =>
            (Number.Add(xre.Negated, new Number(yRe)).RoundedToTen, Number.Add(xim.Negated, new Number(yIm)).RoundedToTen));

    /// <summary>y × x.</summary>
    public static ComplexResult ComplexMultiply(DecimalFloat yRe, DecimalFloat yIm, DecimalFloat xRe, DecimalFloat xIm) =>
        Guarded(xRe, xIm, (xre, xim) =>
        {
            var product = ComplexProduct(xre, xim, new Number(yRe), new Number(yIm));
            return (product.Re.RoundedToTen, product.Im.RoundedToTen);
        });

    /// <summary>x².</summary>
    public static ComplexResult ComplexSquare(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (x, y) =>
        {
            var product = ComplexProduct(x, y, x, y);
            return (product.Re.RoundedToTen, product.Im.RoundedToTen);
        });

    /// <summary>y / x, as y times the conjugate of x over |x|². A zero divisor is Error 0.</summary>
    public static ComplexResult ComplexDivide(DecimalFloat yRe, DecimalFloat yIm, DecimalFloat xRe, DecimalFloat xIm) =>
        Guarded(xRe, xIm, (a, b) =>
        {
            if (Number.Add(b.Magnitude, a.Magnitude).Mantissa == 0) throw Failure.ImproperOperation();
            var product = ComplexProduct(a, b.Negated, new Number(yRe), new Number(yIm));
            var d = SumOfSquares(b, a);
            return (Number.Divide(product.Re, d).RoundedToTen, Number.Divide(product.Im, d).RoundedToTen);
        });

    /// <summary>1/x, as the conjugate of x over |x|². Zero is Error 0.</summary>
    public static ComplexResult ComplexReciprocal(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (a, b) =>
        {
            if (Number.Add(b.Magnitude, a.Magnitude).Mantissa == 0) throw Failure.ImproperOperation();
            var d = SumOfSquares(b, a);
            return (Number.Divide(a, d).RoundedToTen, Number.Divide(b.Negated, d).RoundedToTen);
        });

    /// <summary>|x|, with a zero imaginary part.</summary>
    public static ComplexResult ComplexAbs(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (a, b) => (Modulus(a, b).RoundedToTen, Number.Zero));

    /// <summary>
    /// The square root with a real part that is not negative: u = sqrt((|z| + |a|) / 2)
    /// and v = b / 2u, which change places when the real part a is negative.
    /// </summary>
    public static ComplexResult ComplexSqrt(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (a, b) =>
        {
            var u = SquareRoot(Number.Multiply(Number.Add(Modulus(a, b), a.Magnitude), Number.Half));
            var rounded = u.RoundedToTen;
            if (rounded.Mantissa == 0) return (Number.Zero, Number.Zero);
            var v = Number.Divide(b, u.Doubled).RoundedToTen;
            if (!a.Negative) return (rounded, v);
            return (v.Magnitude, rounded.WithSign(v.Negative));
        });

    // ---- Complex logarithms and polar form ----

    /// <summary>ln x: ln|x| and the argument in radians. Zero is Error 0.</summary>
    public static ComplexResult ComplexLn(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (a, b) =>
        {
            var log = LogModulusAndArgument(a, b, StatusOf(AngleMode.Radians));
            return (log.LogModulus.RoundedToTen, log.Argument.RoundedToTen);
        });

    /// <summary>log x: both parts of ln x divided by ln 10 at thirteen digits.</summary>
    public static ComplexResult ComplexLog(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (a, b) =>
        {
            var log = LogModulusAndArgument(a, b, StatusOf(AngleMode.Radians));
            var ln10Number = new Number(false, Ln10, 0);
            return (
                Number.Divide(log.LogModulus, ln10Number).RoundedToTen,
                Number.Divide(log.Argument, ln10Number).RoundedToTen);
        });

    /// <summary>To polar form: the magnitude in the real part and the angle in the imaginary part.</summary>
    public static ComplexResult ComplexToPolar(DecimalFloat re, DecimalFloat im, AngleMode mode) =>
        Guarded(re, im, (a, b) => (Modulus(a, b).RoundedToTen, Argument(a, b, StatusOf(mode)).RoundedToTen));

    /// <summary>To rectangular form: <paramref name="re"/> is the magnitude and <paramref name="im"/> the angle.</summary>
    public static ComplexResult ComplexToRectangular(DecimalFloat re, DecimalFloat im, AngleMode mode) =>
        Guarded(re, im, (radius, angle) =>
        {
            var parts = Rectangular(angle, radius, mode);
            return (parts.First.RoundedToTen, parts.Second.RoundedToTen);
        });

    // ---- Complex inverse trigonometric and hyperbolic functions ----

    /// <summary>
    /// The arc sine, or with <paramref name="arcCosine"/> the arc cosine, of a + ib, as ten-digit parts.
    ///
    /// With p = |z + 1| and q = |z - 1|, the imaginary part is the logarithm of a
    /// quantity built from p + q and the real part an arc sine or arc tangent of one
    /// built from 2a / (p + q). The differences p - (|a| + 1) and q - ||a| - 1| are
    /// found as b² over the matching sums, so that nothing is lost to cancellation.
    /// </summary>
    private static (Number Re, Number Im) ArcSineOfComplex(Number a, Number b, bool arcCosine)
    {
        var aPlusOne = Number.Add(a.Magnitude, Number.One);
        var bSquared = Number.Multiply(b, b);
        var p = SquareRoot(Number.Add(bSquared, Number.Multiply(aPlusOne, aPlusOne)));
        var t1 = Number.Divide(bSquared, Number.Add(p, aPlusOne));
        var aMinusOne = Number.Add(a.Magnitude, Number.MinusOne);
        var q = SquareRoot(Number.Add(bSquared, Number.Multiply(aMinusOne, aMinusOne)));
        var s2 = Number.Add(aMinusOne.Magnitude, q);
        var t2 = s2.Mantissa >= 1000 ? Number.Divide(bSquared, s2) : s2;
        var u = Number.Add(t1, t2);
        var v = Number.Add(t1, s2);
        var (w, other) = aMinusOne.Negative ? (u, v) : (v, u);
        var wPlusTwo = Number.Add(w, Number.Two);
        var h = Number.Multiply(w, Number.Half);
        var root = SquareRoot(Number.Multiply(h, Number.Add(h, Number.Two)).Magnitude);
        var im = NaturalLogOnePlus(Number.Add(root, h)).RoundedToTen;
        var imNegative = b.Mantissa != 0 ? b.Negative : !a.Negative;
        if (arcCosine) imNegative = !imNegative;
        im = im.Mantissa != 0 ? im.WithSign(imNegative) : Number.Zero;

        var status = TrigStatus.ArcSine | TrigStatus.Bit13 | TrigStatus.Radians | TrigStatus.Grads;
        if (arcCosine) status |= TrigStatus.Complement;
        var g = Number.Divide(other, wPlusTwo);
        Number re;
        if (!Number.Add(g, new Number(true, 2_999_999_999_000, -1)).Negative)
        {
            var x = Number.Divide(a.Doubled, wPlusTwo);
            re = ArcTangent(x, status, signInC: x.RoundedToTen.Negative);
        }
        else
        {
            var addPi = false;
            if (arcCosine)
            {
                addPi = true;
                status &= ~TrigStatus.Complement;
            }
            else
            {
                status |= TrigStatus.Complement;
            }
            root = SquareRoot(Number.Multiply(g.Negated, Number.Add(g.Negated, Number.Two)).Magnitude);
            re = ArcTangent(root, status);
            if (a.Negative)
            {
                re = re.Negated;
                if (addPi) re = Number.Add(re, PiNumber);
            }
        }
        return (re.RoundedToTen, im);
    }

    public static ComplexResult ComplexAsin(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (a, b) =>
        {
            var result = ArcSineOfComplex(a, b, arcCosine: false);
            return (result.Re, result.Im);
        });

    public static ComplexResult ComplexAcos(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (a, b) =>
        {
            var result = ArcSineOfComplex(a, b, arcCosine: true);
            return (result.Re, result.Im);
        });

    /// <summary>asinh z = -i asin(iz).</summary>
    public static ComplexResult ComplexAsinh(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (x, y) =>
        {
            var result = ArcSineOfComplex(y.Negated, x, arcCosine: false);
            return (result.Im, result.Re.Negated);
        });

    /// <summary>acosh z = ±i acos z, with the sign that makes the real part positive.</summary>
    public static ComplexResult ComplexAcosh(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (a, b) =>
        {
            var result = ArcSineOfComplex(a, b, arcCosine: true);
            if (result.Im.Mantissa != 0 && !result.Im.Negative) return (result.Im, result.Re.Negated);
            return (result.Im.Negated, result.Re);
        });

    /// <summary>
    /// The arc tangent of a + ib, as ten-digit parts. The imaginary part is
    /// ln(1 + 4|b| / (a² + (|b| - 1)²)) / 4 and the real part half the angle of
    /// (1 - a² - b²) + 2ai. At ±i the imaginary part overflows.
    /// </summary>
    private static (Number Re, Number Im) ArcTangentOfComplex(Number a, Number b)
    {
        var bMinusOne = Number.Add(b.Magnitude, Number.MinusOne);
        var aSquared = Number.Multiply(a, a);
        var d = Number.Add(aSquared, Number.Multiply(bMinusOne, bMinusOne));
        Number im;
        if (d.RoundedToTen.Mantissa == 0)
        {
            im = new Number(false, 9_999_999_999_000, 100);
        }
        else
        {
            var x = Number.Multiply(Number.Divide(b.Magnitude, d), Number.Four);
            im = Number.Divide(NaturalLogOnePlus(x), Number.Four).RoundedToTen;
        }
        im = im.WithSign(b.Negative);
        var bPlusOne = Number.Add(bMinusOne, Number.Two);
        var oneMinus = Number.Add(aSquared, Number.Multiply(bMinusOne, bPlusOne)).Negated;
        var twice = a.Doubled;
        var theta = Argument(oneMinus, twice, StatusOf(AngleMode.Radians));
        if (twice.Mantissa < 1000) theta = theta.WithSign(b.Negative);
        return (Number.Multiply(theta, Number.Half).RoundedToTen, im);
    }

    public static ComplexResult ComplexAtan(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (a, b) =>
        {
            var result = ArcTangentOfComplex(a, b);
            return (result.Re, result.Im);
        });

    /// <summary>atanh z = -i atan(iz).</summary>
    public static ComplexResult ComplexAtanh(DecimalFloat re, DecimalFloat im) =>
        Guarded(re, im, (x, y) =>
        {
            var result = ArcTangentOfComplex(y.Negated, x);
            return (result.Im, result.Re.Negated);
        });

    // ---- Real results ----

    /// <summary>What a real function leaves in X, and for the coordinate conversions in Y.</summary>
    /// <param name="Value">The result, or X as it was if there was an Error.</param>
    /// <param name="Overflow">Set when a result went past 9.999999999 × 10^99 and was held there.</param>
    /// <param name="Error">The number of the Error shown, if any.</param>
    /// <param name="Second">The second result of a conversion to polar or rectangular form, which goes to Y.</param>
    public readonly record struct RealResult(DecimalFloat Value, bool Overflow, int? Error, DecimalFloat? Second = null);

    /// <summary>A thirteen-digit result rounded to ten digits and range-checked.</summary>
    public static RealResult ToRealResult(Number value)
    {
        var overflow = false;
        var result = value.RoundedToTen.RangeChecked(ref overflow);
        return new RealResult(result.ToDecimalFloat(), overflow, null);
    }

    /// <summary>Two results, for X and Y. Y is range-checked first, and either overflowing sets the flag.</summary>
    public static RealResult ToRealResult(Number x, Number y)
    {
        var overflow = false;
        var second = y.RoundedToTen.RangeChecked(ref overflow);
        var first = x.RoundedToTen.RangeChecked(ref overflow);
        return new RealResult(first.ToDecimalFloat(), overflow, null, second.ToDecimalFloat());
    }

    /// <summary>Runs a function of X. An Error leaves X as it was.</summary>
    private static RealResult Real(DecimalFloat x, Func<Number, Number> body)
    {
        try
        {
            return ToRealResult(body(new Number(x)));
        }
        catch (Failure failure)
        {
            return new RealResult(x, false, failure.Code);
        }
    }

    /// <summary>Runs a function of X with two results.</summary>
    private static RealResult RealPair(DecimalFloat x, Func<Number, (Number, Number)> body)
    {
        try
        {
            var (first, second) = body(new Number(x));
            return ToRealResult(first, second);
        }
        catch (Failure failure)
        {
            return new RealResult(x, false, failure.Code);
        }
    }

    // ---- Real logarithms, exponentials and powers ----

    /// <summary>ln x. Zero or a negative number is Error 0.</summary>
    public static RealResult RealLn(DecimalFloat x) => Real(x, NaturalLog);

    /// <summary>log x, as ln x divided by ln 10 at thirteen digits.</summary>
    public static RealResult RealLog(DecimalFloat x) =>
        Real(x, n => Number.Divide(NaturalLog(n), new Number(false, Ln10, 0)));

    /// <summary>e^x.</summary>
    public static RealResult RealExp(DecimalFloat x) => Real(x, Exponential);

    /// <summary>10^x, as e^(x ln 10) with all fourteen digits of the product.</summary>
    public static RealResult RealTenToX(DecimalFloat x) =>
        Real(x, n => ExponentialOfProduct(new Number(false, Ln10, 0), n));

    /// <summary>Whether a number is an odd integer, or null if it has a fraction.</summary>
    private static bool? IsOddInteger(Number x)
    {
        var e = x.Exponent;
        if (e < 0) return x.Mantissa != 0 ? null : false;
        if (e >= 13) return false;
        if (e < 12 && x.Mantissa % PowersOfTen[12 - e] != 0) return null;
        return x.Mantissa / PowersOfTen[12 - e] % 2 == 1;
    }

    /// <summary>
    /// y^x, as e^(x ln|y|). A negative y needs a whole x, and the result is then
    /// negative when x is odd. Zero to a power that is not positive is Error 0.
    /// </summary>
    public static RealResult RealPower(DecimalFloat y, DecimalFloat x) =>
        Real(x, power =>
        {
            var b = new Number(y);
            var negate = false;
            if (b.Negative) negate = IsOddInteger(power) ?? throw Failure.ImproperOperation();
            if (b.Mantissa == 0)
            {
                if (power.Mantissa == 0 || power.Negative) throw Failure.ImproperOperation();
                return Number.Zero;
            }
            var result = ExponentialOfProduct(NaturalLog(b.Magnitude), power);
            return negate ? result.Negated : result;
        });

    /// <summary>The square root. A negative number is Error 0.</summary>
    public static RealResult RealSqrt(DecimalFloat x) => Real(x, SquareRoot);

    /// <summary>1/x. Zero is Error 0.</summary>
    public static RealResult RealReciprocal(DecimalFloat x) => Real(x, n => Number.Divide(Number.One, n));

    /// <summary>x².</summary>
    public static RealResult RealSquare(DecimalFloat x) => Real(x, n => Number.Multiply(n, n));

    /// <summary>x percent of y, with y the multiplicand.</summary>
    public static RealResult RealPercent(DecimalFloat y, DecimalFloat x) =>
        Real(x, n => Number.Multiply(new Number(y), n.Scaled(-2)));

    /// <summary>The percent difference of x from y: (x - y) / (y / 100). A zero y is Error 0.</summary>
    public static RealResult RealPercentChange(DecimalFloat y, DecimalFloat x) =>
        Real(x, n =>
        {
            var b = new Number(y);
            return Number.Divide(Number.Add(n, b.Negated), b.Scaled(-2));
        });

    // ---- Real trigonometry ----

    private enum Circular
    {
        Sine, Cosine, Tangent,
    }

    /// <summary>
    /// The sine, cosine or tangent of a ten-digit angle, to thirteen digits. The angle
    /// is reduced to an eighth of a turn; its tangent or cotangent t, whichever the
    /// quadrant calls for, is the answer for the tangent, and 1 / sqrt(1 + t²) for the
    /// sine and cosine.
    /// </summary>
    private static Number CircularFunction(Number x, AngleMode mode, Circular function)
    {
        var quadrant = new Quadrant
        {
            Exchange = function == Circular.Sine,
            TwoSigns = function != Circular.Tangent,
        };
        if (x.Negative)
        {
            quadrant.NegateSecond = true;
            if (function != Circular.Cosine) quadrant.Negate = true;
        }
        var theta = ReducedAngle(x.Mantissa, x.Exponent, mode, quadrant);
        var t = quadrant.Exchange ? ReducedCotangent(theta) : ReducedTangent(theta);
        if (function == Circular.Tangent)
        {
            // The tangent of a quarter turn is left positive, to overflow.
            if (t == InfiniteTangent) return t;
        }
        else
        {
            t = Number.Divide(Number.One, HypotenuseWithOne(t.Mantissa == 0 ? Number.Zero : t));
        }
        return quadrant.Negate ? t.Negated : t;
    }

    public static RealResult RealSin(DecimalFloat x, AngleMode mode) =>
        Real(x, n => CircularFunction(n, mode, Circular.Sine));

    public static RealResult RealCos(DecimalFloat x, AngleMode mode) =>
        Real(x, n => CircularFunction(n, mode, Circular.Cosine));

    public static RealResult RealTan(DecimalFloat x, AngleMode mode) =>
        Real(x, n => CircularFunction(n, mode, Circular.Tangent));

    /// <summary>The arc sine. Above 1 in magnitude is Error 0.</summary>
    public static RealResult RealAsin(DecimalFloat x, AngleMode mode) =>
        Real(x, n => ArcTangent(n, StatusOf(mode) | TrigStatus.ArcSine | TrigStatus.Bit13, signInC: n.Negative));

    /// <summary>The arc cosine. Above 1 in magnitude is Error 0.</summary>
    public static RealResult RealAcos(DecimalFloat x, AngleMode mode) =>
        Real(x, n => ArcTangent(
            n, StatusOf(mode) | TrigStatus.ArcSine | TrigStatus.Bit13 | TrigStatus.Complement, signInC: n.Negative));

    public static RealResult RealAtan(DecimalFloat x, AngleMode mode) =>
        Real(x, n => ArcTangent(n, StatusOf(mode), signInC: n.Negative));

    /// <summary>To polar form: the magnitude of x + iy goes to X and its angle to Y.</summary>
    public static RealResult RealToPolar(DecimalFloat x, DecimalFloat y, AngleMode mode) =>
        RealPair(x, n =>
        {
            var other = new Number(y);
            return (Modulus(n, other), Argument(n, other, StatusOf(mode)));
        });

    /// <summary>
    /// To rectangular form: <paramref name="x"/> is the magnitude and <paramref name="y"/> the angle; r cos goes to X
    /// and r sin to Y.
    /// </summary>
    public static RealResult RealToRectangular(DecimalFloat x, DecimalFloat y, AngleMode mode) =>
        RealPair(x, radius =>
        {
            var parts = Rectangular(new Number(y), radius, mode);
            return (parts.First, parts.Second);
        });

    /// <summary>Degrees to radians: x times π/2, over 90.</summary>
    public static RealResult RealToRadians(DecimalFloat x) =>
        Real(x, n => Number.Divide(Number.Multiply(HalfPiNumber, n), Number.Ninety));

    /// <summary>Radians to degrees: x times 90, over π/2.</summary>
    public static RealResult RealToDegrees(DecimalFloat x) =>
        Real(x, n => Number.Divide(Number.Multiply(n, Number.Ninety), HalfPiNumber));

    // ---- Hours, minutes and seconds ----

    /// <summary>
    /// The digit position where the fraction of the minutes starts, or null when the
    /// number is too large to have minutes and seconds among its ten digits.
    /// </summary>
    private static int? MinutesPosition(int exponent)
    {
        if (exponent >= 9) return null;
        if (exponent <= -3) return 12;
        return 9 - exponent;
    }

    /// <summary>
    /// Decimal hours to hours, minutes and seconds as H.MMSS. Each of the two
    /// fractions is multiplied by 0.6 in place, by taking off four tenths of it, and
    /// the number is rounded to ten digits after each.
    /// </summary>
    public static Number ToHoursMinutesSeconds(Number x)
    {
        if (x.Mantissa == 0 || MinutesPosition(x.Exponent) is not { } position) return x;
        var c = x.Mantissa;
        foreach (var place in new[] { Math.Min(position + 2, 13), position })
        {
            var modulus = PowersOfTen[place + 1];
            var fraction = c % modulus;
            c = c - fraction + (fraction - 4 * (fraction / 10)) % modulus;
            c = (c + c % 1000) % TenTo14;
            c -= c % 1000;
        }
        return Number.Normalized(x.Negative, c, x.Exponent);
    }

    /// <summary>
    /// H.MMSS to decimal hours. Each of the two fractions is divided by 0.6 in place,
    /// as the sum of the series 1 + 0.6 + 0.06 + ... times it.
    /// </summary>
    public static Number ToDecimalHours(Number x)
    {
        if (x.Mantissa == 0 || MinutesPosition(x.Exponent) is not { } position) return x;
        var c = x.Mantissa;
        ulong a = 0;
        foreach (var place in new[] { position, Math.Min(position + 2, 13) })
        {
            var modulus = PowersOfTen[place + 1];
            var g = (c % modulus / 10 + a) % modulus;
            c -= c % modulus;
            var term = (g - 4 * (g / 10)) % modulus;
            while (true)
            {
                g = (g + term) % modulus;
                term /= 10;
                if (term == 0) break;
            }
            a = g;
        }
        a = (a * 10 + c) % TenTo14;
        return Number.Normalized(x.Negative, a, x.Exponent);
    }

    /// <summary>Decimal hours to H.MMSS.</summary>
    public static RealResult RealToHMS(DecimalFloat x) => Real(x, ToHoursMinutesSeconds);

    /// <summary>H.MMSS to decimal hours.</summary>
    public static RealResult RealToHours(DecimalFloat x) => Real(x, ToDecimalHours);

    // ---- Real hyperbolic functions ----

    /// <summary>Zero or below 10^-7 in magnitude, where the hyperbolic functions are x or 1.</summary>
    private static bool IsTinyForHyperbolic(Number x) => x.Mantissa == 0 || x.Exponent < -7;

    /// <summary>
    /// sinh|x|, or with <paramref name="tangent"/> tanh|x|, to thirteen digits. With w = e^|x| - 1 kept
    /// accurate for a small x, e^x - e^-x is w + w / e^x.
    /// </summary>
    private static Number HyperbolicSine(Number x, bool tangent)
    {
        var (power, powerMinusOne) = ExponentialAndMinusOne(x.Magnitude);
        var difference = Number.Add(powerMinusOne, Number.DivideRaw(powerMinusOne, power));
        if (!tangent) return Number.Multiply(difference, Number.Half);
        return Number.Divide(difference, Number.Add(power, Number.Divide(Number.One, power)));
    }

    public static RealResult RealSinh(DecimalFloat x) =>
        Real(x, n =>
        {
            if (IsTinyForHyperbolic(n)) return n;
            return HyperbolicSine(n, tangent: false).RoundedToTen.WithSign(n.Negative);
        });

    public static RealResult RealTanh(DecimalFloat x) =>
        Real(x, n =>
        {
            if (IsTinyForHyperbolic(n)) return n;
            return HyperbolicSine(n, tangent: true).RoundedToTen.WithSign(n.Negative);
        });

    /// <summary>cosh x, as (e^|x| + 1 / e^|x|) / 2.</summary>
    public static RealResult RealCosh(DecimalFloat x) =>
        Real(x, n =>
        {
            if (IsTinyForHyperbolic(n)) return Number.One;
            var power = Exponential(n.Magnitude);
            return Number.Multiply(Number.Add(power, Number.Divide(Number.One, power)), Number.Half);
        });

    /// <summary>asinh x, as ln(1 + |x| + x² / (1 + sqrt(1 + x²))).</summary>
    public static RealResult RealAsinh(DecimalFloat x) =>
        Real(x, n =>
        {
            if (IsTinyForHyperbolic(n)) return n;
            var square = Number.Multiply(n, n);
            var y = Number.Divide(square, Number.Add(SquareRoot(Number.Add(square, Number.One)), Number.One));
            return NaturalLogOnePlus(Number.Add(y, n.Magnitude)).RoundedToTen.WithSign(n.Negative);
        });

    /// <summary>acosh x, as ln(1 + (x - 1) + sqrt((x - 1)(x + 1))). Below 1 is Error 0.</summary>
    public static RealResult RealAcosh(DecimalFloat x) =>
        Real(x, n =>
        {
            var less = Number.Add(n, Number.MinusOne);
            var root = SquareRoot(Number.Multiply(less, Number.Add(Number.One, n)));
            return NaturalLogOnePlus(Number.Add(less, root));
        });

    /// <summary>atanh x, as ln(1 + 2|x| / (1 - |x|)) / 2. At ±1 it overflows, and beyond is Error 0.</summary>
    public static RealResult RealAtanh(DecimalFloat x) =>
        Real(x, n =>
        {
            if (IsTinyForHyperbolic(n)) return n;
            if (n.Mantissa == TenTo12 && n.Exponent == 0) return new Number(n.Negative, 9_999_999_999_000, 100);
            var twice = Number.Add(n, n).Magnitude;
            var ratio = Number.Divide(twice, Number.Add(Number.One, n.Magnitude.Negated));
            return Number.Multiply(NaturalLogOnePlus(ratio), Number.Half).RoundedToTen.WithSign(n.Negative);
        });

    // ---- Factorial, gamma, permutations and combinations ----

    /// <summary>
    /// n! for n from 0 to 99, by repeated addition in a twelve-digit register, as a
    /// ten-digit value. The final rounding doubles the three guard digits and then
    /// has the exponent added on top of them as well, as the firmware does, so a
    /// large exponent can round up a value below one half.
    /// </summary>
    private static Number FactorialOfInteger(int n)
    {
        var tens = n / 10;
        var units = n % 10;
        var product = PowersOfTen[11];
        ulong previous;
        var exponent = 0;
        while (true)
        {
            if (product >= TenTo12)
            {
                product /= 10;
                exponent += 1;
            }
            var a = (ulong)units * product;
            if (tens > 0)
            {
                a = a / 10 + 1 + (ulong)tens * product;
                exponent += 1;
            }
            previous = product;
            product = a;
            units -= 1;
            if (units < 0)
            {
                units = 9;
                tens -= 1;
                if (tens < 0) break;
            }
        }
        var rounded = previous * 10;
        rounded = (rounded + rounded % 1000) % TenTo13 + (ulong)exponent;
        return new Number(false, rounded - rounded % 1000, exponent);
    }

    /// <summary>
    /// How many factors x + 1, x + 2, ... the argument of the gamma series is raised
    /// by: the whole part of 3 - x, and not below zero.
    /// </summary>
    private static Number GammaShift(Number x)
    {
        var distance = Number.Add(x.Negated, new Number(false, 3 * TenTo12, 0)).RoundedToTen;
        return distance.Negative ? Number.Zero : distance.IntegerPart;
    }

    /// <summary>
    /// x! = Γ(x + 1) for a ten-digit x that is not a whole number in range. The
    /// argument is raised to 3 or more, the logarithm of the gamma function is found
    /// from a continued fraction in z², and the factors it was raised by are divided out.
    /// </summary>
    private static Number Gamma(Number x)
    {
        var k = GammaShift(x);
        var z = Number.Add(Number.Add(k, x), Number.One);
        var w = Number.Multiply(Number.Multiply(z, z), new Number(false, 1_200_000_000_000, 1));
        var t = Number.Divide(
            new Number(true, 4_959_200_000_000, 2),
            Number.Add(w, new Number(false, 5_500_000_000_000, 1)));
        t = Number.Divide(
            new Number(true, 5_359_200_000_000, 2),
            Number.Add(w, Number.Add(t, new Number(false, 3_034_800_000_000, 1))));
        var p = Number.Add(t, new Number(false, 6_535_100_000_000, 1));
        t = Number.Divide(
            new Number(true, 8_480_000_000_000, 0),
            Number.Add(Number.Multiply(w, new Number(false, 7 * TenTo12, 0)), p));
        var d = Number.Add(w, Number.Add(t, new Number(false, 4 * TenTo12, -1)));
        // ln sqrt(2π).
        var logRootTwoPi = new Number(false, 9_189_385_332_070, -1);
        var s2 = Number.Add(z.Negated, Number.Add(Number.Divide(z, d), logRootTwoPi));
        var minusHalf = new Number(true, 5 * TenTo12, -1);
        var logGamma = Number.Add(Number.Multiply(NaturalLog(z), Number.Add(z, minusHalf)), s2);
        var g = Exponential(logGamma);
        while (k.Mantissa != 0)
        {
            g = Number.Divide(g, Number.Add(k, x));
            k = Number.Add(k, Number.MinusOne);
        }
        return g;
    }

    /// <summary>
    /// x!, by the integer routine for whole numbers from 0 to 99 and the gamma
    /// function otherwise. A negative whole number overflows.
    /// </summary>
    public static Number Factorial(Number x)
    {
        var e = x.Exponent;
        if (x.Mantissa != 0 && e < 0) return Gamma(x).RoundedToTen;
        if (x.IsWhole)
        {
            if (x.Negative) return new Number(true, TenTo12, 100);
            if (e >= 2) return new Number(false, x.Mantissa, e + 100);
            return FactorialOfInteger((int)(x.Mantissa / PowersOfTen[12 - e]));
        }
        if (e >= 2) return x.Negative ? Number.Zero : new Number(false, TenTo12, 100);
        return Gamma(x).RoundedToTen;
    }

    /// <summary>x!, or Γ(x + 1) when x is not a whole number.</summary>
    public static RealResult RealFactorial(DecimalFloat x) => Real(x, Factorial);

    /// <summary>Whether a number can be a count: a whole number that is not negative.</summary>
    private static bool IsCount(Number t) => !t.Negative && t.IsWhole;

    /// <summary>
    /// Permutations or combinations of y things taken x at a time, as a running
    /// product of ten-digit factors that stops once it overflows. For combinations
    /// the smaller of x and y - x is the number of factors, and each is divided by
    /// its index. Anything but whole numbers with x no more than y is Error 0.
    /// </summary>
    private static Number Arrangements(Number x, Number y, bool combinations)
    {
        if (!IsCount(x) || !IsCount(y) || (y.Mantissa != 0 && y.Exponent >= 10)) throw Failure.ImproperOperation();
        var @base = Number.Add(y, x.Negated).RoundedToTen;
        if (@base.Negative) throw Failure.ImproperOperation();
        var count = x;
        if (combinations && Number.Add(@base, x.Negated).RoundedToTen.Negative) (@base, count) = (x, @base);
        if (count.Mantissa == 0) return Number.One;
        var i = Number.One;
        var product = Number.Add(Number.One, @base);
        while (i != count)
        {
            i = Number.Add(i, Number.One).RoundedToTen;
            var factor = Number.Add(i, @base);
            if (combinations) factor = Number.Divide(factor, i);
            product = Number.Multiply(factor, product);
            if (product.RoundedToTen.Exponent > 99) break;
        }
        return product.RoundedToTen;
    }

    /// <summary>Py,x: the permutations of y things taken x at a time.</summary>
    public static RealResult RealPermutations(DecimalFloat y, DecimalFloat x) =>
        Real(x, n => Arrangements(n, new Number(y), combinations: false));

    /// <summary>Cy,x: the combinations of y things taken x at a time.</summary>
    public static RealResult RealCombinations(DecimalFloat y, DecimalFloat x) =>
        Real(x, n => Arrangements(n, new Number(y), combinations: true));
}
