// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN15C.Engine.Tests;

/// <summary>Continuous memory: what is kept between launches.</summary>
public class StoreTests
{
    private static Calculator Relaunch(Machine machine) =>
        CalculatorStore.Load(CalculatorStore.Save(machine.Calculator)) ?? new Calculator();

    private static string State(Calculator calculator) => CalculatorStore.Save(calculator);

    [Fact]
    public void NothingSavedIsNoCalculator()
    {
        Assert.Null(CalculatorStore.Load(null));
        Assert.Null(CalculatorStore.Load(""));
    }

    [Fact]
    public void EverythingIsKeptBetweenLaunches()
    {
        var first = new Machine();
        // A stack, LAST X, a register, the index register, a flag, the format, the
        // angle mode, User mode, a statistic, a matrix, Complex mode and a program.
        // Keys are named by their faces: g R/S is P/R, f SST is LBL, g GSB is RTN, f 8 is
        // SCI, g 8 is RAD, f RCL is USER, STO TAN is STO I, g 4 is SF, f SIN is DIM and
        // f TAN is I.
        first.Press("g R/S f SST A 2 * g GSB g R/S");
        first.Press("f 8 3 g 8 f RCL 7 STO 1 9 STO TAN g 4 1");
        first.Press("2 ENTER 2 f SIN A 4 STO A");
        first.Press("1 ENTER 2 S+ 3 ENTER 4 f TAN 6 ENTER 5 +");

        var second = Relaunch(first);
        Assert.Equal(State(first.Calculator), State(second));
        Assert.Equal(first.Calculator.Display, second.Display);
        Assert.Equal(4, second.Program.Count);
        Assert.Equal(Value.OfNumber(DecimalFloat.FromInt(7)), second.Registers[1]);
        Assert.Equal(Value.OfNumber(DecimalFloat.FromInt(9)), second.IndexRegister);
        Assert.True(second.Flags[1]);
        Assert.Equal(DecimalFloat.Format.Sci, second.Format);
        Assert.Equal(3, second.Places);
        Assert.Equal(Firmware.AngleMode.Radians, second.TrigMode);
        Assert.True(second.UserMode);
        Assert.Equal(2, second.Matrices[0].Rows);
        Assert.Equal(2, second.Matrices[0].Columns);
        Assert.True(second.ComplexMode);
        // The program still runs. User mode goes off, then g 5 8 leaves Complex mode.
        var machine = new Machine { Calculator = second };
        machine.Press("f RCL g 5 8 8 f A");
        Assert.Equal(Value.OfNumber(DecimalFloat.FromInt(16)), machine.Calculator.X);
    }

    [Fact]
    public void MatrixDescriptorsAndSearchesUnderWayAreKept()
    {
        var first = new Machine();
        // A descriptor in X and in a register, an LU decomposition in the result matrix,
        // and an integration stopped part-way with R/S.
        first.Press("2 ENTER f SIN A f CHS 1 4 STO A f EEX B RCL CHS A f CHS 9 RCL CHS B STO 5");
        first.Press("g R/S f SST E 1/x g GSB g R/S 1 ENTER 2");
        first.Calculator.Press(Key.ShiftF);
        first.Calculator.Press(Key.Multiply);
        first.Calculator.Press(Key.Inv);
        Assert.Null(first.Calculator.Error);
        Assert.Equal(DecimalFloat.FromInt(4), first.Calculator.Matrices[0][1, 1]);
        Assert.True(first.Calculator.Running);
        for (var line = 0; line < 3; line++) first.Calculator.Step();
        Assert.NotNull(first.Calculator.Integrate);

        var saved = CalculatorStore.Save(first.Calculator);
        var second = CalculatorStore.Load(saved);
        Assert.NotNull(second);
        Assert.Equal(Value.OfMatrix(1), second.Registers[5]);
        Assert.True(second.Matrices[1].IsLU);
        Assert.NotNull(second.Integrate);
        Assert.False(second.Running);
        // But for running, which a calculator never wakes up doing, nothing has changed.
        first.Calculator.Running = false;
        Assert.Equal(State(first.Calculator), State(second));
        // The integration carries on from where it was, to the same answer.
        var machine = new Machine { Calculator = second };
        machine.Press("R/S");
        first.Calculator.Running = true;
        first.Finish();
        Assert.Null(machine.Calculator.Integrate);
        Assert.Equal(first.Calculator.X, machine.Calculator.X);
        Assert.Equal(first.Calculator.Y, machine.Calculator.Y);
    }

    [Fact]
    public void ItWakesInRunModeWithNothingRunning()
    {
        var first = new Machine();
        first.Press("g R/S f SST B 1 +");
        Assert.True(first.Calculator.ProgramMode);

        var second = Relaunch(first);
        Assert.False(second.ProgramMode);
        Assert.False(second.Running);
        Assert.Equal(first.Calculator.Program, second.Program);
    }

    [Fact]
    public void APrefixHalfKeyedIsForgotten()
    {
        var first = new Machine();
        first.Press("5 STO");

        // The next key is another digit of the number being keyed, not the register to
        // store it in.
        var second = new Machine { Calculator = Relaunch(first) };
        second.Press("3");
        Assert.Equal(Value.OfNumber(DecimalFloat.FromInt(53)), second.Calculator.X);
        Assert.Equal(Value.Zero, second.Calculator.Registers[3]);
    }

    [Fact]
    public void SavedStateThatCannotBeReadIsNoCalculator()
    {
        Assert.Null(CalculatorStore.Load("not a calculator"));
        Assert.Null(CalculatorStore.Load("{\"Registers\":[]}"));
        Assert.Null(CalculatorStore.Load("{\"X\":\"12e400\"}"));
    }

    [Fact]
    public void OffIsKeptToo()
    {
        var first = new Machine();
        first.Press("4 ENTER ON");
        Assert.False(first.Calculator.IsOn);

        var second = new Machine { Calculator = Relaunch(first) };
        Assert.False(second.Calculator.IsOn);
        second.Press("ON");
        Assert.True(second.Calculator.IsOn);
        Assert.Equal(Value.OfNumber(DecimalFloat.FromInt(4)), second.Calculator.X);
    }

    [Fact]
    public void AMemoryFullOfProgramIsKept()
    {
        var first = new Machine();
        // Two-byte lines until the pool has no register left for another.
        first.Press("g R/S");
        for (var line = 0; line < 200; line++) first.Press("STO + 1");
        Assert.Equal(4, first.Calculator.Error);
        first.Press("bsp g R/S 1.5 EEX 20 CHS STO 5");
        Assert.Equal(0, first.Calculator.UncommittedRegisters);

        var second = Relaunch(first);
        Assert.Equal(first.Calculator.Program, second.Program);
        Assert.Equal(first.Calculator.Registers, second.Registers);
        Assert.Equal(first.Calculator.X, second.X);
    }
}
