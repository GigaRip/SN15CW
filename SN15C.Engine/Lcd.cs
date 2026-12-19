// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using System.Text;

namespace SN15C.Engine;

/// <summary>One position of the display: a character with its point and comma.</summary>
public struct LcdCell : IEquatable<LcdCell>
{
    public char Char;
    public bool Dot;
    public bool Comma;

    public LcdCell(char character, bool dot = false, bool comma = false)
    {
        Char = character;
        Dot = dot;
        Comma = comma;
    }

    public readonly bool Equals(LcdCell other) => Char == other.Char && Dot == other.Dot && Comma == other.Comma;
    public override readonly bool Equals(object? obj) => obj is LcdCell other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(Char, Dot, Comma);
}

/// <summary>What the LCD shows: a sign position plus ten digit positions, and annunciators.</summary>
public sealed class Lcd : IEquatable<Lcd>
{
    public const int CellCount = 11;

    public LcdCell[] Cells = BlankCells();
    public bool User;
    public bool F;
    public bool G;
    public bool Rad;
    public bool Grad;
    public bool Complex;
    public bool Prgm;
    /// <summary>On the glass, which all the Voyager calculators share, and lit only by the self-test.</summary>
    public bool Begin;
    public bool Dmy;

    /// <summary>Eleven empty positions.</summary>
    public static LcdCell[] BlankCells()
    {
        var cells = new LcdCell[CellCount];
        for (var i = 0; i < cells.Length; i++) cells[i].Char = ' ';
        return cells;
    }

    /// <summary>What the self-test ends on: every segment, comma and annunciator.</summary>
    public static Lcd EverythingLit()
    {
        var display = new Lcd();
        display.Cells[0].Char = '-';
        for (var index = 1; index < CellCount; index++) display.Cells[index] = new LcdCell('8', false, true);
        display.User = true;
        display.F = true;
        display.G = true;
        display.Begin = true;
        display.Grad = true;
        display.Dmy = true;
        display.Complex = true;
        display.Prgm = true;
        return display;
    }

    /// <summary>
    /// All eleven positions as text, untrimmed, with "." and "," following the position
    /// they belong to. This is how the recorded fixtures write a display.
    /// </summary>
    public string RawText
    {
        get
        {
            var s = new StringBuilder();
            foreach (var cell in Cells)
            {
                if (cell.Dot && cell.Char == ' ')
                {
                    s.Append(" .");
                }
                else
                {
                    s.Append(cell.Char);
                    if (cell.Dot) s.Append('.');
                    if (cell.Comma) s.Append(',');
                }
            }
            return s.ToString();
        }
    }

    /// <summary>Plain-text rendering with surrounding blanks trimmed, such as <c>"-1.2346"</c>.</summary>
    public string Text => RawText.Trim(' ');

    public bool Equals(Lcd? other) =>
        other != null && Cells.AsSpan().SequenceEqual(other.Cells) && User == other.User && F == other.F
        && G == other.G && Rad == other.Rad && Grad == other.Grad && Complex == other.Complex
        && Prgm == other.Prgm && Begin == other.Begin && Dmy == other.Dmy;

    public override bool Equals(object? obj) => Equals(obj as Lcd);
    public override int GetHashCode() => RawText.GetHashCode();
}
