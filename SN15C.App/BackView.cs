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

/// <summary>
/// The underside of the calculator: the quick-reference label on the real machine's back,
/// on the moulded case. It has the ISG and DSE loop counter, four unit conversions, the
/// error numbers with the TEST and MATRIX functions beside them, where the statistics
/// are kept, and what each two-number function takes and gives.
/// </summary>
internal sealed class BackView : FrameworkElement
{
    private static readonly Brush Ink = Paint.Solid(Paint.White(0.86));
    private const double LineWidth = 1.4;

    /// <summary>
    /// The error table's top, the height of its heading and of each of its rows. The
    /// table of functions and the statistics box beside it keep to the same rows.
    /// </summary>
    private const double TableTop = 157;
    private const double Heading = 23;
    private const double Row = 23.6;
    /// <summary>The top of error 3's row, where the tables to its left begin.</summary>
    private const double LowerTop = TableTop + Heading + Row * 3;

    private double pixelsPerDip = 1;

    public BackView()
    {
        Width = Metrics.CaseWidth;
        Height = Metrics.CaseHeight;
    }

    protected override HitTestResult HitTestCore(PointHitTestParameters parameters) =>
        new PointHitTestResult(this, parameters.HitPoint);

    protected override void OnRender(DrawingContext context)
    {
        pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        DrawCase(context);
        DrawBatteryDiagram(context);
        DrawCounterBox(context);
        DrawConversions(context);
        DrawErrorTable(context);
        DrawSumsTable(context);
        DrawFunctionTable(context);
        DrawCredit(context);
    }

    // ---- Helpers ----

    /// <summary>The baseline of text whose line box is centred on <paramref name="y"/>.</summary>
    private static double Baseline(Face face, double size, double y) =>
        y - (face.Ascent + face.Descent) * size / 2 + face.Ascent * size;

    private static void Stroke(DrawingContext context, Geometry path, double width = LineWidth) =>
        context.DrawGeometry(null, Paint.Stroke(Ink, width), path);

    private static void Line(DrawingContext context, Brush brush, double width, Point from, Point to) =>
        context.DrawLine(Paint.Stroke(brush, width), from, to);

    // ---- Case ----

    /// <summary>
    /// The label's outline: one sticker, notched at the corners to clear the feet
    /// and stepped at the top left to clear the battery door.
    /// </summary>
    private static readonly Geometry Sticker = MakeSticker();

    private static Geometry MakeSticker()
    {
        // Outer edges line up with the feet's outer edges; each notch clears its foot by 4 points.
        Point[] corners =
        [
            new(10, 110), new(210, 110), new(210, 54), new(714, 54),
            new(714, 110), new(792, 110), new(792, 448), new(714, 448),
            new(714, 522), new(88, 522), new(88, 448), new(10, 448),
        ];
        // Round every corner a little, as a die-cut label has.
        const double radius = 5;
        var geometry = new StreamGeometry();
        using (var sink = geometry.Open())
        {
            var count = corners.Length;
            for (var index = 0; index < count; index++)
            {
                var before = corners[(index + count - 1) % count];
                var corner = corners[index];
                var after = corners[(index + 1) % count];
                var into = corner - before;
                var out_ = after - corner;
                into.Normalize();
                out_.Normalize();
                var start = corner - into * radius;
                var end = corner + out_ * radius;
                if (index == 0) sink.BeginFigure(start, true, true);
                else sink.LineTo(start, true, true);
                var clockwise = into.X * out_.Y - into.Y * out_.X > 0;
                sink.ArcTo(
                    end, new Size(radius, radius), 0, false,
                    clockwise ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, true);
            }
        }
        geometry.Freeze();
        return geometry;
    }

    private static void DrawCase(DrawingContext context)
    {
        var size = new Size(Metrics.CaseWidth, Metrics.CaseHeight);
        var body = new Rect(size);
        context.DrawRoundedRectangle(
            Paint.Vertical(Paint.White(0.135), Paint.White(0.115), Paint.White(0.085)), null, body,
            Metrics.CaseRadius, Metrics.CaseRadius);
        Paint.Border(context, Paint.Solid(Paint.White(0.27)), 1, body, Metrics.CaseRadius);

        // The lip along the front edge.
        Line(context, Paint.Solid(Paint.White(0.05)), 1.5, new Point(10, 544), new Point(size.Width - 10, 544));

        // Battery door: it runs up to the top edge, with three grip ridges near the top.
        var door = Paint.Lines(
            false, new Point(89, 0), new Point(89, 16), new Point(94, 16), new Point(94, 106),
            new Point(206, 106), new Point(206, 0));
        context.DrawGeometry(Paint.Solid(Paint.White(0.145)), Paint.Stroke(Paint.Solid(Paint.White(0.04)), 1.5), door);
        for (var index = 0; index < 3; index++)
        {
            var y = 41 + index * 7.0;
            Line(context, Paint.Solid(Paint.White(0.06)), 2.5, new Point(99, y), new Point(201, y));
            Line(context, Paint.Solid(Paint.White(0.22)), 0.7, new Point(99, y + 2), new Point(201, y + 2));
        }

        // Along the top the case slopes away to a thinner edge. The slope catches the
        // light, and ends in a crease that runs the full width, door included, just
        // above the grips.
        const double crease = 33;
        context.PushClip(Paint.Rounded(body, Metrics.CaseRadius));
        context.DrawRectangle(
            Paint.Vertical(Paint.White(1, 0.075), Paint.White(1, 0.03)), null, new Rect(0, 0, size.Width, crease));
        context.Pop();
        Line(context, Paint.Solid(Paint.White(0.05)), 1.5, new Point(1, crease), new Point(size.Width - 1, crease));
        Line(
            context, Paint.Solid(Paint.White(0.2)), 0.7, new Point(1, crease + 1.5),
            new Point(size.Width - 1, crease + 1.5));

        // Rubber feet, one in each corner.
        var rubber = Paint.Vertical(Paint.Rgb(0.20, 0.21, 0.24), Paint.Rgb(0.15, 0.16, 0.18));
        foreach (var foot in new[]
        {
            new Rect(10, 58, 74, 48), new Rect(718, 58, 74, 48), new Rect(10, 452, 74, 48),
            new Rect(718, 452, 74, 48),
        })
        {
            context.DrawRoundedRectangle(rubber, Paint.Stroke(Paint.Solid(Paint.White(0.05)), 1), foot, 4, 4);
        }

        // The printed label: a matte black sticker, darker than the case it is stuck to.
        context.DrawGeometry(Paint.Solid(Paint.White(0.045)), Paint.Stroke(Paint.Solid(Paint.White(0.17)), 0.8), Sticker);
    }

    // ---- Drawing pieces ----

    /// <summary>
    /// One piece of a line of mixed lettering: its font and size, and how far it is
    /// dropped below the line, for subscripts, or raised above it.
    /// </summary>
    private readonly record struct Piece(string Text, Face Face, double Size, double Drop = 0)
    {
        public static Piece Plain(string text, double size = 10) => new(text, Face.LabelBold, size);
        public static Piece Variable(string text, double size = 10) => new(text, Face.LabelBoldOblique, size);
        public static Piece Serif(string text, double size = 12.5) => new(text, Face.LabelSerif, size);
        public static Piece Low(string text, double size = 7) => new(text, Face.LabelBold, size, 3);
        public static Piece High(string text, double size = 7) => new(text, Face.LabelBold, size, -3.5);

        public Span Span => new(Text, Face, Size);
    }

    private static double WidthOf(IEnumerable<Piece> pieces) => pieces.Sum(piece => piece.Span.Width);

    /// <summary>
    /// Draws the pieces one after another along a line. <paramref name="anchor"/> 0 starts
    /// them at the point, 0.5 centres them on it and 1 ends them there. Returns where they ended.
    /// </summary>
    private double Run(DrawingContext context, Piece[] pieces, Point point, double anchor = 0)
    {
        var x = point.X - WidthOf(pieces) * anchor;
        foreach (var piece in pieces)
        {
            x = piece.Span.Draw(
                context, x, Baseline(piece.Face, piece.Size, point.Y + piece.Drop), Ink, pixelsPerDip);
        }
        return x;
    }

    /// <summary>A line with an arrowhead at its far end.</summary>
    private static void Arrow(DrawingContext context, Point start, Point end, double head = 5, double width = 1.2)
    {
        var angle = Math.Atan2(end.Y - start.Y, end.X - start.X);
        var based = new Point(end.X - Math.Cos(angle) * head, end.Y - Math.Sin(angle) * head);
        Stroke(context, Paint.Lines(false, start, based), width);
        context.DrawGeometry(
            Ink, null,
            Paint.Lines(
                true, end,
                new Point(based.X - Math.Sin(angle) * head * 0.5, based.Y + Math.Cos(angle) * head * 0.5),
                new Point(based.X + Math.Sin(angle) * head * 0.5, based.Y - Math.Cos(angle) * head * 0.5)));
    }

    private static void Dashed(DrawingContext context, Geometry path, double width = 1.2)
    {
        var pen = new Pen(Ink, width) { DashStyle = new DashStyle([5 / width, 3.5 / width], 0) };
        pen.Freeze();
        context.DrawGeometry(null, pen, path);
    }

    /// <summary>Part of a circle, from one angle to another, in degrees measured clockwise from the right.</summary>
    private static Geometry Arc(Point center, double radius, double from, double to, bool clockwise)
    {
        Point On(double degrees) => new(
            center.X + radius * Math.Cos(degrees * Math.PI / 180), center.Y + radius * Math.Sin(degrees * Math.PI / 180));
        var swept = clockwise ? to - from : from - to;
        swept = (swept % 360 + 360) % 360;
        var geometry = new StreamGeometry();
        using (var sink = geometry.Open())
        {
            sink.BeginFigure(On(from), false, false);
            sink.ArcTo(
                On(to), new Size(radius, radius), 0, swept > 180,
                clockwise ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, true);
        }
        geometry.Freeze();
        return geometry;
    }

    /// <summary>A letter with a bar over it, as the mean is written.</summary>
    private void Barred(DrawingContext context, string letter, Point point, double size = 10)
    {
        Piece[] piece = [Piece.Variable(letter, size)];
        var half = WidthOf(piece) / 2;
        Run(context, piece, point, 0.5);
        Stroke(
            context,
            Paint.Lines(
                false, new Point(point.X - half + 0.5, point.Y - size * 0.42),
                new Point(point.X + half + 0.5, point.Y - size * 0.42)),
            1);
    }

    /// <summary>One thing over another with a line between, centred on the point.</summary>
    private void Fraction(DrawingContext context, Piece[] top, Piece[] bottom, Point point)
    {
        var half = Math.Max(WidthOf(top), WidthOf(bottom)) / 2 + 1;
        Run(context, top, new Point(point.X, point.Y - 5.6), 0.5);
        Run(context, bottom, new Point(point.X, point.Y + 5.4), 0.5);
        Stroke(context, Paint.Lines(false, new Point(point.X - half, point.Y), new Point(point.X + half, point.Y)), 0.9);
    }

    /// <summary>A small key legend in its outlined box, centred on the point.</summary>
    private void Key(DrawingContext context, Piece[] pieces, Point center, double width, double height = 11)
    {
        var rect = new Rect(center.X - width / 2, center.Y - height / 2, width, height);
        Stroke(context, new RectangleGeometry(rect), 1.1);
        Run(context, pieces, new Point(center.X, center.Y + 0.3), 0.5);
    }

    private static Geometry Segment(double x1, double y1, double x2, double y2) =>
        Paint.Lines(false, new Point(x1, y1), new Point(x2, y2));

    // ---- Battery ----

    private void DrawBatteryDiagram(DrawingContext context)
    {
        // The mark beside the cells, with its number.
        var mark = new Rect(36, 150, 25, 25);
        var middle = new Point(mark.X + mark.Width / 2, mark.Y + mark.Height / 2);
        Stroke(context, new EllipseGeometry(mark), 1.3);
        Stroke(context, new EllipseGeometry(new Rect(mark.X + 4, mark.Y + 4, mark.Width - 8, mark.Height - 8)), 1);
        Stroke(context, Arc(middle, 4.5, 200, 20, true), 1);
        Run(context, [Piece.Plain("871B", 7.5)], new Point(mark.Right + 1, mark.Bottom - 1));

        // Three cells side by side, each with a rounded end and its terminal cap.
        for (var index = 0; index < 3; index++)
        {
            var x = 104 + index * 39.0;
            const double top = 130, bottom = 198;
            var cell = new StreamGeometry();
            using (var sink = cell.Open())
            {
                sink.BeginFigure(new Point(x, top), false, true);
                sink.LineTo(new Point(x + 17, top), true, true);
                sink.QuadraticBezierTo(new Point(x + 26, top), new Point(x + 26, top + 10), true, true);
                sink.LineTo(new Point(x + 26, bottom - 10), true, true);
                sink.QuadraticBezierTo(new Point(x + 26, bottom), new Point(x + 17, bottom), true, true);
                sink.LineTo(new Point(x, bottom), true, true);
            }
            Stroke(context, cell, 1.4);
            var cap = new StreamGeometry();
            using (var sink = cap.Open())
            {
                sink.BeginFigure(new Point(x + 26, top + 10), false, false);
                sink.QuadraticBezierTo(new Point(x + 31, top + 10), new Point(x + 31, top + 16), true, true);
                sink.LineTo(new Point(x + 31, bottom - 16), true, true);
                sink.QuadraticBezierTo(new Point(x + 31, bottom - 10), new Point(x + 26, bottom - 10), true, true);
            }
            Stroke(context, cap, 1.1);
        }
        Run(context, [Piece.Plain("#1", 9.5)], new Point(195, 165), 0.5);
    }

    // ---- ISG and DSE ----

    /// <summary>
    /// The loop counter: what ISG and DSE add or take away, what they compare with, and
    /// which way each goes on to the next line or past it.
    /// </summary>
    private void DrawCounterBox(DrawingContext context)
    {
        var box = new Rect(245, 69, 213, 169);
        var middle = box.X + box.Width / 2;
        Stroke(context, new RectangleGeometry(box), 1.8);
        Run(context, [Piece.Plain("R = nnnnn.xxxyy", 10.5)], new Point(middle, box.Top + 12), 0.5);

        // The three outcomes, each in its own box.
        (string Change, string Test)[] outcomes = [("nnnnn + yy", "≤ xxx"), ("nnnnn ± yy", "> xxx"), ("nnnnn − yy", "≤ xxx")];
        for (var index = 0; index < outcomes.Length; index++)
        {
            var rect = new Rect(box.Left + 6 + index * 67.5, box.Top + 22, 66, 31);
            var centre = rect.X + rect.Width / 2;
            Stroke(context, new RectangleGeometry(rect), 1.1);
            Run(context, [Piece.Plain(outcomes[index].Change, 9)], new Point(centre, rect.Top + 9), 0.5);
            Run(context, [Piece.Plain(outcomes[index].Test, 9)], new Point(centre, rect.Top + 21.5), 0.5);
        }

        double top = box.Top + 53, bottom = box.Bottom - 9;
        // Each instruction as a line of a program between its neighbours, with the path
        // that goes on to the next line at its left and the one that skips it at its right.
        foreach (var (name, centre) in new[] { ("ISG", box.Left + 49), ("DSE", box.Left + 160) })
        {
            var stack = new Rect(centre - 16, top + 13, 32, 75);
            Stroke(context, new RectangleGeometry(stack), 1.1);
            Stroke(context, Segment(stack.Left, stack.Top + 25, stack.Right, stack.Top + 25), 1.1);
            Stroke(context, Segment(stack.Left, stack.Top + 50, stack.Right, stack.Top + 50), 1.1);
            Key(context, [Piece.Plain(name, 8.5)], new Point(centre, stack.Top + 37.5), 26, 12);

            Arrow(context, new Point(centre - 31, top), new Point(centre - 31, bottom));
            var skip = centre + 32;
            Stroke(context, Segment(skip, top, skip, stack.Top + 46), 1.2);
            Dashed(context, Arc(new Point(skip, stack.Top + 60), 14, -90, 90, true));
            Arrow(context, new Point(skip, stack.Top + 74), new Point(skip, bottom));
        }
    }

    // ---- Conversions ----

    private void DrawConversions(DrawingContext context)
    {
        var box = new Rect(471, 66, 163, 84);
        Stroke(context, new RectangleGeometry(box), 1.8);
        (string From, string To)[] rows =
            [("cm ÷ 2.54", "in"), ("kg × 2.204622622", "lbm"), ("ℓ ÷ 3.785411784", "gal"), ("°C × 1.8 + 32", "°F")];
        var height = box.Height / rows.Length;
        for (var index = 0; index < rows.Length; index++)
        {
            var y = box.Top + height * (index + 0.5);
            if (index > 0) Stroke(context, Segment(box.Left, y - height / 2, box.Right, y - height / 2), 1.1);
            Run(context, [Piece.Plain(rows[index].From, 10)], new Point(box.Left + 6, y));
            Arrow(context, new Point(box.Right - 46, y), new Point(box.Right - 31, y), 5.5, 1.4);
            Run(context, [Piece.Plain(rows[index].To, 10)], new Point(box.Right - 27, y));
        }
    }

    // ---- Errors, tests and matrix functions ----

    /// <summary>The integral sign with its limits, as the label writes ∫ of x and y.</summary>
    private static Piece[] Integral() => [Piece.Plain("∫", 12), Piece.High("x", 6.5), new Piece("y", Face.LabelBold, 6.5, 4)];

    private void DrawErrorTable(DrawingContext context)
    {
        const double left = 471, right = 780, top = TableTop;
        const double number = left + 22, test = left + 191, matrix = left + 226;
        const double header = Heading, row = Row;
        const double rows = top + header, shared = rows + row * 10, bottom = rows + row * 12;

        // Errors 10 and 11 have no test or matrix function beside them.
        Stroke(
            context,
            Paint.Lines(
                true, new Point(left, top), new Point(right, top), new Point(right, shared), new Point(test, shared),
                new Point(test, bottom), new Point(left, bottom)),
            1.8);
        Stroke(context, Segment(number, rows, number, bottom));
        Stroke(context, Segment(test, rows, test, shared));
        Stroke(context, Segment(matrix, rows, matrix, shared));
        for (var index = 0; index < 12; index++)
        {
            var y = rows + row * index;
            Stroke(context, Segment(left, y, index < 11 ? right : test, y));
        }
        Run(context, [Piece.Plain("ERROR", 13)], new Point((number + test) / 2, top + header / 2 + 0.5), 0.5);
        Run(context, [Piece.Plain("TEST", 13)], new Point(test + 20, top + header / 2 + 0.5), 0.5);
        Run(context, [Piece.Plain("MATRIX", 13)], new Point(right - 40, top + header / 2 + 0.5), 0.5);

        const double e = 10.5;
        Piece[][] errors =
        [
            [Piece.Plain("y ÷ 0,  LN 0, …", e)], [Piece.Plain("LN A, SIN A, …", e)], [Piece.Plain("Σ Error", e)],
            [Piece.Plain("R?, A", e), Piece.Low("i j"), Piece.Plain("?", e)],
            [Piece.Plain("LBL?,GTO>MEM,PRGM>MEM", 10)], [Piece.Plain("> 7 ", e)],
            [Piece.Plain("SF > 9, CF > 9, F? > 9", e)],
            [Piece.Plain("SOLVE(SOLVE), "), .. Integral(), Piece.Plain(" ("), .. Integral(), Piece.Plain(")")],
            [Piece.Plain("SOLVE ?", e)], [], [Piece.Plain("DIM > MEM", e)], [Piece.Plain("DIM A ≠ DIM B", e)],
        ];
        string[] tests = ["≠0", ">0", "<0", "≥0", "≤0", "=y", "≠y", ">y", "<y", "≥y"];
        const double m = 9.5;
        Piece[][] matrices =
        [
            [Piece.Plain("0 DIM", m)],
            [Piece.Plain("1→R", m), Piece.Low("0"), Piece.Plain(",1→R", m), Piece.Low("1")],
            [Piece.Plain("A", m), Piece.High("P"), Piece.Plain(" → Ã", m)],
            [Piece.Plain("Ã → A", m), Piece.High("P")],
            [Piece.Plain("A", m), Piece.High("T")],
            [Piece.Plain("A", m), Piece.High("T"), Piece.Plain("B", m)],
            [Piece.Plain("B = B − AC", m)],
            [Piece.Plain("MAX Σ | a", m), Piece.Low("i j"), Piece.Plain(" |", m)],
            [
                Piece.Plain("(Σ | a", m), Piece.Low("i j"), Piece.Plain(" |", m), Piece.High("2"), Piece.Plain(") ", m),
                Piece.High("½", 9),
            ],
            [Piece.Plain("| A |", m)],
        ];
        for (var index = 0; index < 12; index++)
        {
            var y = rows + row * (index + 0.5) + 0.5;
            Run(context, [Piece.Plain(index.ToString(), 12.5)], new Point((left + number) / 2, y), 0.5);
            var end = Run(context, errors[index], new Point(number + 5, y));
            if (index == 5) Key(context, [Piece.Plain("RTN", m)], new Point(end + 16, y), 30, 14.5);
            if (index == 9)
            {
                Key(context, [Piece.Plain("ON", m)], new Point(number + 20, y), 28, 14.5);
                Stroke(context, Segment(number + 42, y + 8, number + 50, y - 8), 1.3);
                Key(context, [Piece.Plain("×", 11)], new Point(number + 64, y), 16, 14.5);
            }
            if (index >= 10) continue;
            var relation = tests[index];
            Piece[] pieces =
            [
                Piece.Serif("x", 15), Piece.Plain(relation[..1], 12),
                relation.EndsWith('y') ? Piece.Serif("y", 15) : Piece.Plain("0", 12.5),
            ];
            Run(context, pieces, new Point((test + matrix) / 2, y - 0.5), 0.5);
            Run(context, matrices[index], new Point(matrix + 5, y));
        }
    }

    // ---- Statistics registers ----

    private void DrawSumsTable(DrawingContext context)
    {
        const double header = Row;
        var box = new Rect(34, LowerTop, 94, header + 135);
        Stroke(context, new RectangleGeometry(box), 1.8);
        Stroke(context, Segment(box.Left, box.Top + header, box.Right, box.Top + header));
        Run(context, [Piece.Serif("Σ", 16)], new Point(box.X + box.Width / 2, box.Top + header / 2), 0.5);
        const double size = 11;
        Piece[][] sums =
        [
            [Piece.Variable("n", size)], [Piece.Plain("Σ", size), Piece.Variable("x", size)],
            [Piece.Plain("Σ", size), Piece.Variable("x", size), Piece.High("2")],
            [Piece.Plain("Σ", size), Piece.Variable("y", size)],
            [Piece.Plain("Σ", size), Piece.Variable("y", size), Piece.High("2")],
            [Piece.Plain("Σ", size), Piece.Variable("xy", size)],
        ];
        var row = (box.Height - header - 8) / sums.Length;
        for (var index = 0; index < sums.Length; index++)
        {
            var y = box.Top + header + 4 + row * (index + 0.5);
            Run(context, sums[index], new Point(box.Left + 34, y), 1);
            Arrow(context, new Point(box.Left + 40, y), new Point(box.Left + 58, y), 5.5, 1.4);
            Run(context, [Piece.Plain("R", size), Piece.Low((index + 2).ToString(), 7.5)], new Point(box.Left + 63, y));
        }
    }

    // ---- What the two-number functions take and give ----

    private void DrawFunctionTable(DrawingContext context)
    {
        const double left = 135, right = 461, top = LowerTop;
        const double header = Row, row = Row, bottom = top + header + row * 9;
        const double keys = left + 53, xs = keys + 64, ys = xs + 38;
        Stroke(context, new RectangleGeometry(new Rect(left, top, right - left, bottom - top)), 1.8);
        foreach (var x in new[] { keys, xs, ys }) Stroke(context, Segment(x, top, x, bottom));
        Run(context, [Piece.Serif("x", 17)], new Point((keys + xs) / 2, top + header / 2 - 1), 0.5);
        Run(context, [Piece.Serif("y", 17)], new Point((xs + ys) / 2, top + header / 2 - 1.5), 0.5);

        const double size = 11.5, legend = 9.5, tall = 14;
        const double xMiddle = (keys + xs) / 2, yMiddle = (xs + ys) / 2, keyMiddle = (left + keys) / 2;
        for (var index = 0; index < 9; index++)
        {
            var lineY = top + header + row * index;
            Stroke(context, Segment(left, lineY, ys, lineY));
            var y = lineY + row / 2 + 0.3;
            Point xAt = new(xMiddle, y), yAt = new(yMiddle, y), keyAt = new(keyMiddle, y);
            switch (index)
            {
                case 0:
                    Key(context, [Piece.Plain("→P", legend)], keyAt, 28, tall);
                    Run(context, [Piece.Variable("r", size)], xAt, 0.5);
                    Run(context, [Piece.Plain("θ", size)], yAt, 0.5);
                    break;
                case 1:
                    Key(context, [Piece.Plain("→R", legend)], keyAt, 28, tall);
                    Run(context, [Piece.Variable("x", size)], xAt, 0.5);
                    Run(context, [Piece.Variable("y", size)], yAt, 0.5);
                    break;
                case 2:
                    Key(context, [], keyAt, 18, tall);
                    Barred(context, "x", new Point(keyAt.X, keyAt.Y + 0.8), legend);
                    Barred(context, "x", xAt, size);
                    Barred(context, "y", yAt, size);
                    break;
                case 3:
                    Key(context, [Piece.Variable("s", legend)], keyAt, 18, tall);
                    Run(context, [Piece.Variable("s", size), Piece.Low("x", 8)], xAt, 0.5);
                    Run(context, [Piece.Variable("s", size), Piece.Low("y", 8)], yAt, 0.5);
                    break;
                case 4:
                    Key(
                        context, [Piece.Variable("ŷ", legend), Piece.Plain(", ", legend), Piece.Variable("r", legend)],
                        keyAt, 28, tall);
                    Run(context, [Piece.Variable("ŷ", size)], xAt, 0.5);
                    Run(context, [Piece.Variable("r", size)], yAt, 0.5);
                    break;
                case 5:
                    Key(context, [Piece.Plain("L.R.", legend)], keyAt, 30, tall);
                    Run(context, [Piece.Variable("B", size)], xAt, 0.5);
                    Run(context, [Piece.Variable("A", size)], yAt, 0.5);
                    break;
                case 6:
                    Key(context, [Piece.Plain("RCL", 8.5)], new Point(keyAt.X - 12, y), 23, tall);
                    Key(context, [Piece.Plain("Σ+", legend)], new Point(keyAt.X + 13, y), 22, tall);
                    Run(context, [Piece.Plain("Σ", size), Piece.Variable("x", size)], xAt, 0.5);
                    Run(context, [Piece.Plain("Σ", size), Piece.Variable("y", size)], yAt, 0.5);
                    break;
                case 7:
                    Key(context, [Piece.Plain("%", legend)], keyAt, 20, tall);
                    Fraction(context, [Piece.Variable("x·y", 8.5)], [Piece.Plain("100", 8)], xAt);
                    Run(context, [Piece.Variable("y", size)], yAt, 0.5);
                    break;
                default:
                    Key(context, [Piece.Plain("Δ%", legend)], keyAt, 26, tall);
                    Fraction(
                        context, [Piece.Variable("x−y", 8.5)], [Piece.Variable("y", 8.5)],
                        new Point(xMiddle - 15, y - 0.5));
                    Run(context, [Piece.Plain("× 100", 8.5)], new Point(xMiddle - 2, y));
                    Run(context, [Piece.Variable("y", size)], yAt, 0.5);
                    break;
            }
        }

        // A brace gathers two rows and points at the picture of what they work out.
        void Brace(int first)
        {
            double from = top + header + row * first + 3, to = from + row * 2 - 6, middle = (from + to) / 2;
            var path = new StreamGeometry();
            using (var sink = path.Open())
            {
                sink.BeginFigure(new Point(ys + 3, from), false, false);
                sink.QuadraticBezierTo(new Point(ys + 7, from), new Point(ys + 7, from + 6), true, true);
                sink.LineTo(new Point(ys + 7, middle - 5), true, true);
                sink.QuadraticBezierTo(new Point(ys + 7, middle), new Point(ys + 11, middle), true, true);
                sink.QuadraticBezierTo(new Point(ys + 7, middle), new Point(ys + 7, middle + 5), true, true);
                sink.LineTo(new Point(ys + 7, to - 6), true, true);
                sink.QuadraticBezierTo(new Point(ys + 7, to), new Point(ys + 3, to), true, true);
            }
            path.Freeze();
            Stroke(context, path, 1.2);
            Arrow(context, new Point(ys + 15, middle), new Point(ys + 28, middle), 5.5, 1.4);
        }

        // Rectangular and polar: r and θ, or x and y, name the same point.
        Brace(0);
        const double plotLeft = ys + 35, plotRight = right - 22;
        const double polarTop = top + 31, polarBottom = top + 106;
        Stroke(
            context,
            Paint.Lines(
                false, new Point(plotLeft, polarTop - 8), new Point(plotLeft, polarBottom),
                new Point(plotRight + 4, polarBottom)),
            1.2);
        Dashed(
            context,
            Paint.Lines(
                false, new Point(plotLeft, polarTop), new Point(plotRight, polarTop), new Point(plotRight, polarBottom)));
        Stroke(context, Segment(plotLeft, polarBottom, plotRight, polarTop), 1.2);
        Run(context, [Piece.Variable("x", 10.5)], new Point((plotLeft + plotRight) / 2, polarTop - 10), 0.5);
        Run(context, [Piece.Variable("y", 10.5)], new Point(plotRight + 10, (polarTop + polarBottom) / 2), 0.5);
        Run(context, [Piece.Variable("r", 10.5)], new Point(plotLeft + 42, polarBottom - 42), 0.5);
        var slope = Math.Atan2(polarBottom - polarTop, plotRight - plotLeft);
        Stroke(
            context,
            Arc(new Point(plotLeft, polarBottom), 96, 0, (-slope + 0.07) * 180 / Math.PI, false), 1.1);
        var tip = new Point(plotLeft + 96 * Math.Cos(slope), polarBottom - 96 * Math.Sin(slope));
        Arrow(context, new Point(tip.X + 2.6, tip.Y + 6), tip, 5.5, 1);
        Run(context, [Piece.Plain("θ", 10.5)], new Point(plotLeft + 80, polarBottom - 17), 0.5);

        // Linear regression: the line through the points, its slope A and intercept B.
        Brace(4);
        const double fitTop = top + 128, fitBottom = bottom - 12;
        Stroke(
            context,
            Paint.Lines(
                false, new Point(plotLeft, fitTop), new Point(plotLeft, fitBottom), new Point(plotRight + 8, fitBottom)),
            1.2);
        Point start = new(plotLeft - 6, fitBottom - 5), end = new(plotRight + 6, fitTop + 2);
        Stroke(context, Paint.Lines(false, start, end), 1.2);
        Point On(double fraction) => new(start.X + (end.X - start.X) * fraction, start.Y + (end.Y - start.Y) * fraction);
        Point intercept = On(6 / (end.X - start.X)), near = On(0.36), far = On(0.9);
        foreach (var point in new[] { intercept, near, far }) context.DrawEllipse(Ink, null, point, 2.6, 2.6);
        Dashed(context, Paint.Lines(false, near, new Point(far.X, near.Y), far));
        Run(context, [Piece.Variable("A = y/x", 10.5)], new Point(plotLeft + 14, fitTop + 12));
        Run(context, [Piece.Variable("x", 10.5)], new Point((near.X + far.X) / 2, near.Y + 10), 0.5);
        Run(context, [Piece.Variable("y", 10.5)], new Point(far.X + 10, (near.Y + far.Y) / 2), 0.5);
        Run(context, [Piece.Variable("B", 9.5)], new Point(plotLeft + 13, fitBottom + 6.5), 0.5);
    }

    // ---- Credit ----

    /// <summary>Where the real label has its notice of compliance, under the error table.</summary>
    private void DrawCredit(DrawingContext context)
    {
        string[] lines = ["\u201CBuilt with admiration and care", "by softwarenerd using AI.\u201D"];
        for (var index = 0; index < lines.Length; index++)
        {
            var span = new Span(lines[index], Face.LabelBold, 9.5, Tracking: 0.7);
            span.Draw(context, index == 0 ? 471 : 476, 476 + index * 13.5 + span.Ascent, Ink, pixelsPerDip);
        }
    }
}
