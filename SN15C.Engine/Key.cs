// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN15C.Engine;

/// <summary>The 39 physical keys, named by their primary legend.</summary>
public enum Key
{
    Sqrt, Ex, Tenx, Yx, Inv, Chs, D7, D8, D9, Divide,
    Sst, Gto, Sin, Cos, Tan, Eex, D4, D5, D6, Multiply,
    Rs, Gsb, RollDown, Swap, Bsp, Enter, D1, D2, D3, Subtract,
    On, ShiftF, ShiftG, Sto, Rcl, D0, Dot, SigmaPlus, Add,
}

public static class KeyExtensions
{
    /// <summary>
    /// The key with a name as the Swift original and the recorded fixtures write it,
    /// such as <c>shiftF</c> or <c>d7</c>.
    /// </summary>
    public static Key? Parse(string name)
    {
        if (name.Length == 0 || !char.IsAsciiLetter(name[0])) return null;
        return Enum.TryParse<Key>(name, ignoreCase: true, out var key) && Enum.IsDefined(key) ? key : null;
    }

    /// <summary>Keycode shown in Program mode: the digit for digit keys, otherwise row then column.</summary>
    public static string Keycode(this Key key)
    {
        if (key.Digit() is { } digit) return digit.ToString();
        return key switch
        {
            Key.Sqrt => "11",
            Key.Ex => "12",
            Key.Tenx => "13",
            Key.Yx => "14",
            Key.Inv => "15",
            Key.Chs => "16",
            Key.Divide => "10",
            Key.Sst => "21",
            Key.Gto => "22",
            Key.Sin => "23",
            Key.Cos => "24",
            Key.Tan => "25",
            Key.Eex => "26",
            Key.Multiply => "20",
            Key.Rs => "31",
            Key.Gsb => "32",
            Key.RollDown => "33",
            Key.Swap => "34",
            Key.Bsp => "35",
            Key.Enter => "36",
            Key.Subtract => "30",
            Key.On => "41",
            Key.ShiftF => "42",
            Key.ShiftG => "43",
            Key.Sto => "44",
            Key.Rcl => "45",
            Key.Dot => "48",
            Key.SigmaPlus => "49",
            _ => "40",
        };
    }

    /// <summary>Value of the key when used as a digit.</summary>
    public static int? Digit(this Key key) => key switch
    {
        Key.D0 => 0,
        Key.D1 => 1,
        Key.D2 => 2,
        Key.D3 => 3,
        Key.D4 => 4,
        Key.D5 => 5,
        Key.D6 => 6,
        Key.D7 => 7,
        Key.D8 => 8,
        Key.D9 => 9,
        _ => null,
    };

    /// <summary>0 to 4 for the five keys whose gold legends are the letters A to E.</summary>
    public static int? Letter(this Key key) => key switch
    {
        Key.Sqrt => 0,
        Key.Ex => 1,
        Key.Tenx => 2,
        Key.Yx => 3,
        Key.Inv => 4,
        _ => null,
    };
}
