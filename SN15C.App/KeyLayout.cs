// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using CalcKey = SN15C.Engine.Key;

namespace SN15C.App;

/// <summary>
/// Legends and grid position for one key on the 4 × 10 keyboard.
///
/// Legend strings use a little markup: <c>{x}</c> is an italic serif variable,
/// <c>|I|</c> an upright serif letter, <c>[n]</c> a subscript,
/// <c>‹x›</c> an italic serif variable as tall as the capitals beside it,
/// <c>«x»</c> a heavier, sturdier italic variable for a key face,
/// a thin space (U+2009) or hair space (U+200A) a small fixed gap,
/// and <c>&lt;x&gt;</c> a heavy italic superscript for a key face.
/// </summary>
internal sealed record KeySpec(CalcKey Key, string Label, string? F, string? G, int Row, int Col);

/// <summary>A gold bracket grouping several f-shifted legends (CLEAR).</summary>
internal sealed record KeyGroup(string Title, int Row, int FirstCol, int LastCol);

internal static class KeyLayout
{
    private static KeySpec Spec(CalcKey key, string label, int row, int col, string? f = null, string? g = null) =>
        new(key, label, f, g, row, col);

    public static readonly KeySpec[] Keys =
    [
        Spec(CalcKey.Sqrt, "√«x»", 0, 0, f: "A", g: "‹x›²"),
        Spec(CalcKey.Ex, "«e»<x>", 0, 1, f: "B", g: "LN"),
        Spec(CalcKey.Tenx, "10<x>", 0, 2, f: "C", g: "LOG"),
        Spec(CalcKey.Yx, "«y»<x>", 0, 3, f: "D", g: "%"),
        Spec(CalcKey.Inv, "1/«x»", 0, 4, f: "E", g: "Δ%"),
        Spec(CalcKey.Chs, "CHS", 0, 5, f: "MATRIX", g: "ABS"),
        Spec(CalcKey.D7, "7", 0, 6, f: "FIX", g: "DEG"),
        Spec(CalcKey.D8, "8", 0, 7, f: "SCI", g: "RAD"),
        Spec(CalcKey.D9, "9", 0, 8, f: "ENG", g: "GRD"),
        Spec(CalcKey.Divide, "÷", 0, 9, f: "SOLVE", g: "‹x›≤‹y›"),

        Spec(CalcKey.Sst, "SST", 1, 0, f: "LBL", g: "BST"),
        Spec(CalcKey.Gto, "GTO", 1, 1, f: "HYP", g: "HYP⁻¹"),
        Spec(CalcKey.Sin, "SIN", 1, 2, f: "DIM", g: "SIN⁻¹"),
        Spec(CalcKey.Cos, "COS", 1, 3, f: "(\u200Ai\u200A)", g: "COS⁻¹"),
        Spec(CalcKey.Tan, "TAN", 1, 4, f: "|I|", g: "TAN⁻¹"),
        Spec(CalcKey.Eex, "EEX", 1, 5, f: "RESULT", g: "π"),
        Spec(CalcKey.D4, "4", 1, 6, f: "{x}≷", g: "SF"),
        Spec(CalcKey.D5, "5", 1, 7, f: "DSE", g: "CF"),
        Spec(CalcKey.D6, "6", 1, 8, f: "ISG", g: "F?"),
        Spec(CalcKey.Multiply, "×", 1, 9, f: "∫[xy]", g: "‹x›=0"),

        Spec(CalcKey.Rs, "R/S", 2, 0, f: "PSE", g: "P/R"),
        Spec(CalcKey.Gsb, "GSB", 2, 1, f: "Σ", g: "RTN"),
        Spec(CalcKey.RollDown, "R↓", 2, 2, f: "PRGM", g: "R↑"),
        Spec(CalcKey.Swap, "«x»≷«y»", 2, 3, f: "REG", g: "RND"),
        Spec(CalcKey.Bsp, "←", 2, 4, f: "PREFIX", g: "CL\u200A‹x›"),
        Spec(CalcKey.Enter, "ENTER", 2, 5, f: "RAN #", g: "LST\u200A‹x›"),
        Spec(CalcKey.D1, "1", 2, 6, f: "→R", g: "→P"),
        Spec(CalcKey.D2, "2", 2, 7, f: "→H.MS", g: "→H"),
        Spec(CalcKey.D3, "3", 2, 8, f: "→RAD", g: "→DEG"),
        Spec(CalcKey.Subtract, "−", 2, 9, f: "Re≷Im", g: "TEST"),

        Spec(CalcKey.On, "ON", 3, 0),
        Spec(CalcKey.ShiftF, "f", 3, 1),
        Spec(CalcKey.ShiftG, "g", 3, 2),
        Spec(CalcKey.Sto, "STO", 3, 3, f: "FRAC", g: "INT"),
        Spec(CalcKey.Rcl, "RCL", 3, 4, f: "USER", g: "MEM"),
        Spec(CalcKey.D0, "0", 3, 6, f: "{x}\u2009!", g: "{x\u0304}"),
        Spec(CalcKey.Dot, "•", 3, 7, f: "{ŷ}\u200A,\u200A{r}", g: "s"),
        Spec(CalcKey.SigmaPlus, "Σ+", 3, 8, f: "L.R.", g: "Σ−"),
        Spec(CalcKey.Add, "+", 3, 9, f: "P\u2009{y}\u200A,\u200A{x}", g: "C\u200A{y}\u200A,\u200A{x}"),
    ];

    public static readonly KeyGroup[] Groups =
    [
        new("CLEAR", 2, 1, 4),
    ];
}
