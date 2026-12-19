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
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Xunit;
using CalcKey = SN15C.Engine.Key;
using WpfKey = System.Windows.Input.Key;

namespace SN15C.App.Tests;

/// <summary>One thread that owns every window the tests open, as an app's main thread does.</summary>
public sealed class WindowThread : IDisposable
{
    private readonly Dispatcher dispatcher;

    public WindowThread()
    {
        using var ready = new ManualResetEventSlim();
        Dispatcher? made = null;
        var thread = new Thread(() =>
        {
            // The application object is what teaches WPF to find the app's own resources.
            _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            made = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        ready.Wait();
        dispatcher = made!;
    }

    public void Run(Action body)
    {
        ExceptionDispatchInfo? failure = null;
        dispatcher.Invoke(() =>
        {
            try
            {
                body();
            }
            catch (Exception caught)
            {
                failure = ExceptionDispatchInfo.Capture(caught);
            }
        });
        failure?.Throw();
    }

    public void Dispose() => dispatcher.InvokeShutdown();
}

/// <summary>The window's handling of the pointer, the PC keyboard and turning over.</summary>
public class WindowTests : IClassFixture<WindowThread>
{
    private readonly WindowThread thread;

    public WindowTests(WindowThread thread) => this.thread = thread;

    /// <summary>A calculator window shown where nobody sees it, with nothing saved anywhere.</summary>
    private sealed class Bench : IDisposable
    {
        public readonly CalculatorModel Model = new(null, _ => { });
        public readonly MainWindow Window;
        public readonly List<Settings> Saved = [];

        public Bench()
        {
            Window = new MainWindow(Model, new Settings(), Saved.Add)
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -20000,
                Top = -20000,
                ShowInTaskbar = false,
                ShowActivated = false,
            };
            Window.Show();
            Wait(50);
        }

        public string Display => Window.Front.Lcd.Lcd.Text;

        public void Dispose() => Window.Close();

        /// <summary>Lets the window's own work go on for a while.</summary>
        public static void Wait(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            timer.Tick += (_, _) => frame.Continue = false;
            timer.Start();
            Dispatcher.PushFrame(frame);
            timer.Stop();
        }

        public void PointerDown(CalcKey key) => Window.Front.Keys[key].RaiseEvent(
            new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
            {
                RoutedEvent = UIElement.MouseLeftButtonDownEvent,
            });

        public void PointerUp(CalcKey key) => Window.Front.Keys[key].RaiseEvent(
            new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
            {
                RoutedEvent = UIElement.MouseLeftButtonUpEvent,
            });

        public void Click(params CalcKey[] keys)
        {
            foreach (var key in keys)
            {
                PointerDown(key);
                PointerUp(key);
            }
        }

        private KeyEventArgs KeyEvent(WpfKey key, RoutedEvent routed) =>
            new(Keyboard.PrimaryDevice, PresentationSource.FromVisual(Window)!, 0, key) { RoutedEvent = routed };

        /// <summary>A key of the PC keyboard goes down, typing <paramref name="text"/> if it types anything.</summary>
        public void KeyDown(WpfKey key, string? text = null)
        {
            var down = KeyEvent(key, Keyboard.PreviewKeyDownEvent);
            Window.RaiseEvent(down);
            if (text == null || down.Handled) return;
            Window.RaiseEvent(
                new TextCompositionEventArgs(
                    Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, Window, text))
                {
                    RoutedEvent = TextCompositionManager.PreviewTextInputEvent,
                });
        }

        public void KeyUp(WpfKey key) => Window.RaiseEvent(KeyEvent(key, Keyboard.PreviewKeyUpEvent));

        public void Type(WpfKey key, string? text = null)
        {
            KeyDown(key, text);
            KeyUp(key);
        }
    }

    [Fact]
    public void ClickingKeysWorksTheCalculator()
    {
        thread.Run(() =>
        {
            using var bench = new Bench();
            Assert.Equal("0.0000", bench.Display);
            bench.Click(CalcKey.D7, CalcKey.Enter, CalcKey.D8, CalcKey.Multiply);
            Assert.Equal("56.0000", bench.Display);
        });
    }

    [Fact]
    public void AKeyHeldUnderThePointerShowsWhatItShowsOnlyWhileHeld()
    {
        thread.Run(() =>
        {
            using var bench = new Bench();
            bench.Click(CalcKey.D7, CalcKey.Enter, CalcKey.ShiftF);
            // f PREFIX shows all ten digits for as long as the key is down.
            bench.PointerDown(CalcKey.Bsp);
            Assert.True(bench.Window.Front.Keys[CalcKey.Bsp].IsDown);
            Assert.Equal("7000000000", bench.Display);
            bench.PointerUp(CalcKey.Bsp);
            Assert.False(bench.Window.Front.Keys[CalcKey.Bsp].IsDown);
            Assert.Equal("7.0000", bench.Display);
        });
    }

    [Fact]
    public void ThePcKeyboardWorksTheCalculator()
    {
        thread.Run(() =>
        {
            using var bench = new Bench();
            bench.Type(WpfKey.D1, "1");
            bench.Type(WpfKey.D2, "2");
            bench.Type(WpfKey.OemPeriod, ".");
            bench.Type(WpfKey.D5, "5");
            Assert.Equal("12.5", bench.Display);
            bench.Type(WpfKey.Return);
            bench.Type(WpfKey.NumPad2, "2");
            // The same key gives a different character with Shift, and it is the character that counts.
            bench.Type(WpfKey.D8, "*");
            Assert.Equal("25.0000", bench.Display);
            bench.Type(WpfKey.N, "N");
            Assert.Equal("-25.0000", bench.Display);
            bench.Type(WpfKey.Back);
            Assert.Equal("0.0000", bench.Display);
            // A key that means nothing to the calculator does nothing.
            bench.Type(WpfKey.Q, "q");
            Assert.Equal("0.0000", bench.Display);
        });
    }

    [Fact]
    public void AKeyHeldOnThePcKeyboardStaysDownUntilItIsLetGo()
    {
        thread.Run(() =>
        {
            using var bench = new Bench();
            bench.Type(WpfKey.D7, "7");
            bench.Type(WpfKey.Return);
            bench.Type(WpfKey.F, "f");
            bench.KeyDown(WpfKey.Back);
            Assert.Equal("7000000000", bench.Display);
            // Letting go of some other key changes nothing.
            bench.KeyUp(WpfKey.A);
            Assert.Equal("7000000000", bench.Display);
            bench.KeyUp(WpfKey.Back);
            Assert.Equal("7.0000", bench.Display);
        });
    }

    [Fact]
    public void TheCalculatorTurnsOverAndBack()
    {
        thread.Run(() =>
        {
            using var bench = new Bench();
            bench.Window.Flip();
            Bench.Wait(900);
            Assert.True(bench.Window.ShowingBack);
            // Face down, its keys can't be reached from the keyboard.
            bench.Type(WpfKey.D7, "7");
            Assert.Equal("0.0000", bench.Display);
            bench.Window.Flip();
            Bench.Wait(900);
            Assert.False(bench.Window.ShowingBack);
            bench.Type(WpfKey.D7, "7");
            Assert.Equal("7", bench.Display);
        });
    }

    [Fact]
    public void AProgramRunsAndLeavesItsAnswer()
    {
        thread.Run(() =>
        {
            using var bench = new Bench();
            // g P/R, f LBL A, 2 ×, g RTN, then g P/R: a program that doubles, run with f A.
            bench.Click(CalcKey.ShiftG, CalcKey.Rs, CalcKey.ShiftF, CalcKey.Sst, CalcKey.Sqrt);
            bench.Click(CalcKey.D2, CalcKey.Multiply, CalcKey.ShiftG, CalcKey.Gsb, CalcKey.ShiftG, CalcKey.Rs);
            bench.Click(CalcKey.D2, CalcKey.D1, CalcKey.ShiftF, CalcKey.Sqrt);
            Bench.Wait(300);
            Assert.False(bench.Model.Calculator.Running);
            Assert.Equal("42.0000", bench.Display);
        });
    }

    [Fact]
    public void ClosingKeepsTheSettings()
    {
        thread.Run(() =>
        {
            var bench = new Bench();
            bench.Dispose();
            Assert.Single(bench.Saved);
        });
    }
}
