// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace SN15C.App;

internal enum LegendWeight
{
    Regular,
    Medium,
    Bold,
}

/// <summary>
/// A legend laid out from the markup used in <see cref="KeyLayout"/>: <c>{x}</c> italic
/// serif variable, <c>|I|</c> upright serif letter, <c>[n]</c> subscript, <c>&lt;x&gt;</c>
/// italic serif superscript, and the rest as that file describes.
///
/// Some symbols are drawn as shapes because no system font has the Voyager forms: the
/// exchange sign, the solid arrows, the radical with its bar, the delta and others.
///
/// The pieces stand side by side on one baseline. The legend's box runs from the highest
/// ascent to the lowest descent among them, and it is that box which is centred on a key.
/// </summary>
internal sealed class Legend
{
    private readonly List<Item> items = [];

    public double Width { get; }
    public double Ascent { get; }
    public double Descent { get; }
    public double Height => Ascent + Descent;

    public Legend(string markup, double size, LegendWeight weight = LegendWeight.Regular, double tracking = 0)
    {
        Parse(markup, size, weight, tracking);
        Width = items.Sum(item => item.Width);
        Ascent = items.Count == 0 ? 0 : items.Max(item => item.Ascent);
        Descent = items.Count == 0 ? 0 : items.Max(item => item.Descent);
    }

    /// <summary>Draws the legend with its box centred on a point.</summary>
    public void DrawCentered(DrawingContext context, Point center, Brush brush, double pixelsPerDip) =>
        Draw(context, center.X - Width / 2, center.Y - Height / 2 + Ascent, brush, pixelsPerDip);

    /// <summary>Draws the legend centred on <paramref name="centerX"/>, with its box standing on <paramref name="bottom"/>.</summary>
    public void DrawAbove(DrawingContext context, double centerX, double bottom, Brush brush, double pixelsPerDip) =>
        Draw(context, centerX - Width / 2, bottom - Descent, brush, pixelsPerDip);

    public void Draw(DrawingContext context, double x, double baseline, Brush brush, double pixelsPerDip)
    {
        foreach (var item in items)
        {
            item.Draw(context, x, baseline, brush, pixelsPerDip);
            x += item.Width;
        }
    }

    // ---- Text ----

    private static Face FaceFor(LegendWeight weight) => weight switch
    {
        // Classic Helvetica has no medium cut, so the gold legends borrow Helvetica Neue's.
        LegendWeight.Medium => Face.NeueMedium,
        LegendWeight.Bold => Face.HelveticaBold,
        _ => Face.Helvetica,
    };

    /// <summary>Styled text from markup.</summary>
    public static List<Span> Spans(string markup, double size, LegendWeight weight = LegendWeight.Regular, double tracking = 0)
    {
        var result = new List<Span>();
        var run = new StringBuilder();
        var style = ' ';
        var plain = FaceFor(weight);

        void Flush()
        {
            if (run.Length == 0) return;
            var text = run.ToString();
            run.Clear();
            var face = plain;
            var fontSize = size;
            var rise = 0.0;
            switch (style)
            {
                case '{':
                    // Serif italics have a smaller x-height, so they are set larger to match.
                    face = Face.TimesBoldItalic;
                    fontSize = size * 1.3;
                    break;
                case '|':
                    face = Face.TimesRoman;
                    fontSize = size * 1.1;
                    break;
                case '«':
                    // The exchange key's letters are heavy and sturdy, with little contrast. The y that
                    // carries a power is set a size up, as the original draws it.
                    var power = text == "y" && markup.EndsWith("<x>", StringComparison.Ordinal);
                    face = Face.GeorgiaBoldItalic;
                    fontSize = size * (power ? 1.30 : 1.12);
                    break;
                case '‹':
                    // Large enough that the lowercase letter stands as tall as a capital of the legend.
                    face = Face.TimesBoldItalic;
                    fontSize = size * 1.64;
                    break;
                case '<':
                    // A key face's superscript: the same heavy letter, at the same size, as a variable.
                    // Beside plain digits the legend is set larger, so the power is scaled back to match.
                    face = Face.GeorgiaBoldItalic;
                    var based = markup.Contains('«') ? size : size * 15.5 / 17.5;
                    fontSize = based * 1.12;
                    rise = based * 0.30;
                    break;
                case '[':
                    fontSize = size * 0.72;
                    rise = -size * 0.16;
                    break;
            }
            result.Add(new Span(text, face, fontSize, tracking, rise));
        }

        var previous = ' ';
        foreach (var character in markup)
        {
            switch (character)
            {
                case '+' or '−' when previous == 'Σ':
                    // The sign after a sigma is larger than the font's and centred on the sigma's height.
                    Flush();
                    result.Add(new Span(character.ToString(), plain, size * 1.25, tracking, size * 0.07));
                    break;
                case '{' or '[' or '<' or '‹' or '«':
                    Flush();
                    if (character == '<')
                    {
                        // A sliver of space, so the superscript stands clear of what it is raised from.
                        result.Add(new Span(" ", plain, size * 0.35));
                    }
                    style = character;
                    break;
                case '}' or ']' or '>' or '›' or '»':
                    Flush();
                    style = ' ';
                    break;
                case '|':
                    Flush();
                    style = style == '|' ? ' ' : '|';
                    break;
                case '²':
                    // The font's own superscript two is small, so a raised 2 at a larger size stands in.
                    Flush();
                    result.Add(new Span("2", plain, size * 0.74, 0, size * 0.38));
                    break;
                case '⁻' or '¹':
                    // The font's own superscripts are too small and light to read, so a raised minus
                    // and 1 at a larger size stand in, after a sliver of space.
                    Flush();
                    if (character == '⁻') result.Add(new Span(" ", plain, size * 0.44));
                    result.Add(new Span(character == '⁻' ? "−" : "1", plain, size * 0.80, 0, size * 0.30));
                    break;
                case 'π':
                    // The sans fonts' π is small and thin. The original's is broad, with a curved bar,
                    // which an upright serif gives, set as tall as the capitals beside it.
                    Flush();
                    result.Add(new Span("π", Face.TimesRoman, size * 1.75));
                    break;
                case '\u2009' or '\u200A':
                    // A thin space and a hair space. Fonts disagree about how wide these are, so each is
                    // an ordinary space set small: about a quarter and an eighth of the legend's size.
                    Flush();
                    result.Add(new Span(" ", plain, size * (character == '\u2009' ? 0.88 : 0.44)));
                    break;
                default:
                    run.Append(character);
                    break;
            }
            previous = character;
        }
        Flush();
        return result;
    }

    // ---- Pieces ----

    private abstract class Item
    {
        public double Width;
        public double Ascent;
        public double Descent;

        public abstract void Draw(DrawingContext context, double x, double baseline, Brush brush, double pixelsPerDip);
    }

    /// <summary>
    /// Text, with room either side and, for the radical and the hats, a shape laid over
    /// its box.
    /// </summary>
    private sealed class TextItem : Item
    {
        private readonly List<Span> spans;
        private readonly double leading;
        private readonly Action<DrawingContext, Rect, Brush>? overlay;

        public TextItem(
            List<Span> spans, double leading = 0, double trailing = 0, Action<DrawingContext, Rect, Brush>? overlay = null)
        {
            this.spans = spans;
            this.leading = leading;
            this.overlay = overlay;
            Width = spans.Sum(span => span.Width) + leading + trailing;
            Ascent = spans.Count == 0 ? 0 : spans.Max(span => span.Ascent);
            Descent = spans.Count == 0 ? 0 : spans.Max(span => span.Descent);
        }

        public override void Draw(DrawingContext context, double x, double baseline, Brush brush, double pixelsPerDip)
        {
            var at = x + leading;
            foreach (var span in spans) at = span.Draw(context, at, baseline, brush, pixelsPerDip);
            overlay?.Invoke(context, new Rect(x, baseline - Ascent, Width, Ascent + Descent), brush);
        }
    }

    /// <summary>A drawn symbol in a frame of its own, standing on or near the baseline.</summary>
    private sealed class ShapeItem : Item
    {
        private readonly Func<Rect, Geometry> shape;
        private readonly double width;
        private readonly double height;
        private readonly double leading;
        private readonly double stroke;

        /// <param name="below">How far the frame's bottom edge is below the baseline.</param>
        /// <param name="stroke">The line's width, or zero for a filled shape.</param>
        public ShapeItem(
            Func<Rect, Geometry> shape, double width, double height, double stroke,
            double leading = 0, double trailing = 0, double below = 0)
        {
            this.shape = shape;
            this.width = width;
            this.height = height;
            this.leading = leading;
            this.stroke = stroke;
            Width = width + leading + trailing;
            Ascent = height - below;
            Descent = below;
        }

        public override void Draw(DrawingContext context, double x, double baseline, Brush brush, double pixelsPerDip)
        {
            var geometry = shape(new Rect(x + leading, baseline + Descent - height, width, height));
            if (stroke > 0) context.DrawGeometry(null, Paint.Stroke(brush, stroke), geometry);
            else context.DrawGeometry(brush, null, geometry);
        }
    }

    /// <summary>An integral sign with its limits stacked beside it, the upper one first.</summary>
    private sealed class IntegralItem : Item
    {
        private readonly Span sign;
        private readonly Span upper;
        private readonly Span lower;
        private readonly double scaled;
        private const double Lean = 0.34;

        public IntegralItem(string upper, string lower, double size, LegendWeight weight)
        {
            // The sign and its limits together are set a little larger than the other gold legends.
            scaled = size * 1.14;
            var limitSize = scaled * 0.66;
            var face = FaceFor(weight);
            // Arial's sign is smaller and lighter than Helvetica Neue's, so it is set larger and in bold,
            // and dropped to stand where that one does. The line it stands on keeps the Mac's measure.
            sign = new Span("∫", Face.HelveticaBold, scaled * 1.15, Rise: -scaled * 0.15);
            var line = new Span("∫", face, scaled * 1.15);
            this.upper = new Span(upper, face, limitSize);
            this.lower = new Span(lower, face, limitSize);
            Width = sign.Width + scaled * 0.80;
            Ascent = line.Ascent;
            Descent = line.Descent;
        }

        public override void Draw(DrawingContext context, double x, double baseline, Brush brush, double pixelsPerDip)
        {
            // The sign leans to the right, as the original's does, about its own middle.
            var top = baseline - Ascent;
            context.PushTransform(new MatrixTransform(1, 0, -Lean, 1, Lean * top + scaled * 0.24, 0));
            sign.Draw(context, x + scaled * 0.05, baseline, brush, pixelsPerDip);
            context.Pop();

            // The limits may stand taller than the line without moving it.
            var line = upper.Ascent + upper.Descent;
            var overlap = upper.Size * 0.20;
            var left = x + Width - scaled * 0.46;
            var stackTop = top + (Ascent + Descent) / 2 - (2 * line - overlap) / 2 + scaled * 0.03;
            upper.Draw(context, left, stackTop + upper.Ascent, brush, pixelsPerDip);
            lower.Draw(context, left, stackTop + line - overlap + lower.Ascent, brush, pixelsPerDip);
        }
    }

    private void Parse(string markup, double size, LegendWeight weight, double tracking)
    {
        var run = new StringBuilder();
        var rest = markup.AsSpan();

        void Flush()
        {
            if (run.Length == 0) return;
            var text = run.ToString();
            run.Clear();
            // The zero of a comparison is set a size up, to hold its own beside the tall x.
            var zero = text == "0" && markup.Contains('‹');
            items.Add(new TextItem(Spans(text, zero ? size * 1.14 : size, weight, tracking)));
        }

        var previous = ' ';
        while (rest.Length > 0)
        {
            var character = rest[0];
            rest = rest[1..];
            var before = previous;
            previous = character;
            switch (character)
            {
                case '≷':
                {
                    Flush();
                    // Between a key face's heavy letters the sign is heavier and more compact.
                    var heavy = markup.Contains('«');
                    // In a gold legend the sign stands a little apart from its neighbours.
                    var room = size * (heavy ? 0.10 : 0.17);
                    items.Add(new ShapeItem(
                        Glyphs.Exchange, size * (heavy ? 0.42 : 0.46), size * (heavy ? 0.60 : 0.76),
                        size * (heavy ? 0.115 : 0.105), room, room + (heavy ? 0.5 : 0), below: size * 0.04));
                    break;
                }
                case '≤':
                    Flush();
                    // The original's sign has a slanted lower bar and light strokes, which no system
                    // font's has. It stands on the baseline, about as wide as the x beside it.
                    // More room on the right, where the tail of an italic letter leans in.
                    items.Add(new ShapeItem(
                        Glyphs.LessOrEqual, size * 0.64, size * 0.68, size * 0.11,
                        size * 0.12, size * 0.22, below: -size * 0.02));
                    break;
                case '=':
                    Flush();
                    // Drawn to match the less-or-equal sign: light strokes, with air on each side,
                    // centred on the height of the tall variable beside it.
                    items.Add(new ShapeItem(
                        Glyphs.EqualsSign, size * 0.64, size * 0.50, size * 0.11,
                        size * 0.08, size * 0.25, below: -size * 0.12));
                    break;
                case '↓' or '↑':
                {
                    Flush();
                    // A point reads shorter than a flat top, so the upward arrow is drawn a little
                    // taller than a capital to look the same height as the one beside it.
                    // The downward arrow, on a key face, has a broader head and stands as tall
                    // as the capital beside it.
                    var up = character == '↑';
                    items.Add(new ShapeItem(
                        rect => Glyphs.Arrow(rect, up), size * (up ? 0.50 : 0.60), size * (up ? 0.79 : 0.75), 0,
                        leading: size * 0.08));
                    break;
                }
                case '1' when rest.StartsWith("/"):
                    // One over: a raised 1 against a long slash, as the original draws it.
                    Flush();
                    rest = rest[1..];
                    items.Add(new TextItem(
                        Spans("1", size * 0.96, weight).Select(span => span with { Rise = size * 0.17 }).ToList()));
                    items.Add(new ShapeItem(
                        Glyphs.Slash, size * 0.42, size * 1.06, size * 0.12,
                        -size * 0.06, -size * 0.04, below: size * 0.14));
                    break;
                case '√':
                {
                    Flush();
                    // The radical covers the group that follows it.
                    var group = "";
                    if (rest.Length > 0 && rest[0] is '{' or '«')
                    {
                        var close = rest.IndexOf(rest[0] == '{' ? '}' : '»');
                        if (close >= 0)
                        {
                            group = rest[..(close + 1)].ToString();
                            rest = rest[(close + 1)..];
                        }
                    }
                    // The bar runs half a point past the legend's own width, which moves its
                    // tick right without shifting the letter the legend is centred on.
                    items.Add(new TextItem(
                        Spans(group, size, weight, tracking), size * 0.56, size * 0.16,
                        (context, box, brush) => context.DrawGeometry(
                            null, Paint.Stroke(brush, size * 0.11),
                            Glyphs.Radical(new Rect(box.X, box.Y, box.Width + 0.5, box.Height)))));
                    break;
                }
                case '{' when rest.StartsWith("x\u0304}"):
                    Flush();
                    rest = rest[3..];
                    // The font's macron is narrower than the letter, so the bar is drawn:
                    // as wide as the x, standing clear of it.
                    items.Add(new TextItem(
                        Spans("{x}", size, weight, tracking), overlay: (context, box, brush) =>
                            context.DrawRectangle(
                                brush, null,
                                new Rect(box.X - size * 0.01, box.Y + size * 0.26, size * 0.78, size * 0.10))));
                    break;
                case '{' when rest.StartsWith("ŷ}") || rest.StartsWith("y\u0302}"):
                    Flush();
                    rest = rest[(rest[0] == 'ŷ' ? 2 : 3)..];
                    // A hat as wide as the top of the y, standing clear of it.
                    items.Add(new TextItem(
                        Spans("{y}", size, weight, tracking), overlay: (context, box, brush) =>
                            context.DrawGeometry(
                                null, Paint.Stroke(brush, size * 0.085, round: true),
                                Glyphs.Hat(new Rect(box.X + size * 0.11, box.Y + size * 0.18, size * 0.62, size * 0.17)))));
                    break;
                case '∫' when rest.Length >= 4 && rest[0] == '[' && rest[3] == ']':
                    // The sign takes the two limits that follow it in brackets.
                    Flush();
                    items.Add(new IntegralItem(rest[1].ToString(), rest[2].ToString(), size, weight));
                    rest = rest[4..];
                    break;
                default:
                    run.Append(character);
                    break;
            }
        }
        Flush();
    }
}

/// <summary>The symbols that are drawn rather than set in type.</summary>
internal static class Glyphs
{
    /// <summary>The hat over ŷ: a shallow arch.</summary>
    public static Geometry Hat(Rect rect)
    {
        var geometry = new StreamGeometry();
        using (var sink = geometry.Open())
        {
            sink.BeginFigure(rect.BottomLeft, false, false);
            sink.QuadraticBezierTo(
                new Point(rect.Left + rect.Width * 0.30, rect.Top + rect.Height * 0.15),
                new Point(rect.Left + rect.Width / 2, rect.Top), true, true);
            sink.QuadraticBezierTo(
                new Point(rect.Right - rect.Width * 0.30, rect.Top + rect.Height * 0.15), rect.BottomRight, true, true);
        }
        geometry.Freeze();
        return geometry;
    }

    /// <summary>Less than or equal, with the lower bar slanted to run parallel to the lower arm.</summary>
    public static Geometry LessOrEqual(Rect rect)
    {
        var height = rect.Height;
        return Group(
            Paint.Lines(
                false, rect.TopRight, new Point(rect.Left, rect.Top + height * 0.35),
                new Point(rect.Right, rect.Top + height * 0.70)),
            Paint.Lines(false, new Point(rect.Left, rect.Top + height * 0.65), rect.BottomRight));
    }

    /// <summary>An equals sign in the same light strokes as the less-or-equal sign.</summary>
    public static Geometry EqualsSign(Rect rect) => Group(
        Paint.Lines(
            false, new Point(rect.Left, rect.Top + rect.Height * 0.27), new Point(rect.Right, rect.Top + rect.Height * 0.27)),
        Paint.Lines(
            false, new Point(rect.Left, rect.Top + rect.Height * 0.73), new Point(rect.Right, rect.Top + rect.Height * 0.73)));

    /// <summary>The slash of one over x: a long thin stroke from lower left to upper right.</summary>
    public static Geometry Slash(Rect rect) => Paint.Lines(false, rect.BottomLeft, rect.TopRight);

    /// <summary>The exchange sign: a "greater than" stacked over a "less than".</summary>
    public static Geometry Exchange(Rect rect)
    {
        var half = rect.Height * 0.42;
        return Group(
            Paint.Lines(
                false, rect.TopLeft, new Point(rect.Right, rect.Top + half / 2), new Point(rect.Left, rect.Top + half)),
            Paint.Lines(
                false, new Point(rect.Right, rect.Bottom - half), new Point(rect.Left, rect.Bottom - half / 2),
                rect.BottomRight));
    }

    /// <summary>A short thick stem with a broad solid head, standing on the baseline.</summary>
    public static Geometry Arrow(Rect rect, bool up)
    {
        var stem = rect.Width * (up ? 0.34 : 0.30);
        var neck = rect.Height * 0.46;  // where the head meets the stem, measured from the tail
        var middle = rect.Left + rect.Width / 2;
        Point[] points =
        [
            new(middle - stem / 2, rect.Top), new(middle + stem / 2, rect.Top),
            new(middle + stem / 2, rect.Top + neck), new(rect.Right, rect.Top + neck),
            new(middle, rect.Bottom), new(rect.Left, rect.Top + neck), new(middle - stem / 2, rect.Top + neck),
        ];
        if (up) points = points.Select(point => new Point(point.X, rect.Top + rect.Bottom - point.Y)).ToArray();
        return Paint.Lines(true, points);
    }

    /// <summary>
    /// A radical sign whose bar runs over the text it is laid on top of. One line of even
    /// weight: down to the foot with no lead-in, up to the bar, along it past the letter,
    /// and a short tick down at its end, as the original's has.
    /// </summary>
    public static Geometry Radical(Rect rect)
    {
        var height = rect.Height;
        var bar = rect.Top + height * 0.235;
        var foot = rect.Top + height * 0.81;
        return Paint.Lines(
            false, new Point(rect.Left + height * 0.02, rect.Top + height * 0.52),
            new Point(rect.Left + height * 0.15, foot), new Point(rect.Left + height * 0.33, bar),
            new Point(rect.Right, bar), new Point(rect.Right, bar + height * 0.13));
    }

    /// <summary>The multiplication sign: two square-ended diagonal bars that just fill the frame.</summary>
    public static Geometry Cross(Rect rect, double stroke)
    {
        // A square-ended diagonal bar reaches past its ends by this much on each axis.
        var inset = stroke / (2 * Math.Sqrt(2));
        var arms = Group(
            Paint.Lines(
                false, new Point(rect.Left + inset, rect.Top + inset), new Point(rect.Right - inset, rect.Bottom - inset)),
            Paint.Lines(
                false, new Point(rect.Right - inset, rect.Top + inset), new Point(rect.Left + inset, rect.Bottom - inset)));
        var outline = arms.GetWidenedPathGeometry(new Pen(Brushes.Black, stroke)).GetOutlinedPathGeometry();
        outline.Freeze();
        return outline;
    }

    /// <summary>The division sign: a bar with a round dot above and below.</summary>
    public static Geometry Divide(Rect rect)
    {
        var bar = rect.Height * 0.25;
        var dot = rect.Height * 0.33;
        var middle = rect.Left + rect.Width / 2;
        return Group(
            new RectangleGeometry(new Rect(rect.Left, rect.Top + rect.Height / 2 - bar / 2, rect.Width, bar)),
            new EllipseGeometry(new Point(middle, rect.Top + dot / 2), dot / 2, dot / 2),
            new EllipseGeometry(new Point(middle, rect.Bottom - dot / 2), dot / 2, dot / 2));
    }

    private static Geometry Group(params Geometry[] parts)
    {
        var group = new GeometryGroup { FillRule = FillRule.Nonzero };
        foreach (var part in parts) group.Children.Add(part);
        group.Freeze();
        return group;
    }
}
