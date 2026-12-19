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
using System.Windows;
using System.Windows.Media;
using SN15C.Engine;

namespace SN15C.App;

/// <summary>
/// Voyager-series LCD: a sign position and ten seven-segment digits, each
/// followed by a decimal point and comma tail, over a row of annunciators.
///
/// Geometry is in millimetres, taken from the dimensions on the display's
/// engineering drawing (Kinpo BF12A), and scaled to the view at draw time.
/// </summary>
internal sealed class LcdView : FrameworkElement
{
    // Visible glass. The bezel shows more of it than the drawing's 57.06 × 12.50 active area.
    // Measured on a photograph of an HP-16C showing its self-test, there are 6.4 mm to the
    // left of the first digit, 3.9 mm to the right of the last, and more below the digits
    // than above them.
    private const double ViewWidth = 62.20;
    // Left edge of the first digit, and the top of the digit row. The row sits above the
    // middle of the glass, as photographs of the original show, with the annunciators below.
    private const double FirstDigitX = 6.40;
    private const double DigitTop = 3.24;
    private const double Pitch = 5.40;
    // Digit bounding box including the lean.
    private const double DigitWidth = 3.28;
    private const double DigitHeight = 5.05;
    private const double StrokeWidth = 0.80;
    private const double Gap = 0.13;
    // Digits lean 5° to the right.
    private const double Slant = 0.0875;
    // Decimal point: a 0.95 mm square just right of the digit, sitting above the baseline.
    private const double PointX = 3.50;
    private const double PointSize = 0.95;
    private const double PointLift = 0.38;
    // The comma tail hangs this far below the digit baseline.
    private const double TailDrop = 0.92;
    private const double AnnunciatorBaseline = 11.19;
    private const double AnnunciatorSize = 2.0;
    private const double ShadowOffset = 0.16;

    private static readonly Brush Ink = Paint.Solid(Paint.Rgb(0.11, 0.12, 0.11));
    private static readonly Brush Shadow = Paint.Solid(Paint.Rgb(0.36, 0.40, 0.34, 0.8));
    private static readonly Brush Glass = Paint.Vertical(
        Paint.Rgb(0.50, 0.54, 0.48), Paint.Rgb(0.54, 0.58, 0.52), Paint.Rgb(0.55, 0.59, 0.53));
    private static readonly Brush TopShade = Paint.Vertical(Paint.Black(0.30), Paint.Black(0));
    private static readonly Brush LeftShade = Paint.Horizontal(Paint.Black(0.18), Paint.Black(0));
    private static readonly Brush Edge = Paint.Solid(Paint.Black(0.45));

    // Segments: a top, b upper-right, c lower-right, d bottom, e lower-left, f upper-left, g middle.
    private static readonly Dictionary<char, string> Segments = new()
    {
        ['0'] = "abcdef", ['1'] = "bc", ['2'] = "abdeg", ['3'] = "abcdg", ['4'] = "bcfg",
        ['5'] = "acdfg", ['6'] = "acdefg", ['7'] = "abc", ['8'] = "abcdefg", ['9'] = "abcdfg",
        ['A'] = "abcefg", ['b'] = "cdefg", ['C'] = "adef", ['d'] = "bcdeg", ['E'] = "adefg",
        ['F'] = "aefg", ['h'] = "cefg", ['o'] = "cdeg", ['r'] = "eg", ['P'] = "abefg", ['-'] = "g",
        // "running" is spelled with letters raised into the top half of each position.
        ['R'] = "af", ['u'] = "bfg", ['U'] = "cde", ['H'] = "bcefg", ['L'] = "def", ['n'] = "abf", ['i'] = "b",
        ['g'] = "abcdfg",
    };

    private Lcd lcd = new();

    public LcdView()
    {
        Width = Metrics.LcdWidth;
        Height = Metrics.LcdHeight;
    }

    public Lcd Lcd
    {
        get => lcd;
        set
        {
            if (lcd.Equals(value) && Annunciators(lcd).SequenceEqual(Annunciators(value))) return;
            lcd = value;
            InvalidateVisual();
        }
    }

    /// <summary>Annunciator labels with their left edge in millimetres from the first digit.</summary>
    private static (string Label, bool On, double X)[] Annunciators(Lcd lcd) =>
    [
        ("USER", lcd.User, 2.2), ("f", lcd.F, 11.05), ("g", lcd.G, 14.45),
        ("BEGIN", lcd.Begin, 17.9), ("G", lcd.Grad, 28.25),
        ("RAD", lcd.Rad || lcd.Grad, 29.9), ("D.MY", lcd.Dmy, 35.25), ("C", lcd.Complex, 43.15),
        ("PRGM", lcd.Prgm, 47.15),
    ];

    protected override void OnRender(DrawingContext context)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var scale = ActualWidth / ViewWidth;

        context.PushClip(Paint.Rounded(bounds, 3));
        context.DrawRectangle(Glass, null, bounds);

        var lit = new List<(Geometry Shape, double X, double Y)>();
        for (var index = 0; index < lcd.Cells.Length; index++)
        {
            var cell = lcd.Cells[index];
            if (index == 0)
            {
                if (cell.Char == '-') lit.Add((SignBar, 0, 0));
                continue;
            }
            var x = FirstDigitX + (index - 1) * Pitch;
            foreach (var name in Segments.GetValueOrDefault(cell.Char, ""))
            {
                lit.Add((SegmentShapes[name], x, DigitTop));
            }
            if (cell.Dot || cell.Comma) lit.Add((PointShape, x, DigitTop));
            if (cell.Comma) lit.Add((TailShape, x, DigitTop));
        }

        context.PushTransform(new ScaleTransform(scale, scale));
        foreach (var (brush, offset) in new[] { (Shadow, ShadowOffset), (Ink, 0.0) })
        {
            foreach (var (shape, x, y) in lit)
            {
                context.PushTransform(new TranslateTransform(x + offset, y + offset));
                context.DrawGeometry(brush, null, shape);
                context.Pop();
            }
        }
        context.Pop();

        foreach (var (label, on, x) in Annunciators(lcd))
        {
            if (!on) continue;
            new Span(label, Face.NeueMedium, AnnunciatorSize * scale).Draw(
                context, (FirstDigitX + x) * scale, AnnunciatorBaseline * scale, Ink, pixelsPerDip);
        }

        // The glass is sunk behind its lip, which shades its top and left edges.
        context.DrawRectangle(TopShade, null, new Rect(0, 0, bounds.Width, 7));
        context.DrawRectangle(LeftShade, null, new Rect(0, 0, 5, bounds.Height));
        context.Pop();
        Paint.Border(context, Edge, 1, bounds, 3);
    }

    // ---- Shapes (millimetres, relative to the digit's top-left corner) ----

    /// <summary>The seven segments, mitred where they meet, separated by the drawing's 0.13 mm gap, and slanted.</summary>
    private static readonly Dictionary<char, Geometry> SegmentShapes = MakeSegments();

    private static Dictionary<char, Geometry> MakeSegments()
    {
        const double t = StrokeWidth;
        const double h = DigitHeight;
        const double w = DigitWidth - h * Slant;  // upright width before the lean
        const double m = h / 2;
        const double tip = t * 0.15;  // how far the middle bar's points stop short of the outer edges

        var outlines = new Dictionary<char, Point[]>
        {
            ['a'] = [new(0, 0), new(w, 0), new(w - t, t), new(t, t)],
            ['b'] = [new(w, 0), new(w, m), new(w - t, m - t / 2), new(w - t, t)],
            ['c'] = [new(w, m), new(w, h), new(w - t, h - t), new(w - t, m + t / 2)],
            ['d'] = [new(t, h - t), new(w - t, h - t), new(w, h), new(0, h)],
            ['e'] = [new(0, m), new(t, m + t / 2), new(t, h - t), new(0, h)],
            ['f'] = [new(0, 0), new(t, t), new(t, m - t / 2), new(0, m)],
            ['g'] =
            [
                new(tip, m), new(t, m - t / 2), new(w - t, m - t / 2),
                new(w - tip, m), new(w - t, m + t / 2), new(t, m + t / 2),
            ],
        };
        return outlines.ToDictionary(
            pair => pair.Key, pair => Paint.Lines(true, Slanted(Inset(pair.Value, Gap / 2))));
    }

    private static readonly Geometry PointShape = Paint.Rounded(
        new Rect(PointX, DigitHeight - PointLift - PointSize, PointSize, PointSize), 0.22);

    private static readonly Geometry TailShape = MakeTail();

    private static Geometry MakeTail()
    {
        const double top = DigitHeight - PointLift + Gap;
        const double bottom = DigitHeight + TailDrop;
        const double x = PointX;
        return Paint.Lines(
            true, new Point(x + 0.34, top), new Point(x + 0.95, top), new Point(x + 0.38, bottom),
            new Point(x - 0.08, bottom));
    }

    /// <summary>The minus sign: a bar at mid-height in the position left of the first digit.</summary>
    private static readonly Geometry SignBar = MakeSignBar();

    private static Geometry MakeSignBar()
    {
        const double middle = DigitTop + DigitHeight / 2;
        const double lean = DigitHeight / 2 * Slant;
        return Paint.Rounded(new Rect(2.44 + lean, middle - StrokeWidth / 2 + Gap / 2, 2.35, StrokeWidth - Gap), 0);
    }

    private static Point[] Slanted(Point[] points) =>
        points.Select(point => new Point(point.X + (DigitHeight - point.Y) * Slant, point.Y)).ToArray();

    /// <summary>Shrinks a convex polygon by moving every edge inward by <paramref name="distance"/>.</summary>
    private static Point[] Inset(Point[] points, double distance)
    {
        var count = points.Length;
        var area = 0.0;
        for (var i = 0; i < count; i++)
        {
            Point p = points[i], q = points[(i + 1) % count];
            area += p.X * q.Y - q.X * p.Y;
        }
        var direction = area > 0 ? 1.0 : -1.0;

        // Each edge as a point on the moved line plus its direction.
        var edges = new (Point Point, Vector Vector)[count];
        for (var i = 0; i < count; i++)
        {
            Point p = points[i], q = points[(i + 1) % count];
            double dx = q.X - p.X, dy = q.Y - p.Y;
            var length = Math.Sqrt(dx * dx + dy * dy);
            var normal = new Vector(-dy / length * direction, dx / length * direction);
            edges[i] = (new Point(p.X + normal.X * distance, p.Y + normal.Y * distance), new Vector(dx, dy));
        }
        var result = new Point[count];
        for (var i = 0; i < count; i++)
        {
            var previous = edges[(i + count - 1) % count];
            var next = edges[i];
            var cross = previous.Vector.X * next.Vector.Y - previous.Vector.Y * next.Vector.X;
            if (Math.Abs(cross) <= 1e-9)
            {
                result[i] = next.Point;
                continue;
            }
            double dx = next.Point.X - previous.Point.X, dy = next.Point.Y - previous.Point.Y;
            var along = (dx * next.Vector.Y - dy * next.Vector.X) / cross;
            result[i] = new Point(
                previous.Point.X + previous.Vector.X * along, previous.Point.Y + previous.Vector.Y * along);
        }
        return result;
    }
}
