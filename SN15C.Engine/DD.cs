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
/// A number held as the unevaluated sum of two doubles, good for about 31 decimal digits.
///
/// The calculator's numbers have ten digits. Working out a function with three times
/// that many, then rounding once, plays the part of the extra digits the real machine
/// carries internally.
/// </summary>
public readonly struct DD
{
    public readonly double Hi;
    public readonly double Lo;

    public DD(double value)
    {
        Hi = value;
        Lo = 0;
    }

    public DD(double hi, double lo)
    {
        Hi = hi;
        Lo = lo;
    }

    public static readonly DD Zero = new(0);
    public static readonly DD One = new(1);

    /// <summary>Powers of ten from 10^0 to 10^130.</summary>
    public static readonly DD[] PowersOfTen = MakePowersOfTen();

    private static DD[] MakePowersOfTen()
    {
        var powers = new DD[131];
        powers[0] = One;
        for (var i = 1; i < powers.Length; i++) powers[i] = powers[i - 1] * new DD(10);
        return powers;
    }

    public bool IsZero => Hi == 0;
    public bool IsNegative => Hi < 0;
    public DD Negated => new(-Hi, -Lo);
    public DD Magnitude => Hi < 0 ? Negated : this;
    public double Value => Hi + Lo;

    /// <summary>The exact sum of two doubles.</summary>
    private static DD TwoSum(double a, double b)
    {
        var sum = a + b;
        var virtualPart = sum - a;
        return new DD(sum, (a - (sum - virtualPart)) + (b - virtualPart));
    }

    /// <summary>The exact sum of two doubles, where the first is the larger in magnitude.</summary>
    private static DD QuickTwoSum(double a, double b)
    {
        var sum = a + b;
        return new DD(sum, b - (sum - a));
    }

    /// <summary>The exact product of two doubles.</summary>
    private static DD TwoProduct(double a, double b)
    {
        var product = a * b;
        return new DD(product, Math.FusedMultiplyAdd(a, b, -product));
    }

    public static DD operator +(DD a, DD b)
    {
        var sum = TwoSum(a.Hi, b.Hi);
        var tail = TwoSum(a.Lo, b.Lo);
        sum = QuickTwoSum(sum.Hi, sum.Lo + tail.Hi);
        return QuickTwoSum(sum.Hi, sum.Lo + tail.Lo);
    }

    public static DD operator -(DD a, DD b) => a + b.Negated;

    public static DD operator *(DD a, DD b)
    {
        var product = TwoProduct(a.Hi, b.Hi);
        return QuickTwoSum(product.Hi, product.Lo + (a.Hi * b.Lo + a.Lo * b.Hi));
    }

    public static DD operator /(DD a, DD b)
    {
        var first = a.Hi / b.Hi;
        var remainder = a - b * new DD(first);
        var second = remainder.Hi / b.Hi;
        remainder = remainder - b * new DD(second);
        var third = remainder.Hi / b.Hi;
        return QuickTwoSum(first, second) + new DD(third);
    }

    public static bool operator <(DD a, DD b) => a.Hi < b.Hi || (a.Hi == b.Hi && a.Lo < b.Lo);
    public static bool operator >(DD a, DD b) => b < a;

    /// <summary>
    /// The largest whole number no greater in magnitude than this one. A number that
    /// falls short of a whole number only by the error of the arithmetic counts as
    /// that whole number.
    /// </summary>
    public DD Truncated
    {
        get
        {
            var size = Magnitude;
            var nudged = size + new DD(size.Hi * 1e-25);
            var whole = Math.Floor(nudged.Hi);
            if (whole > nudged.Hi || (whole == nudged.Hi && nudged.Lo < 0)) whole -= 1;
            var result = whole == nudged.Hi ? new DD(whole, Math.Floor(nudged.Lo)) : new DD(whole);
            return IsNegative ? result.Negated : result;
        }
    }

    // ---- Functions ----

    public DD Exponential
    {
        get
        {
            var e = Math.Exp(Hi);
            return new DD(e) + new DD(e * Lo);
        }
    }

    /// <summary>ln(1 + x), accurate for a small x. .NET has no log1p of its own that is.</summary>
    private static double LogOnePlus(double x)
    {
        var u = 1 + x;
        if (u == 1) return x;
        return Math.Log(u) * x / (u - 1);
    }

    /// <summary>The natural logarithm, taking care close to 1 where the answer is small.</summary>
    public DD Logarithm
    {
        get
        {
            var excess = this - One;
            if (Math.Abs(excess.Hi) < 0.25)
                return new DD(LogOnePlus(excess.Hi)) + new DD(excess.Lo / (1 + excess.Hi));
            return new DD(Math.Log(Hi)) + new DD(Lo / Hi);
        }
    }
}
