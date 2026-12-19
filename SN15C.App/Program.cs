// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SN15C.Engine;
using Velopack;

namespace SN15C.App;

internal static class Program
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);

    private const int Restore = 9;

    [STAThread]
    private static int Main(string[] arguments)
    {
        // The installer and its updater start the app with orders of their own, when it is
        // installed, updated or removed. This carries them out, and must come first.
        VelopackApp.Build().Run();

        // SN15C --render <folder> [keys...] draws both faces and the self-test display to PNG files, after pressing
        // the keys named, and exits. Used for screenshots.
        if (arguments.Length >= 2 && arguments[0] == "--render") return Render(arguments[1], arguments[2..]);

        // One calculator, with one memory: a second launch brings the first to the front.
        using var single = new Mutex(true, @"Local\SN15C.GigaRip", out var first);
        if (!first)
        {
            var mine = Environment.ProcessId;
            var running = Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName)
                .FirstOrDefault(process => process.Id != mine && process.MainWindowHandle != IntPtr.Zero);
            if (running != null)
            {
                ShowWindow(running.MainWindowHandle, Restore);
                SetForegroundWindow(running.MainWindowHandle);
            }
            return 0;
        }

        var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var settings = Storage.LoadSettings();
        KeySound.IsEnabled = settings.KeyClick;
        var model = new CalculatorModel(Storage.LoadState(), Storage.SaveState);
        var updater = new Updater();
        var result = application.Run(new MainWindow(model, settings, Storage.SaveSettings, updater));
        updater.ApplyOnExit();
        return result;
    }

    private static int Render(string folder, string[] keys)
    {
        var calculator = new Calculator();
        foreach (var name in keys)
        {
            if (KeyExtensions.Parse(name) is not { } key) return 2;
            calculator.Press(key);
        }
        var front = new FrontView();
        front.Lcd.Lcd = calculator.Display;
        Directory.CreateDirectory(folder);
        Save(front, Path.Combine(folder, "front.png"));
        Save(new BackView(), Path.Combine(folder, "back.png"));

        // ON ×: every segment and annunciator on the glass.
        var tested = new FrontView();
        tested.Lcd.Lcd = new Calculator { SelfTest = true }.Display;
        Save(tested, Path.Combine(folder, "self-test.png"));
        return 0;
    }

    private static void Save(FrameworkElement face, string path)
    {
        const double scale = 2;
        var size = new Size(Metrics.CaseWidth, Metrics.CaseHeight);
        face.Measure(size);
        face.Arrange(new Rect(size));
        face.UpdateLayout();
        var bitmap = new RenderTargetBitmap(
            (int)(size.Width * scale), (int)(size.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(face);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
