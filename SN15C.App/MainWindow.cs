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
using System.Diagnostics;
using System.Linq;
using System.Media;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using CalcKey = SN15C.Engine.Key;
using WpfKey = System.Windows.Input.Key;

namespace SN15C.App;

/// <summary>
/// The calculator on the desktop: a window with no frame, in the shape of the case.
/// The case is the drag handle, and the window's controls are in a right-click menu.
/// </summary>
internal sealed class MainWindow : Window
{
    /// <summary>Clear room around the case for its shadow, and for the near edge as it turns over.</summary>
    private const double Surround = 44;
    private const double FlipDuration = 0.55;
    /// <summary>How far away the eye is as the calculator turns: four times its width.</summary>
    private const double EyeDistance = Metrics.CaseWidth / 0.25;

    private static readonly KeySpline EaseInOut = MakeEase();

    private static KeySpline MakeEase()
    {
        var spline = new KeySpline(0.42, 0, 0.58, 1);
        spline.Freeze();
        return spline;
    }

    private readonly CalculatorModel model;
    private readonly Settings settings;
    private readonly Action<Settings> saveSettings;
    private readonly Updater? updater;
    private MenuItem? updateItem;
    private readonly FrontView front = new();
    private readonly BackView back = new();
    private readonly Grid frontHolder = new();
    private readonly Grid backHolder = new();
    private readonly Rectangle shadow;
    private readonly ScaleTransform shadowScale = new();

    // The turn is drawn in three dimensions from pictures of the two faces.
    private readonly Viewport3D viewport = new() { Visibility = Visibility.Collapsed, IsHitTestVisible = false };
    private readonly ImageBrush frontPicture = new();
    private readonly ImageBrush backPicture = new();
    private readonly AxisAngleRotation3D turn = new(new Vector3D(0, 1, 0), 0);
    private readonly ScaleTransform3D shrink = new();
    private readonly Stopwatch flipClock = new();

    /// <summary>True while the calculator is turned over to show its back.</summary>
    private bool showingBack;
    private bool flipping;

    /// <summary>The keys of the PC keyboard that are down, with the calculator key each one pressed.</summary>
    private readonly Dictionary<WpfKey, CalcKey> held = [];
    /// <summary>A key that has gone down and whose character is still to come.</summary>
    private WpfKey? pending;

    internal FrontView Front => front;
    internal bool ShowingBack => showingBack;

    /// <param name="saveSettings">Keeps the settings between launches.</param>
    /// <param name="updater">Looks for newer versions; left out, the window never asks.</param>
    public MainWindow(
        CalculatorModel model, Settings settings, Action<Settings> saveSettings, Updater? updater = null)
    {
        this.model = model;
        this.settings = settings;
        this.saveSettings = saveSettings;
        this.updater = updater;

        Title = "SN-15C";
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/SN15C;component/Assets/SN15C.ico"));
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.CanMinimize;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        Focusable = true;
        PlaceOnScreen();

        // A frameless transparent window gets no shadow from Windows, so it is drawn here.
        shadow = new Rectangle
        {
            Width = Metrics.CaseWidth,
            Height = Metrics.CaseHeight,
            RadiusX = Metrics.CaseRadius,
            RadiusY = Metrics.CaseRadius,
            Fill = Brushes.Black,
            Opacity = 0.5,
            IsHitTestVisible = false,
            Effect = new BlurEffect { Radius = 30, KernelType = KernelType.Gaussian },
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new TransformGroup { Children = { shadowScale, new TranslateTransform(0, 10) } },
        };

        frontHolder.Children.Add(front);
        backHolder.Children.Add(back);
        backHolder.Opacity = 0;
        backHolder.IsHitTestVisible = false;
        BuildViewport();

        var root = new Grid { Width = Metrics.CaseWidth + 2 * Surround, Height = Metrics.CaseHeight + 2 * Surround };
        foreach (var layer in new UIElement[] { shadow, frontHolder, backHolder })
        {
            if (layer is FrameworkElement element)
            {
                element.HorizontalAlignment = HorizontalAlignment.Center;
                element.VerticalAlignment = VerticalAlignment.Center;
            }
            root.Children.Add(layer);
        }
        root.Children.Add(viewport);
        Content = root;
        ContextMenu = BuildMenu();

        front.Lcd.Lcd = model.Lcd;
        front.Badge.Clicked += Flip;
        front.KeyPressed += key =>
        {
            // Click as the key goes down, not when it is released.
            KeySound.Play();
            model.KeyDown(key);
        };
        front.KeyReleased += model.KeyUp;
        model.Changed += () => front.Lcd.Lcd = model.Lcd;
        model.Refused += SystemSounds.Beep.Play;
        model.KeyHeldForOn = KeyHeldForOn;

        Loaded += (_, _) =>
        {
            Keyboard.Focus(this);
            model.Resume();
        };
        Deactivated += (_, _) => ReleaseKeys();
        Closing += (_, _) =>
        {
            ReleaseKeys();
            if (WindowState == WindowState.Normal)
            {
                settings.Left = Left;
                settings.Top = Top;
            }
            saveSettings(settings);
        };
    }

    /// <summary>Back where it was last time, if that is still on a screen. Otherwise in the middle.</summary>
    private void PlaceOnScreen()
    {
        var screens = new Rect(
            SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        if (settings.Left is { } left && settings.Top is { } top
            && screens.IntersectsWith(new Rect(left + Surround, top + Surround, Metrics.CaseWidth, 60)))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
    }

    // ---- Menu ----

    /// <summary>With no title bar, the window controls live in a right-click menu on the case.</summary>
    private ContextMenu BuildMenu()
    {
        var about = new MenuItem { Header = "About SN-15C" };
        about.Click += (_, _) => ShowAbout();
        var minimize = new MenuItem { Header = "Minimize" };
        minimize.Click += (_, _) => WindowState = WindowState.Minimized;
        var keyClick = new MenuItem { Header = "Key Click", IsCheckable = true, IsChecked = settings.KeyClick };
        keyClick.Click += (_, _) =>
        {
            settings.KeyClick = keyClick.IsChecked;
            KeySound.IsEnabled = keyClick.IsChecked;
            saveSettings(settings);
        };
        var quit = new MenuItem { Header = "Quit SN-15C", InputGestureText = "Ctrl+W" };
        quit.Click += (_, _) => Close();
        var menu = new ContextMenu { Items = { about, minimize, new Separator(), keyClick, new Separator(), quit } };
        if (updater is { IsAvailable: true })
        {
            updateItem = new MenuItem();
            updateItem.Click += async (_, _) => await CheckForUpdates();
            menu.Items.Insert(1, updateItem);
            updater.BecameReady += NameUpdateItem;
            NameUpdateItem();
            Loaded += async (_, _) => await WatchForUpdates();
        }
        return menu;
    }

    // ---- Updates ----

    private void NameUpdateItem()
    {
        if (updateItem == null || updater == null) return;
        updateItem.Header = updater.ReadyVersion is { } version
            ? $"Restart to Update to {version}"
            : "Check for Updates…";
    }

    /// <summary>
    /// Looks quietly soon after launch and once a day after that. A version found is
    /// downloaded and goes in when the calculator is next closed; nothing interrupts.
    /// </summary>
    private async Task WatchForUpdates()
    {
        await Task.Delay(TimeSpan.FromSeconds(5));
        while (updater is { ReadyVersion: null })
        {
            await updater.Check();
            await Task.Delay(TimeSpan.FromDays(1));
        }
    }

    /// <summary>The menu command: looks now and says what it found.</summary>
    private async Task CheckForUpdates()
    {
        if (updater == null || updateItem == null) return;
        updateItem.IsEnabled = false;
        var outcome = await updater.Check();
        updateItem.IsEnabled = true;
        var current = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);
        switch (outcome)
        {
            case UpdateOutcome.Current:
                MessageBox.Show(
                    this, $"SN-15C {current} is the newest version.", "SN-15C",
                    MessageBoxButton.OK, MessageBoxImage.None);
                break;
            case UpdateOutcome.Failed:
                MessageBox.Show(
                    this, $"SN-15C couldn't check for updates.\n\n{updater.Failure}", "SN-15C",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                break;
            case UpdateOutcome.Ready:
                var notes = updater.ReadyNotes;
                var answer = MessageBox.Show(
                    this,
                    $"SN-15C {updater.ReadyVersion} is ready to install. You have {current}.\n\n"
                    + (notes.Length > 0 ? notes + "\n\n" : "")
                    + "Restart SN-15C now? Otherwise it is installed when you quit.",
                    "SN-15C", MessageBoxButton.YesNo, MessageBoxImage.None);
                if (answer == MessageBoxResult.Yes)
                {
                    // Closing the usual way keeps the settings; the swap happens once the app has gone.
                    updater.RestartAfterwards = true;
                    Close();
                }
                break;
        }
    }

    private void ShowAbout()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        MessageBox.Show(
            this,
            $"SN-15C\nVersion {version?.ToString(3)}\n\nAn HP-15C scientific calculator.\n\nCopyright © 2026 GigaRip LLC",
            "About SN-15C", MessageBoxButton.OK, MessageBoxImage.None);
    }

    // ---- Pointer ----

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (flipping || e.ButtonState != MouseButtonState.Pressed) return;
        // The case itself is the drag handle. Keys and the badge take their own clicks.
        var (left, top) = (Left, Top);
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            return;
        }
        // A click on the back that didn't move the window turns the calculator face up again.
        if (showingBack && Left == left && Top == top) Flip();
    }

    // ---- Keyboard ----

    /// <summary>The calculator key for a character typed on the PC keyboard.</summary>
    internal static CalcKey? Shortcut(string characters) => characters.ToLowerInvariant() switch
    {
        "0" => CalcKey.D0,
        "1" => CalcKey.D1,
        "2" => CalcKey.D2,
        "3" => CalcKey.D3,
        "4" => CalcKey.D4,
        "5" => CalcKey.D5,
        "6" => CalcKey.D6,
        "7" => CalcKey.D7,
        "8" => CalcKey.D8,
        "9" => CalcKey.D9,
        "+" => CalcKey.Add,
        "-" => CalcKey.Subtract,
        "*" => CalcKey.Multiply,
        "/" => CalcKey.Divide,
        "." => CalcKey.Dot,
        "e" => CalcKey.Eex,
        "f" => CalcKey.ShiftF,
        "g" => CalcKey.ShiftG,
        "s" => CalcKey.Sto,
        "r" => CalcKey.Rcl,
        "n" => CalcKey.Chs,
        _ => null,
    };

    // Down and up are reported separately so a key can be held; the system's own key
    // repeat is left out. A key that types a character is known by that character, which
    // arrives just after the key goes down.
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        var key = e.Key == WpfKey.System ? e.SystemKey : e.Key;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            // There is no window to close separately from the app, so Ctrl-W quits.
            if (key == WpfKey.W && !e.IsRepeat)
            {
                e.Handled = true;
                Close();
            }
            return;
        }
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) || showingBack || flipping) return;
        if (e.IsRepeat)
        {
            e.Handled = held.ContainsKey(key);
            return;
        }
        CalcKey? named = key switch
        {
            WpfKey.Return => CalcKey.Enter,
            WpfKey.Back or WpfKey.Delete => CalcKey.Bsp,
            WpfKey.Space => CalcKey.Rs,
            _ => null,
        };
        if (named is { } calculatorKey)
        {
            pending = null;
            e.Handled = true;
            PressFromKeyboard(key, calculatorKey);
        }
        else
        {
            pending = key;
        }
    }

    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        base.OnPreviewTextInput(e);
        if (pending is not { } key) return;
        pending = null;
        if (showingBack || flipping || Shortcut(e.Text) is not { } calculatorKey) return;
        e.Handled = true;
        PressFromKeyboard(key, calculatorKey);
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        var key = e.Key == WpfKey.System ? e.SystemKey : e.Key;
        if (pending == key) pending = null;
        if (!held.Remove(key, out var calculatorKey)) return;
        e.Handled = true;
        ReleaseFromKeyboard(calculatorKey);
    }

    private void PressFromKeyboard(WpfKey key, CalcKey calculatorKey)
    {
        held[key] = calculatorKey;
        if (model.PassOver(calculatorKey, released: false)) return;
        KeySound.Play();
        model.KeyDown(calculatorKey);
    }

    private void ReleaseFromKeyboard(CalcKey calculatorKey)
    {
        if (model.PassOver(calculatorKey, released: true)) return;
        model.KeyUp();
    }

    /// <summary>Lets go of every key held on the PC keyboard, as when the window loses the keyboard.</summary>
    private void ReleaseKeys()
    {
        pending = null;
        foreach (var calculatorKey in held.Values.ToList()) ReleaseFromKeyboard(calculatorKey);
        held.Clear();
    }

    /// <summary>The key ON would use that is down on the PC keyboard now, on the main keyboard or the keypad.</summary>
    private static CalcKey? KeyHeldForOn()
    {
        if (Keyboard.IsKeyDown(WpfKey.OemPeriod) || Keyboard.IsKeyDown(WpfKey.Decimal)) return CalcKey.Dot;
        if (Keyboard.IsKeyDown(WpfKey.OemMinus) || Keyboard.IsKeyDown(WpfKey.Subtract)) return CalcKey.Subtract;
        if (Keyboard.IsKeyDown(WpfKey.Multiply)) return CalcKey.Multiply;
        // On the main keyboard * is Shift with 8.
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && Keyboard.IsKeyDown(WpfKey.D8)) return CalcKey.Multiply;
        return null;
    }

    // ---- Turning over ----

    private void BuildViewport()
    {
        const double halfWidth = Metrics.CaseWidth / 2, halfHeight = Metrics.CaseHeight / 2;
        Point3DCollection corners =
        [
            new(-halfWidth, halfHeight, 0), new(halfWidth, halfHeight, 0),
            new(halfWidth, -halfHeight, 0), new(-halfWidth, -halfHeight, 0),
        ];
        // The back is the same sheet seen from behind, its picture laid on the other way round.
        var faceUp = new MeshGeometry3D
        {
            Positions = corners,
            TextureCoordinates = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)],
            TriangleIndices = [0, 3, 2, 0, 2, 1],
        };
        var faceDown = new MeshGeometry3D
        {
            Positions = corners,
            TextureCoordinates = [new(1, 0), new(0, 0), new(0, 1), new(1, 1)],
            TriangleIndices = [0, 2, 3, 0, 1, 2],
        };
        var sheet = new Model3DGroup
        {
            Children =
            {
                new AmbientLight(Colors.White),
                new GeometryModel3D(faceUp, new DiffuseMaterial(frontPicture)),
                new GeometryModel3D(faceDown, new DiffuseMaterial(backPicture)),
            },
            // Shrink slightly mid-turn so the near edge stays inside the window.
            Transform = new Transform3DGroup { Children = { new RotateTransform3D(turn), shrink } },
        };
        viewport.Children.Add(new ModelVisual3D { Content = sheet });
        // Placed so that the sheet, lying flat, covers exactly the points the case does.
        var width = Metrics.CaseWidth + 2 * Surround;
        viewport.Camera = new PerspectiveCamera
        {
            Position = new Point3D(0, 0, EyeDistance),
            LookDirection = new Vector3D(0, 0, -1),
            UpDirection = new Vector3D(0, 1, 0),
            FieldOfView = 2 * Math.Atan(width / 2 / EyeDistance) * 180 / Math.PI,
            NearPlaneDistance = EyeDistance / 4,
            FarPlaneDistance = EyeDistance * 2,
        };
    }

    private ImageSource Picture(FrameworkElement face)
    {
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(Metrics.CaseWidth * scale), (int)Math.Ceiling(Metrics.CaseHeight * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(face);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>Turns the calculator over, or face up again.</summary>
    internal void Flip()
    {
        if (flipping) return;
        flipping = true;
        ReleaseKeys();
        frontPicture.ImageSource = Picture(front);
        backPicture.ImageSource = Picture(back);
        SetTurn(showingBack ? 180 : 0);
        viewport.Visibility = Visibility.Visible;
        frontHolder.Opacity = 0;
        backHolder.Opacity = 0;
        frontHolder.IsHitTestVisible = false;
        backHolder.IsHitTestVisible = false;
        flipClock.Restart();
        CompositionTarget.Rendering += OnFlipFrame;
    }

    private void OnFlipFrame(object? sender, EventArgs e)
    {
        var progress = Math.Min(1, flipClock.Elapsed.TotalSeconds / FlipDuration);
        var eased = EaseInOut.GetSplineProgress(progress);
        SetTurn(showingBack ? 180 - 180 * eased : 180 * eased);
        if (progress < 1) return;

        CompositionTarget.Rendering -= OnFlipFrame;
        showingBack = !showingBack;
        frontHolder.Opacity = showingBack ? 0 : 1;
        backHolder.Opacity = showingBack ? 1 : 0;
        frontHolder.IsHitTestVisible = !showingBack;
        backHolder.IsHitTestVisible = showingBack;
        viewport.Visibility = Visibility.Collapsed;
        frontPicture.ImageSource = null;
        backPicture.ImageSource = null;
        flipping = false;
    }

    /// <summary>0 with the front showing, 180 with the back showing.</summary>
    private void SetTurn(double angle)
    {
        var radians = angle * Math.PI / 180;
        var scale = 1 - 0.22 * Math.Sin(radians);
        turn.Angle = angle;
        shrink.ScaleX = scale;
        shrink.ScaleY = scale;
        // The shadow follows the outline, narrowing as the calculator turns edge on.
        shadowScale.ScaleX = scale * Math.Max(0.03, Math.Abs(Math.Cos(radians)));
        shadowScale.ScaleY = scale;
    }
}
