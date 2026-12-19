// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace SN15C.App;

internal static class Metrics
{
    public const double KeyWidth = 56;
    public const double KeyHeight = 54;
    public const double LegendHeight = 26;
    public const double PitchX = 74;
    public const double PitchY = 88;

    public const double KeyboardWidth = PitchX * 9 + KeyWidth;
    public const double KeyboardHeight = PitchY * 3 + LegendHeight + KeyHeight;

    /// <summary>Black case visible either side of the bezel and keyboard.</summary>
    public const double BodyMargin = 16;
    public const double PanelPadding = 24;
    public const double FrameWidth = 3;
    public const double LcdWidth = 400;
    public const double LcdHeight = 88;
    public const double NameplateHeight = 13;
    public const double BendHeight = 11;

    /// <summary>The whole calculator, front or back.</summary>
    public const double CaseWidth = KeyboardWidth + 2 * PanelPadding + 2 * BodyMargin;
    public const double CaseHeight = 562;
    public const double CaseRadius = 12;

    public const double BezelHeight = 26 + BendHeight + 4 + LcdHeight + 5 + 26;
    public const double PanelTop = BezelHeight + 14;
    public const double PanelHeight = 12 + KeyboardHeight + NameplateHeight + 11;
    public const double KeyboardLeft = BodyMargin + PanelPadding;
    public const double KeyboardTop = PanelTop + 12;
}

/// <summary>Colours and brushes. Everything made here is frozen, so it is cheap to draw with.</summary>
internal static class Paint
{
    public static Color Rgb(double red, double green, double blue, double alpha = 1) =>
        Color.FromArgb(Channel(alpha), Channel(red), Channel(green), Channel(blue));

    public static Color White(double white, double alpha = 1) => Rgb(white, white, white, alpha);

    public static Color Black(double alpha) => Rgb(0, 0, 0, alpha);

    /// <summary>The silver of the trim: a grey of this brightness.</summary>
    public static Color Metal(double white) => White(white);

    /// <summary>The colour made lighter or darker by adding to each channel.</summary>
    public static Color Shifted(Color color, double amount) =>
        Color.FromArgb(
            color.A, Channel(color.R / 255.0 + amount), Channel(color.G / 255.0 + amount), Channel(color.B / 255.0 + amount));

    private static byte Channel(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);

    public static readonly Color PanelColor = Rgb(0.115, 0.115, 0.12);
    public static readonly Color GoldColor = Rgb(0.91, 0.66, 0.22);
    public static readonly Color BlueColor = Rgb(0.22, 0.62, 0.90);
    public static readonly Color LegendColor = White(0.91);

    public static readonly Brush Panel = Solid(PanelColor);
    public static readonly Brush Gold = Solid(GoldColor);
    public static readonly Brush Blue = Solid(BlueColor);
    public static readonly Brush SilverText = Solid(Rgb(0.74, 0.74, 0.77));

    public static readonly Brush Body = Vertical(White(0.13), White(0.075), White(0.05));

    /// <summary>Polished metal trim, lit unevenly along its length.</summary>
    public static readonly Brush Silver = Horizontal(Metal(0.62), Metal(0.88), Metal(0.70), Metal(0.92), Metal(0.66));

    public static Brush Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    public static Brush Vertical(params Color[] colors) => Gradient(new Point(0, 0), new Point(0, 1), Even(colors));

    public static Brush Horizontal(params Color[] colors) => Gradient(new Point(0, 0), new Point(1, 0), Even(colors));

    public static Brush Diagonal(params Color[] colors) => Gradient(new Point(0, 0), new Point(1, 1), Even(colors));

    public static Brush Vertical(params (Color Color, double Offset)[] stops) =>
        Gradient(new Point(0, 0), new Point(0, 1), stops);

    private static (Color, double)[] Even(Color[] colors) =>
        colors.Select((color, index) => (color, colors.Length == 1 ? 0 : (double)index / (colors.Length - 1))).ToArray();

    private static Brush Gradient(Point start, Point end, (Color Color, double Offset)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = start, EndPoint = end };
        foreach (var (color, offset) in stops) brush.GradientStops.Add(new GradientStop(color, offset));
        brush.Freeze();
        return brush;
    }

    public static Pen Stroke(Brush brush, double width, bool round = false)
    {
        var pen = new Pen(brush, width);
        if (round)
        {
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.LineJoin = PenLineJoin.Round;
        }
        pen.Freeze();
        return pen;
    }

    /// <summary>A rounded rectangle outlined just inside its edge.</summary>
    public static void Border(DrawingContext context, Brush brush, double width, Rect rect, double radius)
    {
        var inset = width / 2;
        context.DrawRoundedRectangle(
            null, Stroke(brush, width),
            new Rect(rect.X + inset, rect.Y + inset, rect.Width - width, rect.Height - width),
            Math.Max(0, radius - inset), Math.Max(0, radius - inset));
    }

    public static Geometry Rounded(Rect rect, double radius)
    {
        var geometry = new RectangleGeometry(rect, radius, radius);
        geometry.Freeze();
        return geometry;
    }

    /// <summary>An open or closed run of straight lines.</summary>
    public static Geometry Lines(bool closed, params Point[] points)
    {
        var geometry = new StreamGeometry();
        using (var sink = geometry.Open())
        {
            sink.BeginFigure(points[0], true, closed);
            sink.PolyLineTo(points.Skip(1).ToArray(), true, false);
        }
        geometry.Freeze();
        return geometry;
    }
}
