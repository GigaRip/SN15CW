// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace SN15C.App;

/// <summary>
/// A typeface the legends are set in. The Mac original uses Helvetica, Helvetica Neue,
/// Times New Roman and Georgia. Windows has the last two, and Arial stands in for the
/// Helveticas, whose proportions it shares.
///
/// Every legend was placed by eye against the line box of its Mac font, so each face
/// carries that font's ascent and descent rather than its Windows stand-in's. That keeps
/// a legend where the original has it.
/// </summary>
internal sealed class Face
{
    public readonly GlyphTypeface Glyphs;
    /// <summary>Height of the line box above and below the baseline, in ems.</summary>
    public readonly double Ascent;
    public readonly double Descent;
    /// <summary>Extra weight, as the width in ems of an outline drawn around each letter.</summary>
    public readonly double Embolden;

    private Face(GlyphTypeface glyphs, double ascent, double descent, double embolden)
    {
        Glyphs = glyphs;
        Ascent = ascent;
        Descent = descent;
        Embolden = embolden;
    }

    private static GlyphTypeface Load(string[] families, FontStyle style, FontWeight weight)
    {
        foreach (var family in families)
        {
            var typeface = new Typeface(new FontFamily(family), style, weight, FontStretches.Normal);
            if (typeface.TryGetGlyphTypeface(out var glyphs)) return glyphs;
        }
        throw new System.InvalidOperationException("No usable font is installed.");
    }

    private static readonly string[] Sans = ["Arial", "Segoe UI", "Tahoma"];
    private static readonly string[] Serif = ["Times New Roman", "Georgia", "Cambria", "Segoe UI"];
    private static readonly string[] Sturdy = ["Georgia", "Times New Roman", "Cambria", "Segoe UI"];

    // The Mac draws small type a little heavier than Windows does, and gives a line of
    // Helvetica more room below than the font's own descent. Both are measured from it.
    private static Face Helvetic(FontStyle style, FontWeight weight) =>
        new(Load(Sans, style, weight), 0.770, 0.400, weight == FontWeights.Bold ? 0.03 : 0);

    private static Face Label(FontStyle style) => new(Load(Sans, style, FontWeights.Bold), 0.770, 0.230, 0.025);

    // Helvetica Neue's line box is taller, and its leading falls below the line.
    private static Face Neue(FontStyle style, FontWeight weight, double embolden = 0) =>
        new(Load(Sans, style, weight), 0.952, 0.241, embolden);

    private static Face Times(FontStyle style, FontWeight weight) =>
        new(Load(Serif, style, weight), 0.891, 0.258, style == FontStyles.Italic ? 0.025 : 0);

    public static readonly Face Helvetica = Helvetic(FontStyles.Normal, FontWeights.Normal);
    public static readonly Face HelveticaBold = Helvetic(FontStyles.Normal, FontWeights.Bold);
    public static readonly Face HelveticaOblique = Helvetic(FontStyles.Italic, FontWeights.Normal);
    public static readonly Face HelveticaBoldOblique = Helvetic(FontStyles.Italic, FontWeights.Bold);
    public static readonly Face NeueRegular = Neue(FontStyles.Normal, FontWeights.Normal, 0.02);
    /// <summary>Windows has no medium cut of a Helvetica, so the regular is drawn a little heavier.</summary>
    public static readonly Face NeueMedium = Neue(FontStyles.Normal, FontWeights.Normal, 0.045);
    public static readonly Face NeueBoldItalic = Neue(FontStyles.Italic, FontWeights.Bold, 0.03);
    public static readonly Face Black = Neue(FontStyles.Normal, FontWeights.Black, 0.03);
    public static readonly Face TimesRoman = Times(FontStyles.Normal, FontWeights.Normal);
    public static readonly Face TimesBold = Times(FontStyles.Normal, FontWeights.Bold);
    /// <summary>The sigma of the legends, as heavy as the capitals it stands among.</summary>
    public static readonly Face Sigma = new(Load(Serif, FontStyles.Normal, FontWeights.Bold), 0.891, 0.258, 0.03);
    /// <summary>The lettering of the label on the back.</summary>
    public static readonly Face LabelBold = Label(FontStyles.Normal);
    public static readonly Face LabelBoldOblique = Label(FontStyles.Italic);
    public static readonly Face TimesBoldItalic = Times(FontStyles.Italic, FontWeights.Bold);
    /// <summary>The Times of the label on the back, whose line box is a plain one em.</summary>
    public static readonly Face LabelSerif = new(Load(Serif, FontStyles.Normal, FontWeights.Bold), 0.75, 0.25, 0);
    public static readonly Face GeorgiaBoldItalic = new(Load(Sturdy, FontStyles.Italic, FontWeights.Bold), 0.917, 0.219, 0.025);

    /// <summary>Where a letter comes from when the legend's own font doesn't have it.</summary>
    public static readonly GlyphTypeface[] Fallbacks =
    [
        Load(["Segoe UI Symbol", "Segoe UI"], FontStyles.Normal, FontWeights.Normal),
        Load(["Cambria Math", "Segoe UI Symbol", "Segoe UI"], FontStyles.Normal, FontWeights.Normal),
    ];
}

/// <summary>A piece of text in one face at one size.</summary>
/// <param name="Tracking">Space added after every letter.</param>
/// <param name="Rise">How far the letters are raised above the baseline.</param>
internal readonly record struct Span(string Text, Face Face, double Size, double Tracking = 0, double Rise = 0)
{
    public double Ascent => Face.Ascent * Size + Rise;
    public double Descent => Face.Descent * Size - Rise;

    private IEnumerable<(GlyphTypeface Glyphs, List<ushort> Indices, List<double> Advances)> Runs()
    {
        GlyphTypeface? current = null;
        List<ushort> indices = [];
        List<double> advances = [];
        foreach (var character in Text)
        {
            var glyphs = Face.Glyphs;
            if (!glyphs.CharacterToGlyphMap.TryGetValue(character, out var index))
            {
                foreach (var fallback in Face.Fallbacks)
                {
                    if (!fallback.CharacterToGlyphMap.TryGetValue(character, out index)) continue;
                    glyphs = fallback;
                    break;
                }
            }
            if (glyphs != current && indices.Count > 0)
            {
                yield return (current!, indices, advances);
                indices = [];
                advances = [];
            }
            current = glyphs;
            indices.Add(index);
            advances.Add(glyphs.AdvanceWidths[index] * Size + Tracking + Face.Embolden * Size * 0.5);
        }
        if (indices.Count > 0) yield return (current!, indices, advances);
    }

    public double Width
    {
        get
        {
            var width = 0.0;
            foreach (var run in Runs())
            {
                foreach (var advance in run.Advances) width += advance;
            }
            return width;
        }
    }

    /// <summary>Draws the text from <paramref name="x"/> along the baseline. Returns where it ended.</summary>
    public double Draw(DrawingContext context, double x, double baseline, Brush brush, double pixelsPerDip)
    {
        foreach (var (glyphs, indices, advances) in Runs())
        {
            var run = new GlyphRun(
                glyphs, 0, false, Size, (float)pixelsPerDip, indices, new Point(x, baseline - Rise), advances,
                null, null, null, null, null, null);
            if (Face.Embolden > 0)
            {
                // Filled and outlined as one shape, so no seam shows between the two.
                var outline = run.BuildGeometry();
                outline.Freeze();
                context.DrawGeometry(brush, Paint.Stroke(brush, Face.Embolden * Size, round: true), outline);
            }
            else
            {
                context.DrawGlyphRun(brush, run);
            }
            foreach (var advance in advances) x += advance;
        }
        return x;
    }
}
