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
using System.Threading;
using System.Threading.Tasks;
using SN15C.Engine;
using CalcKey = SN15C.Engine.Key;

namespace SN15C.App;

/// <summary>
/// Owns the calculator state, persists it (continuous memory), and handles what takes
/// time: keys being held, keys repeating, and programs running.
///
/// Everything here runs on the thread that made the model, which in the app is the
/// window's. The waits are awaited there, so nothing else touches the calculator.
/// </summary>
internal sealed class CalculatorModel
{
    private const double FlashInterval = 0.3;

    public Calculator Calculator { get; }

    /// <summary>Keeps the state between launches.</summary>
    private readonly Action<string> store;
    private CancellationTokenSource? repeating;
    private CancellationTokenSource? running;
    private CancellationTokenSource? blinking;
    /// <summary>False during the dark half of the "running" flash.</summary>
    private bool runningShown = true;
    /// <summary>False during the dark half of the blink that follows an overflow.</summary>
    private bool blinkShown = true;

    /// <summary>Something the display shows may have changed.</summary>
    public event Action? Changed;
    /// <summary>A key was pressed that did nothing.</summary>
    public event Action? Refused;

    /// <summary>
    /// The key of the PC keyboard that is down now and that ON would use, if any: <c>.</c>,
    /// <c>−</c> or <c>×</c>. The keyboard is asked directly because key presses may not
    /// arrive while the mouse button is held on a key.
    /// </summary>
    public Func<CalcKey?>? KeyHeldForOn { get; set; }

    /// <summary>What the display shows: the calculator's own LCD, with "running" blinking while a program runs.</summary>
    public Lcd Lcd
    {
        get
        {
            var lcd = Calculator.Display;
            var hidden = Calculator.Running
                ? Calculator.Error == null && !runningShown
                : Calculator.Blinking && !blinkShown;
            if (hidden) lcd.Cells = Lcd.BlankCells();
            return lcd;
        }
    }

    /// <summary>
    /// A model that starts from saved state, if there is any that can be read, and
    /// hands each new state to <paramref name="store"/>.
    /// </summary>
    public CalculatorModel(string? saved, Action<string> store)
    {
        this.store = store;
        Calculator = CalculatorStore.Load(saved) ?? new Calculator();
    }

    /// <summary>Picks up a display left blinking when the app last quit.</summary>
    public void Resume() => BlinkIfNeeded();

    /// <summary>
    /// The key that ON has used from the PC keyboard, <c>.</c> or <c>−</c>, from then until that
    /// key press has been seen, so that the same press doesn't also act on its own.
    /// </summary>
    public CalcKey? KeyTakenByOn { get; private set; }

    /// <summary>The key's own press, arriving after ON has used it. Returns true if this was it.</summary>
    public bool PassOver(CalcKey key, bool released)
    {
        if (KeyTakenByOn != key) return false;
        if (released) KeyTakenByOn = null;
        return true;
    }

    /// <summary>
    /// ON <c>.</c>, ON <c>×</c> and ON <c>−</c>: the calculator has just been switched on by an
    /// ON press that is still down, and the other key is down on the PC keyboard.
    /// </summary>
    private void TakeKeyForOn()
    {
        if (Calculator.WakingWithOn != true) return;
        if (KeyHeldForOn?.Invoke() is not { } key) return;
        Calculator.KeyDown(key);
        KeyTakenByOn = key;
    }

    /// <summary>A key goes down, under the pointer or on the PC keyboard.</summary>
    public void KeyDown(CalcKey key)
    {
        repeating?.Cancel();
        repeating = null;
        if (key != KeyTakenByOn) KeyTakenByOn = null;
        var wasBackStep = Calculator.EntryKeys.Count > 0 && Calculator.EntryKeys[^1] == CalcKey.ShiftG;
        if (!Calculator.KeyDown(key)) Refused?.Invoke();
        if (key == CalcKey.On) TakeKeyForOn();
        Save();
        RunProgramIfNeeded();  // stops the loop if this key halted a running program
        BlinkIfNeeded();
        Changed?.Invoke();

        // In Program mode SST and BST move on through memory for as long as they are held.
        if (Calculator.ProgramMode && key == CalcKey.Sst) Repeat(wasBackStep);
    }

    private async void Repeat(bool backStep)
    {
        var token = (repeating = new CancellationTokenSource()).Token;
        await Task.Delay(600);
        while (!token.IsCancellationRequested && Calculator.ProgramMode)
        {
            if (backStep) Calculator.Press(CalcKey.ShiftG);
            Calculator.Press(CalcKey.Sst);
            Changed?.Invoke();
            await Task.Delay(150);
        }
    }

    /// <summary>The key comes back up: held displays go away, and SST and R/S act.</summary>
    public void KeyUp()
    {
        repeating?.Cancel();
        repeating = null;
        TakeKeyForOn();
        Calculator.KeyUp();
        Save();
        RunProgramIfNeeded();
        BlinkIfNeeded();
        Changed?.Invoke();
    }

    /// <summary>Steps a running program in small batches so the display stays live and any key can stop it.</summary>
    private async void RunProgramIfNeeded()
    {
        running?.Cancel();
        running = null;
        if (!Calculator.Running) return;
        runningShown = true;
        var token = (running = new CancellationTokenSource()).Token;
        var started = Stopwatch.StartNew();
        while (Calculator.Running && !token.IsCancellationRequested)
        {
            var phase = (int)(started.Elapsed.TotalSeconds / FlashInterval);
            runningShown = phase % 2 == 0;
            for (var count = 0; count < 25 && Calculator.Running && !Calculator.Pausing; count++) Calculator.Step();
            if (Calculator.Pausing)
            {
                // PSE: show X for about a second.
                Calculator.Running = false;
                Changed?.Invoke();
                await Task.Delay(1000);
                if (token.IsCancellationRequested) return;
                Calculator.Pausing = false;
                Calculator.Running = true;
            }
            else
            {
                Changed?.Invoke();
                await Task.Delay(15);
            }
        }
        // A key that stopped the program has saved and redrawn already.
        if (token.IsCancellationRequested) return;
        Save();
        BlinkIfNeeded();
        Changed?.Invoke();
    }

    /// <summary>Blinks the display for as long as the calculator says it should.</summary>
    private async void BlinkIfNeeded()
    {
        if (!Calculator.Blinking)
        {
            blinking?.Cancel();
            blinking = null;
            blinkShown = true;
            return;
        }
        if (blinking != null) return;
        var token = (blinking = new CancellationTokenSource()).Token;
        while (!token.IsCancellationRequested && Calculator.Blinking)
        {
            await Task.Delay(TimeSpan.FromSeconds(FlashInterval));
            if (token.IsCancellationRequested) return;
            blinkShown = !blinkShown;
            Changed?.Invoke();
        }
    }

    private void Save() => store(CalculatorStore.Save(Calculator));
}
