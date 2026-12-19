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
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CalcKey = SN15C.Engine.Key;

namespace SN15C.App;

/// <summary>The face of the calculator: the case, the display, the badge and the keys.</summary>
internal sealed class FrontView : Canvas
{
    public LcdView Lcd { get; } = new();
    public BadgeView Badge { get; } = new();
    public IReadOnlyDictionary<CalcKey, KeyView> Keys => keys;

    private readonly Dictionary<CalcKey, KeyView> keys = [];

    /// <summary>A key goes down under the pointer, and comes back up.</summary>
    public event Action<CalcKey>? KeyPressed;
    public event Action? KeyReleased;

    public FrontView()
    {
        Width = Metrics.CaseWidth;
        Height = Metrics.CaseHeight;
        SnapsToDevicePixels = true;

        Place(new CaseView(), 0, 0);
        Place(Lcd, Metrics.BodyMargin + 89 + 18, 26 + Metrics.BendHeight + 4);
        Place(Badge, Metrics.CaseWidth - Metrics.BodyMargin - 16 - BadgeView.Size.Width, 20 + Metrics.BendHeight);

        foreach (var spec in KeyLayout.Keys)
        {
            var view = new KeyView(spec);
            view.Pressed += () => KeyPressed?.Invoke(spec.Key);
            view.Released += () => KeyReleased?.Invoke();
            keys[spec.Key] = view;
            Place(
                view,
                Metrics.KeyboardLeft + Metrics.PitchX * spec.Col - KeyView.Inset,
                Metrics.KeyboardTop + Metrics.PitchY * spec.Row + Metrics.LegendHeight - KeyView.Inset);
        }
    }

    private void Place(UIElement element, double x, double y)
    {
        SetLeft(element, x);
        SetTop(element, y);
        Children.Add(element);
    }
}

/// <summary>Everything on the face that never changes: case, bezel, keyboard panel and gold legends.</summary>
internal sealed class CaseView : FrameworkElement
{
    private static readonly Brush Bend = Paint.Solid(Paint.White(1, 0.07));
    private static readonly Brush CaseEdge = Paint.Vertical(Paint.White(0.30), Paint.White(0.04));
    private static readonly Brush Brushed = Paint.Vertical(
        (Paint.Metal(0.86), 0), (Paint.Metal(0.74), 0.35), (Paint.Metal(0.80), 0.6), (Paint.Metal(0.66), 1));
    private static readonly Brush Fold = Paint.Vertical(Paint.Black(0.16), Paint.Black(0.07));
    private static readonly Brush Lip = Paint.Vertical(Paint.Metal(0.52), Paint.Metal(0.78), Paint.Metal(0.95));
    private static readonly Brush LipEdge = Paint.Vertical(Paint.White(0.36), Paint.White(1.0));

    public CaseView()
    {
        Width = Metrics.CaseWidth;
        Height = Metrics.CaseHeight;
    }

    protected override void OnRender(DrawingContext context)
    {
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        DrawCase(context);
        DrawBezel(context);
        DrawPanel(context, pixelsPerDip);
        DrawLegends(context, pixelsPerDip);
    }

    private static void DrawCase(DrawingContext context)
    {
        var body = new Rect(0, 0, Metrics.CaseWidth, Metrics.CaseHeight);
        context.DrawRoundedRectangle(Paint.Body, null, body, Metrics.CaseRadius, Metrics.CaseRadius);
        // The case's top edge bends away, catching a little more light on the end caps.
        context.PushClip(Paint.Rounded(body, Metrics.CaseRadius));
        context.DrawRectangle(Bend, null, new Rect(0, 0, body.Width, Metrics.BendHeight));
        context.Pop();
        Paint.Border(context, CaseEdge, 1, body, Metrics.CaseRadius);
    }

    private static void DrawBezel(DrawingContext context)
    {
        var bezel = new Rect(Metrics.BodyMargin, 0, Metrics.CaseWidth - 2 * Metrics.BodyMargin, Metrics.BezelHeight);

        // Brushed aluminium: a soft vertical gradient under fine horizontal streaks.
        context.DrawRectangle(Brushed, null, bezel);
        // A fixed seed keeps the grain identical on every redraw.
        ulong seed = 0x15C;
        double Random()
        {
            unchecked
            {
                seed = seed * 6364136223846793005 + 1442695040888963407;
            }
            return (seed >> 33) / (double)(1u << 31);
        }
        for (var y = 0.0; y < bezel.Height; y += 0.5)
        {
            var start = Random() < 0.7 ? 0 : Random() * bezel.Width;
            var length = Random() < 0.7 ? bezel.Width : Random() * bezel.Width;
            var white = Random() < 0.5;
            var shade = Paint.Solid(white ? Paint.White(1, 0.03 + Random() * 0.07) : Paint.Black(0.03 + Random() * 0.07));
            var right = Math.Min(start + length, bezel.Width);
            context.DrawRectangle(shade, null, new Rect(bezel.X + start, y, right - start, 0.5));
        }

        // The metal runs to the top of the case and folds back along a crease.
        context.DrawRectangle(Fold, null, new Rect(bezel.X, 0, bezel.Width, Metrics.BendHeight - 1));
        context.DrawRectangle(
            Paint.Solid(Paint.Black(0.22)), null, new Rect(bezel.X, Metrics.BendHeight - 1, bezel.Width, 0.5));
        context.DrawRectangle(
            Paint.Solid(Paint.White(1, 0.55)), null, new Rect(bezel.X, Metrics.BendHeight - 0.5, bezel.Width, 1));
        context.DrawRectangle(Paint.Solid(Paint.Black(0.45)), null, new Rect(bezel.X, bezel.Bottom - 1.5, bezel.Width, 1.5));

        // The glass is sunk behind a bevelled silver lip.
        var lip = new Rect(
            Metrics.BodyMargin + 89, 26 + Metrics.BendHeight, Metrics.LcdWidth + 36, Metrics.LcdHeight + 9);
        context.DrawRoundedRectangle(Lip, null, lip, 7, 7);
        Paint.Border(context, LipEdge, 1, lip, 7);
    }

    private static void DrawPanel(DrawingContext context, double pixelsPerDip)
    {
        var panel = new Rect(
            Metrics.BodyMargin, Metrics.PanelTop, Metrics.CaseWidth - 2 * Metrics.BodyMargin, Metrics.PanelHeight);
        context.PushClip(Paint.Rounded(panel, 8));
        context.DrawRectangle(Paint.Panel, null, panel);
        Paint.Border(context, Paint.Silver, Metrics.FrameWidth, panel, 8);

        // The name set into the bottom edge of the keyboard frame, which thickens into a bar
        // beside it. The metal runs the panel's whole width, so the bars share its lighting.
        var plate = new Rect(panel.X, panel.Bottom - Metrics.NameplateHeight, panel.Width, Metrics.NameplateHeight);
        var name = new Span("S O F T W A R E \u2022 N E R D", Face.NeueRegular, 12.5, Tracking: 7);
        var nameLeft = plate.X + 26;
        var nameWidth = 14 + name.Width + 8;
        context.PushClip(new CombinedGeometry(
            GeometryCombineMode.Exclude, new RectangleGeometry(plate),
            new RectangleGeometry(new Rect(nameLeft, plate.Y, nameWidth, plate.Height))));
        context.DrawRectangle(Paint.Silver, null, new Rect(panel.X, plate.Y, panel.Width, plate.Height));
        context.Pop();
        context.DrawRectangle(Paint.Panel, null, new Rect(nameLeft, plate.Y, nameWidth, plate.Height));
        var nameTop = plate.Y + (plate.Height - (name.Ascent + name.Descent)) / 2 - 1;
        name.Draw(context, nameLeft + 14, nameTop + name.Ascent, Paint.SilverText, pixelsPerDip);

        context.Pop();
        Paint.Border(context, Paint.Solid(Paint.Black(0.6)), 0.5, panel, 8);
    }

    private static void DrawLegends(DrawingContext context, double pixelsPerDip)
    {
        // A gold bracket with its title set into the top line.
        foreach (var group in KeyLayout.Groups)
        {
            var frame = new Rect(
                Metrics.KeyboardLeft + Metrics.PitchX * group.FirstCol,
                Metrics.KeyboardTop + Metrics.PitchY * group.Row - 3,
                Metrics.PitchX * (group.LastCol - group.FirstCol) + Metrics.KeyWidth, 11);
            var top = frame.Top + 4;
            context.DrawGeometry(
                null, Paint.Stroke(Paint.Gold, 1),
                Paint.Lines(
                    false, new Point(frame.Left + 0.5, frame.Bottom), new Point(frame.Left + 0.5, top),
                    new Point(frame.Right - 0.5, top), new Point(frame.Right - 0.5, frame.Bottom)));
            var title = new Legend(group.Title, 10, LegendWeight.Medium, 0.5);
            var center = new Point(frame.Left + frame.Width / 2, frame.Top + frame.Height / 2);
            context.DrawRectangle(
                Paint.Panel, null,
                new Rect(center.X - title.Width / 2 - 5, center.Y - title.Height / 2, title.Width + 10, title.Height));
            title.DrawCentered(context, center, Paint.Gold, pixelsPerDip);
        }

        // Each key's gold f-legend stands above it.
        foreach (var spec in KeyLayout.Keys)
        {
            if (spec.F == null) continue;
            var x = Metrics.KeyboardLeft + Metrics.PitchX * spec.Col;
            var y = Metrics.KeyboardTop + Metrics.PitchY * spec.Row;
            new Legend(spec.F, 11.5, LegendWeight.Medium, 0.5).DrawAbove(
                context, x + Metrics.KeyWidth / 2, y + Metrics.LegendHeight - 5, Paint.Gold, pixelsPerDip);
        }
    }
}

/// <summary>
/// A Voyager key: a recessed well holding a cap with a top face for the main legend
/// and a slanted front face for the blue g-legend.
///
/// The key reports going down and coming up separately, because the calculator shows
/// some things only while a key is held.
/// </summary>
internal sealed class KeyView : FrameworkElement
{
    /// <summary>Room around the cap for its well.</summary>
    public const double Inset = 4;

    private const double FrontHeight = 19;
    private const double BevelHeight = 3.15;
    private const double RidgeHeight = 9.8;
    private const double CornerRadius = 4.5;
    private const double WellMargin = 3.5;

    /// <summary>Shades for the faces of a key cap.</summary>
    private sealed record KeyColors(Color Bevel, Color Face, Color Ridge, Color FrontTop, Color FrontBottom, Color Legend);

    private static readonly KeyColors Dark = new(
        Paint.White(0.34), Paint.White(0.19), Paint.White(0.25), Paint.White(0.085), Paint.White(0.12),
        Paint.LegendColor);
    private static readonly KeyColors GoldKey = new(
        Paint.Rgb(0.98, 0.76, 0.36), Paint.Rgb(0.92, 0.64, 0.15), Paint.Rgb(0.95, 0.69, 0.22),
        Paint.Rgb(0.80, 0.54, 0.10), Paint.Rgb(0.84, 0.58, 0.13), Colors.Black);
    private static readonly KeyColors BlueKey = new(
        Paint.Rgb(0.52, 0.78, 0.97), Paint.Rgb(0.22, 0.60, 0.90), Paint.Rgb(0.30, 0.66, 0.93),
        Paint.Rgb(0.11, 0.47, 0.78), Paint.Rgb(0.14, 0.51, 0.82), Colors.Black);

    private static readonly Pen WellEdge = Paint.Stroke(Paint.Vertical(Colors.Black, Paint.White(0.24)), 1);

    private readonly KeySpec spec;
    private readonly KeyColors colors;
    private bool isDown;

    /// <summary>The pointer presses the key, and lets it go.</summary>
    public event Action? Pressed;
    public event Action? Released;

    public KeyView(KeySpec spec)
    {
        this.spec = spec;
        colors = spec.Key switch
        {
            CalcKey.ShiftF => GoldKey,
            CalcKey.ShiftG => BlueKey,
            _ => Dark,
        };
        Width = Metrics.KeyWidth + 2 * Inset;
        Height = (spec.Key == CalcKey.Enter ? Metrics.KeyHeight + Metrics.PitchY : Metrics.KeyHeight) + 2 * Inset;
    }

    /// <summary>True while the key is drawn pushed in, by the pointer or from the keyboard.</summary>
    public bool IsDown
    {
        get => isDown;
        set
        {
            if (isDown == value) return;
            isDown = value;
            InvalidateVisual();
        }
    }

    /// <summary>ON has a single face; every other key has a front face, even where it carries no legend.</summary>
    private bool HasFront => spec.Key != CalcKey.On;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!CaptureMouse()) return;
        IsDown = true;
        Pressed?.Invoke();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if (!isDown) return;
        IsDown = false;
        Released?.Invoke();
    }

    protected override HitTestResult HitTestCore(PointHitTestParameters parameters) =>
        new PointHitTestResult(this, parameters.HitPoint);

    protected override void OnRender(DrawingContext context)
    {
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var capHeight = ActualHeight - 2 * Inset;

        var well = new Rect(
            Inset - WellMargin, Inset - WellMargin, Metrics.KeyWidth + 2 * WellMargin, capHeight + 2 * WellMargin);
        context.DrawRoundedRectangle(
            Brushes.Black, WellEdge, well, CornerRadius + WellMargin, CornerRadius + WellMargin);

        // Pressed, the cap sinks a little and darkens.
        var shade = isDown ? -0.06 : 0;
        Color Shaded(Color color) => Paint.Shifted(color, shade);
        var cap = new Rect(Inset, Inset + (isDown ? 1.5 : 0), Metrics.KeyWidth, capHeight);
        var legend = Paint.Solid(Shaded(colors.Legend));
        context.PushClip(Paint.Rounded(cap, CornerRadius));

        // The bevel and ridge are fixed heights, so the tall ENTER key gets the same edges.
        var face = new Rect(cap.X, cap.Y, cap.Width, HasFront ? cap.Height - FrontHeight : cap.Height);
        context.DrawRectangle(
            Paint.Vertical(
                (Shaded(colors.Bevel), 0), (Shaded(colors.Bevel), BevelHeight / face.Height),
                (Shaded(colors.Face), (BevelHeight + 1.75) / face.Height),
                (Shaded(colors.Face), 1 - RidgeHeight / face.Height),
                (Shaded(HasFront ? colors.Ridge : colors.Face), 1)),
            null, face);
        DrawMainLegend(context, face, legend, pixelsPerDip);

        if (HasFront)
        {
            var front = new Rect(cap.X, face.Bottom, cap.Width, FrontHeight);
            context.DrawRectangle(Paint.Vertical(Shaded(colors.FrontTop), Shaded(colors.FrontBottom)), null, front);
            if (spec.G is { } g)
            {
                // A lone lowercase s looks small beside the capitals, so it is set a size up.
                // Capitals sit above the middle of their line box. The π, a larger
                // serif letter, sits low in its own, so it is raised to stand on the
                // capitals' baseline, where it is as tall as they are.
                // A legend with a serif variable has a taller line box, which would
                // set it two points lower than the rest, so it is raised by as much.
                // The signs after a 12 stand a little taller than the digits, and the legend with
                // the tall x after capitals sits lower than the ones that are mostly x.
                var offset = g == "π" ? -2 : g.StartsWith("LST") ? -2.5 : g.Contains('‹') ? -1.5
                    : g.Contains('{') ? -0.5 : g == "s" ? 0.5 : g.StartsWith("12") ? 2.75 : 1.5;
                new Legend(g, g == "s" ? 12.5 : 10.5, LegendWeight.Bold, 0.7).DrawCentered(
                    context, new Point(front.X + front.Width / 2, front.Y + front.Height / 2 + offset),
                    Paint.Solid(Shaded(Paint.BlueColor)), pixelsPerDip);
            }
        }
        context.Pop();
    }

    private void DrawMainLegend(DrawingContext context, Rect face, Brush brush, double pixelsPerDip)
    {
        var center = new Point(face.X + face.Width / 2, face.Y + face.Height / 2);
        switch (spec.Key)
        {
            case CalcKey.Enter:
            {
                // The letters stand one above another down the tall key.
                var line = 16 * (Face.NeueMedium.Ascent + Face.NeueMedium.Descent);
                var top = center.Y - line * spec.Label.Length / 2;
                foreach (var letter in spec.Label)
                {
                    new Legend(letter.ToString(), 16, LegendWeight.Medium).DrawCentered(
                        context, new Point(center.X, top + line / 2), brush, pixelsPerDip);
                    top += line;
                }
                break;
            }
            case CalcKey.ShiftF or CalcKey.ShiftG:
                // Same size as the plain legends. The f, as tall as a capital, sits on their baseline.
                // The g is raised so that the whole letter, tail included, is centred in the same
                // band, as it is on the real key.
                new Legend(spec.Label, 17.5, LegendWeight.Medium).DrawCentered(
                    context, new Point(center.X, center.Y + (spec.Key == CalcKey.ShiftG ? -2.1 : 1.3)), brush,
                    pixelsPerDip);
                break;
            case CalcKey.Divide:
                // The font's sign has square dots. The original's are round.
                context.DrawGeometry(
                    brush, null, Glyphs.Divide(new Rect(center.X + 0.5 - 7.5, center.Y + 1.5 - 7.3, 15, 14.6)));
                break;
            case CalcKey.Multiply:
                // Drawn to the plus sign's exact size and stroke width, which the font's sign lacks.
                context.DrawGeometry(
                    brush, null, Glyphs.Cross(new Rect(center.X + 0.5 - 7.5, center.Y + 1.5 - 7.5, 15, 15), 3.9));
                break;
            case CalcKey.Add or CalcKey.Subtract:
            {
                // Bars of the multiplication sign's size and weight.
                const double length = 15, weight = 3.9;
                var middle = new Point(center.X + 0.5, center.Y + 1.5);
                context.DrawRectangle(
                    brush, null, new Rect(middle.X - length / 2, middle.Y - weight / 2, length, weight));
                if (spec.Key == CalcKey.Add)
                {
                    context.DrawRectangle(
                        brush, null, new Rect(middle.X - weight / 2, middle.Y - length / 2, weight, length));
                }
                break;
            }
            case CalcKey.Dot:
                // The font's bullet is small. The original's point is a bold round dot.
                context.DrawEllipse(brush, null, new Point(center.X, center.Y + 0.75), 3.75, 3.75);
                break;
            default:
            {
                // The exchange key's legend is a little larger than the other variable legends.
                var size = spec.Key == CalcKey.Swap ? 16.5
                    : spec.Label.Contains('{') || spec.Label.Contains('«') ? 15.5
                    : spec.Label.Length > 1 ? 17.5 : 20.5;
                // The bevel takes the top of the face, so nudge down to centre on what is left.
                // A raised power makes the line taller, which would push the base below the line
                // the plain legends stand on, so those are lifted back onto it. The exchange key's
                // lowercase letters and the y's tail sit low, so it is raised to centre the whole.
                var down = spec.Key switch
                {
                    CalcKey.Swap => -1.2,
                    CalcKey.Ex or CalcKey.Tenx or CalcKey.Yx => 0.3,
                    _ => 1.3,
                };
                new Legend(spec.Label, size, LegendWeight.Medium, spec.Label.Length > 1 ? 0.5 : 0).DrawCentered(
                    context, new Point(center.X + (spec.Key == CalcKey.Swap ? 0.25 : 0), center.Y + down), brush,
                    pixelsPerDip);
                break;
            }
        }
    }
}

/// <summary>Corner badge: an "sn" roundel on a silver panel above the model number. Pressing it turns the calculator over.</summary>
internal sealed class BadgeView : FrameworkElement
{
    public static readonly Size Size = new(66, 67);

    private static readonly Brush PanelBrush = Paint.Diagonal(
        Paint.Metal(0.60), Paint.Metal(0.90), Paint.Metal(0.72), Paint.Metal(0.86));
    private static readonly Brush Lettering = Paint.Vertical(Paint.White(0.98), Paint.White(0.70));
    private static readonly Brush Dark = Paint.Solid(Paint.White(0.07));

    public event Action? Clicked;

    public BadgeView()
    {
        Width = Size.Width;
        Height = Size.Height;
        ToolTip = "Turn the calculator over";
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        CaptureMouse();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!IsMouseCaptured) return;
        ReleaseMouseCapture();
        if (new Rect(RenderSize).Contains(e.GetPosition(this))) Clicked?.Invoke();
    }

    protected override void OnRender(DrawingContext context)
    {
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var bounds = new Rect(Size);
        context.DrawRoundedRectangle(Paint.Solid(Paint.Black(0.3)), null, new Rect(0, 1, bounds.Width, bounds.Height), 7, 7);
        context.DrawRoundedRectangle(Paint.Solid(Paint.White(0.05)), null, bounds, 7, 7);
        Paint.Border(context, Paint.Solid(Paint.White(0.35)), 0.5, bounds, 7);

        var roundel = new Rect(4, 4, bounds.Width - 8, 34);
        context.DrawRoundedRectangle(PanelBrush, null, roundel, 4, 4);
        var middle = new Point(roundel.X + roundel.Width / 2, roundel.Y + roundel.Height / 2);
        context.DrawEllipse(Dark, null, middle, 15, 15);
        // Helvetica Neue's italic is narrower than its stand-in's.
        var sn = new Span("sn", Face.NeueBoldItalic, 21);
        context.PushTransform(new ScaleTransform(0.93, 1, middle.X, middle.Y));
        sn.Draw(
            context, middle.X - sn.Width / 2, middle.Y - 1.5 - (sn.Ascent + sn.Descent) / 2 + sn.Ascent, Lettering,
            pixelsPerDip);
        context.Pop();

        var model = new Rect(4, 41, bounds.Width - 8, 22);
        context.DrawRoundedRectangle(PanelBrush, null, model, 4, 4);
        // The model number is set wide.
        const double widen = 1.10;
        var number = new Span("15C", Face.Black, 17.5);
        var center = new Point(model.X + model.Width / 2, model.Y + model.Height / 2);
        context.PushTransform(new ScaleTransform(widen, 1, center.X, center.Y));
        number.Draw(context, center.X - number.Width / 2, center.Y + 5.75, Dark, pixelsPerDip);
        context.Pop();
    }
}
