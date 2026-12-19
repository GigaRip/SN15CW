// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN15C.Engine.Tests;

/// <summary>
/// Drives the calculator by key names, as the handbook's examples are written.
///
/// A key is named by what is printed on its face, and a shifted function by the shift
/// followed by that face, so <c>g sqrt</c> is x². A run of digits, such as <c>123.4</c>, is keyed
/// one key at a time. <c>Rdn</c> is R↓, <c>x&lt;&gt;y</c> the exchange key, <c>bsp</c> is ← and <c>S+</c> is Σ+.
/// The five keys with letters can be named by them: <c>f A</c>.
/// </summary>
public sealed class Machine
{
    public Calculator Calculator = new();

    private static readonly Dictionary<string, Key> Names = new()
    {
        ["0"] = Key.D0, ["1"] = Key.D1, ["2"] = Key.D2, ["3"] = Key.D3, ["4"] = Key.D4,
        ["5"] = Key.D5, ["6"] = Key.D6, ["7"] = Key.D7, ["8"] = Key.D8, ["9"] = Key.D9,
        ["."] = Key.Dot, ["ENTER"] = Key.Enter, ["+"] = Key.Add, ["-"] = Key.Subtract,
        ["*"] = Key.Multiply, ["/"] = Key.Divide, ["f"] = Key.ShiftF, ["g"] = Key.ShiftG,
        ["STO"] = Key.Sto, ["RCL"] = Key.Rcl, ["CHS"] = Key.Chs, ["EEX"] = Key.Eex,
        ["sqrt"] = Key.Sqrt, ["ex"] = Key.Ex, ["10x"] = Key.Tenx, ["yx"] = Key.Yx, ["1/x"] = Key.Inv,
        ["SST"] = Key.Sst, ["GTO"] = Key.Gto, ["SIN"] = Key.Sin, ["COS"] = Key.Cos, ["TAN"] = Key.Tan,
        ["R/S"] = Key.Rs, ["GSB"] = Key.Gsb, ["Rdn"] = Key.RollDown, ["x<>y"] = Key.Swap,
        ["bsp"] = Key.Bsp, ["S+"] = Key.SigmaPlus, ["ON"] = Key.On,
        ["A"] = Key.Sqrt, ["B"] = Key.Ex, ["C"] = Key.Tenx, ["D"] = Key.Yx, ["E"] = Key.Inv,
    };

    public static List<Key> Keys(string text)
    {
        var keys = new List<Key>();
        foreach (var token in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (Names.TryGetValue(token, out var key)) keys.Add(key);
            else keys.AddRange(token.Select(character => Names[character.ToString()]));
        }
        return keys;
    }

    /// <summary>Presses the keys, running any program they start to its end, and returns the display.</summary>
    public string Press(string text)
    {
        foreach (var key in Keys(text))
        {
            Calculator.Press(key);
            Finish();
        }
        return Display;
    }

    public void Finish()
    {
        var steps = 0;
        while ((Calculator.Running || Calculator.Pausing) && steps < 2_000_000)
        {
            if (Calculator.Pausing)
            {
                Calculator.Pausing = false;
                Calculator.Running = true;
            }
            Calculator.Step();
            steps += 1;
        }
    }

    /// <summary>What the display shows while the last of the keys is held down.</summary>
    public string Hold(string text)
    {
        var keys = Keys(text);
        if (keys.Count == 0) return Display;
        foreach (var key in keys.Take(keys.Count - 1)) Calculator.Press(key);
        Calculator.KeyDown(keys[^1]);
        var shown = Display;
        Calculator.KeyUp();
        Finish();
        return shown;
    }

    public string Display => Calculator.Display.Text;

    /// <summary>The imaginary part of X, as f (i) shows it.</summary>
    public string Imaginary() => Hold("f COS");
}

public class ArithmeticTests
{
    [Fact]
    public void StackArithmetic()
    {
        var m = new Machine();
        Assert.Equal("3.0000", m.Press("1 ENTER 2 +"));
        Assert.Equal("5.5000", m.Press("9 ENTER 17 + 4 - 4 /"));
        Assert.Equal("1.4142", m.Press("2 sqrt"));
        Assert.Equal("2.0000", m.Press("g ENTER"));
    }

    [Fact]
    public void NumberFunctions()
    {
        var m = new Machine();
        Assert.Equal("40,320.0000", m.Press("8 f 0"));
        Assert.Equal("52.3428", m.Press("4.5 f 0"));
        Assert.Equal("50.0000", m.Press("200 ENTER 25 g yx"));
        Assert.Equal("-10.4061", m.Press("15.76 ENTER 14.12 g 1/x"));
        Assert.Equal("270,725.0000", m.Press("52 ENTER 4 g +"));
        Assert.Equal("6,497,400.000", m.Press("52 ENTER 4 f +"));
        Assert.Equal("123.0000", m.Press("123.4567 g STO"));
        Assert.Equal("0.4567", m.Press("123.4567 f STO"));
        Assert.Equal("12.3000", m.Press("12.3 CHS g CHS"));
    }

    [Fact]
    public void TimeAndAngleConversions()
    {
        var m = new Machine();
        Assert.Equal("1.5000", m.Press("1.3 g 2"));
        Assert.Equal("1.3000", m.Press("f 2"));
        Assert.Equal("29.8858", m.Press("5 ENTER 30 f 1"));
        Assert.Equal("30.0000", m.Press("g 1"));
        Assert.Equal("3.1416", m.Press("180 f 3"));
        Assert.Equal("180.0000", m.Press("g 3"));
    }

    [Fact]
    public void Trigonometry()
    {
        var m = new Machine();
        Assert.Equal("0.7071", m.Press("45 SIN"));
        Assert.Equal("0.5000", m.Press("30 SIN"));
        Assert.Equal("30.0000", m.Press("g SIN"));
        Assert.Equal("0.0000", m.Press("90 COS"));
        Assert.Equal("0.0000", m.Press("180 SIN"));
        // Radians reduce by the calculator's own 13-digit π.
        m.Press("g 8");
        Assert.True(m.Calculator.Display.Rad);
        Assert.Equal("-4.1000  -10", m.Press("g EEX SIN"));
        m.Press("g 9");
        Assert.True(m.Calculator.Display.Grad);
        Assert.Equal("1.0000", m.Press("100 SIN"));
        m.Press("g 7");
        Assert.Equal("1.1752", m.Press("1 f GTO SIN"));
        Assert.Equal("1.0000", m.Press("g GTO SIN"));
    }

    [Fact]
    public void LogarithmsAndPowers()
    {
        var m = new Machine();
        Assert.Equal("2.7183", m.Press("1 ex"));
        Assert.Equal("1.0000", m.Press("g ex"));
        Assert.Equal("1,000.0000", m.Press("3 10x"));
        Assert.Equal("3.0000", m.Press("g 10x"));
        Assert.Equal("1,024.0000", m.Press("2 ENTER 10 yx"));
        Assert.Equal("-8.0000", m.Press("2 CHS ENTER 3 yx"));
        Assert.Equal("0.2500", m.Press("4 1/x"));
        Assert.Equal("144.0000", m.Press("12 g sqrt"));
    }

    [Fact]
    public void Errors()
    {
        var m = new Machine();
        Assert.Equal("Error  0", m.Press("1 ENTER 0 /"));
        // Any key clears the message and leaves the stack as it was.
        Assert.Equal("0.0000", m.Press("bsp"));
        Assert.Equal("Error  0", m.Press("1 CHS sqrt"));
        m.Press("bsp");
        Assert.Equal("5", m.Press("STO 2 5"));
        // CHS does nothing to a zero being keyed in.
        Assert.Equal("0", m.Press("RCL 7 0 CHS"));
    }

    [Fact]
    public void OverflowBlinksUntilCleared()
    {
        var m = new Machine();
        Assert.Equal("9.999999 99", m.Press("1 EEX 99 ENTER 10 *"));
        Assert.True(m.Calculator.Blinking);
        m.Press("bsp");
        Assert.False(m.Calculator.Blinking);
        Assert.Equal("9.999999 99", m.Display);
    }
}

public class DisplayTests
{
    [Fact]
    public void Formats()
    {
        var m = new Machine();
        Assert.Equal("123.4568", m.Press("123.4567895 f 7 4"));
        Assert.Equal("1.23     02", m.Press("f 8 2"));
        Assert.Equal("123.     00", m.Press("f 9 2"));
        Assert.Equal("1.234567 02", m.Press("f 8 8"));
        Assert.Equal("123.4567895", m.Press("f 7 9"));
        Assert.Equal("0.3333", m.Press("f 7 4 1 ENTER 3 /"));
        Assert.Equal("12.35    03", m.Press("12345 f 9 3"));
    }

    [Fact]
    public void DigitEntry()
    {
        var m = new Machine();
        Assert.Equal("1,234,567", m.Press("1234567"));
        Assert.Equal("12,345", m.Press("bsp bsp"));
        Assert.Equal("-12,345", m.Press("CHS"));
        Assert.Equal("-12,345.5", m.Press(". 5"));
        Assert.Equal("-12,345.5000", m.Press("ENTER"));
        Assert.Equal("1      -05", m.Press("EEX 5 CHS"));
        Assert.Equal("1.0000  -05", m.Press("ENTER"));
    }

    [Fact]
    public void MantissaAndMemory()
    {
        var m = new Machine();
        Assert.Equal("3141592654", m.Hold("g EEX f bsp"));
        Assert.Equal("3.1416", m.Display);
        Assert.Equal("19 46  0-0", m.Hold("g RCL"));
    }

    [Fact]
    public void PrefixAnnunciators()
    {
        var m = new Machine();
        m.Press("f");
        Assert.True(m.Calculator.Display.F);
        m.Press("g");
        Assert.True(m.Calculator.Display.G && !m.Calculator.Display.F);
        m.Press("f RCL");
        Assert.True(m.Calculator.Display.User);
    }

    [Fact]
    public void PointAndCommaExchange()
    {
        var m = new Machine();
        m.Press("1234.5 ENTER");
        m.Calculator.KeyDown(Key.On);
        m.Calculator.KeyUp();
        m.Calculator.KeyDown(Key.On);
        m.Calculator.KeyDown(Key.Dot);
        m.Calculator.KeyUp();
        Assert.Equal("1.234,5000", m.Display);
    }

    [Fact]
    public void ResettingContinuousMemory()
    {
        var m = new Machine();
        m.Press("5 STO 1 ON");
        m.Calculator.KeyDown(Key.On);
        m.Calculator.KeyDown(Key.Subtract);
        m.Calculator.KeyUp();
        Assert.Equal("Pr Error", m.Display);
        Assert.Equal("0.0000", m.Press("bsp"));
        Assert.Equal("0.0000", m.Press("RCL 1"));
    }
}

public class StorageTests
{
    [Fact]
    public void RegistersAndArithmetic()
    {
        var m = new Machine();
        Assert.Equal("8.0000", m.Press("5 STO 1 3 STO + 1 RCL 1"));
        Assert.Equal("64.0000", m.Press("RCL * 1"));
        Assert.Equal("7.0000", m.Press("7 STO . 5 RCL . 5"));
        Assert.Equal("4.0000", m.Press("2 STO / 1 RCL 1"));
    }

    [Fact]
    public void IndexRegister()
    {
        var m = new Machine();
        m.Press("7 STO TAN 42 STO COS");
        Assert.Equal("42.0000", m.Press("RCL 7"));
        Assert.Equal("7.0000", m.Press("RCL TAN"));
        Assert.Equal("43.0000", m.Press("1 STO + COS RCL COS"));
        Assert.Equal("7.0000", m.Press("99 f 4 TAN"));
        Assert.Equal("99.0000", m.Press("RCL TAN"));
        Assert.Equal("43.0000", m.Press("f 4 7"));
    }

    [Fact]
    public void AllocatingRegisters()
    {
        var m = new Machine();
        m.Press("54 f SIN COS");
        Assert.Equal("54 11  0-0", m.Hold("g RCL"));
        Assert.Equal("54.0000", m.Press("RCL SIN COS"));
        // Registers above R.9 are reached through the Index register.
        Assert.Equal("7.0000", m.Press("54 STO TAN 7 STO COS RCL COS"));
        m.Press("19 f SIN COS");
        Assert.Equal("0.0000", m.Press("RCL . 9"));
        Assert.Equal("Error  3", m.Press("RCL COS"));
    }

    [Fact]
    public void Statistics()
    {
        var m = new Machine();
        m.Press("f GSB");
        Assert.Equal("5.0000", m.Press("4.63 ENTER 0 S+ 4.78 ENTER 20 S+ 6.61 ENTER 40 S+ 7.21 ENTER 60 S+ 7.78 ENTER 80 S+"));
        Assert.Equal("40.0000", m.Press("g 0"));
        Assert.Equal("6.2020", m.Press("x<>y"));
        Assert.Equal("31.6228", m.Press("g ."));
        Assert.Equal("4.4560", m.Press("f S+"));
        Assert.Equal("0.0437", m.Press("x<>y"));
        Assert.Equal("7.5115", m.Press("70 f ."));
        Assert.Equal("0.9661", m.Press("x<>y"));
        Assert.Equal("200.0000", m.Press("RCL S+"));
        Assert.Equal("4.0000", m.Press("7.78 ENTER 80 g S+"));
        Assert.Equal("Error  2", m.Press("f GSB g 0"));
    }

    [Fact]
    public void RandomNumbers()
    {
        var m = new Machine();
        m.Press(".5 STO f ENTER");
        Assert.Equal("0.5000", m.Press("RCL f ENTER"));
        var first = m.Press("f ENTER");
        m.Press(".5 STO f ENTER");
        Assert.Equal(first, m.Press("f ENTER"));
        Assert.NotEqual(first, m.Press("f ENTER"));
    }

    [Fact]
    public void ContinuousMemorySurvivesEncoding()
    {
        var m = new Machine();
        m.Press("g R/S f SST A 2 * g GSB g R/S 5 STO 3 2 ENTER 2 f SIN A g 8 f 8 3");
        // The C# calculator is kept as text by CalculatorStore, and two calculators are
        // the same when they are kept as the same text.
        var data = CalculatorStore.Save(m.Calculator);
        var restored = CalculatorStore.Load(data);
        Assert.NotNull(restored);
        Assert.Equal(data, CalculatorStore.Save(restored));
    }
}

public class ProgramTests
{
    [Fact]
    public void HornerExample()
    {
        var m = new Machine();
        m.Press("g R/S f Rdn f SST A STO 0 5 * 2 + RCL 0 * RCL 0 * RCL 0 * g GSB g R/S");
        Assert.Equal("12,691.0000", m.Press("7 f A"));
        Assert.Equal("96.0000", m.Press("2 GSB A"));
    }

    [Fact]
    public void LineDisplay()
    {
        var m = new Machine();
        m.Press("g R/S f Rdn");
        Assert.True(m.Calculator.Display.Prgm);
        Assert.Equal("000-", m.Display);
        Assert.Equal("001-42,21,11", m.Press("f SST A"));
        Assert.Equal("002-  44 0", m.Press("STO 0"));
        Assert.Equal("003-     5", m.Press("5"));
        Assert.Equal("004-44,40, .1", m.Press("STO + . 1"));
        Assert.Equal("005- 43 32", m.Press("g GSB"));
        Assert.Equal("006-42,21, .3", m.Press("f SST . 3"));
        Assert.Equal("007- 22 25", m.Press("GTO TAN"));
        Assert.Equal("008-42,10, 1", m.Press("f / 1"));
        Assert.Equal("009-43,30, 5", m.Press("g - 5"));
        // ← deletes the line on display.
        Assert.Equal("008-42,10, 1", m.Press("bsp"));
        Assert.Equal("007- 22 25", m.Press("g SST"));
        Assert.Equal("002-  44 0", m.Press("GTO CHS 002"));
        Assert.Equal("0.0000", m.Press("g R/S"));
    }

    [Fact]
    public void MemoryUse()
    {
        var m = new Machine();
        m.Press("g R/S f SST A 1 2 3 4 5 6 g R/S");
        Assert.Equal("19 45  1-0", m.Hold("g RCL"));
        m.Press("g R/S 7 g R/S");
        Assert.Equal("19 44  2-6", m.Hold("g RCL"));
        m.Press("g R/S f Rdn g R/S");
        Assert.Equal("19 46  0-0", m.Hold("g RCL"));
    }

    [Fact]
    public void LoopWithDSE()
    {
        var m = new Machine();
        m.Press("g R/S f SST A STO TAN 0 f SST 1 RCL TAN g STO + f 5 TAN GTO 1 g GSB g R/S");
        Assert.Equal("15.0000", m.Press("5 f A"));
        Assert.Equal("5,050.0000", m.Press("100 f A"));
    }

    [Fact]
    public void LoopWithISG()
    {
        var m = new Machine();
        // Counts from 1 to 9 in steps of 2 and adds the counter values: 1 + 3 + 5 + 7 + 9.
        m.Press("g R/S f SST B 1.00902 STO 2 0 f SST 2 RCL 2 g STO + f 6 2 GTO 2 g GSB g R/S");
        Assert.Equal("25.0000", m.Press("f B"));
    }

    [Fact]
    public void FlagsAndConditionals()
    {
        var m = new Machine();
        m.Press("g R/S f SST C g 6 1 9 8 g GSB f SST D g * 1 2 g GSB g R/S");
        Assert.Equal("8.0000", m.Press("f C"));
        Assert.Equal("98.0000", m.Press("g 4 1 f C"));
        Assert.Equal("8.0000", m.Press("g 5 1 f C"));
        Assert.Equal("12.0000", m.Press("0 f D"));
        Assert.Equal("2.0000", m.Press("5 f D"));
    }

    [Fact]
    public void SubroutinesNestSevenDeep()
    {
        var m = new Machine();
        m.Press("g R/S f SST 0 1 + GSB 0 g GSB g R/S");
        Assert.Equal("Error  5", m.Press("0 GSB 0"));
        // Seven returns were pending when the eighth GSB failed.
        Assert.Equal("8.0000", m.Press("bsp"));
    }

    [Fact]
    public void IndirectBranching()
    {
        var m = new Machine();
        m.Press("g R/S f SST . 2 7 7 g GSB f SST B 8 8 g GSB g R/S");
        Assert.Equal("77.0000", m.Press("12 STO TAN GSB TAN"));
        Assert.Equal("88.0000", m.Press("21 STO TAN GSB TAN"));
        Assert.Equal("Error  4", m.Press("3 STO TAN GSB TAN"));
    }

    [Fact]
    public void SingleStepping()
    {
        var m = new Machine();
        m.Press("g R/S f SST A 2 * g GSB g R/S 4 GTO A");
        Assert.Equal("001-42,21,11", m.Hold("SST"));
        Assert.Equal("002-     2", m.Hold("SST"));
        Assert.Equal("2", m.Display);
        Assert.Equal("003-    20", m.Hold("SST"));
        Assert.Equal("8.0000", m.Display);
    }

    [Fact]
    public void UserModeSwapsTheLetterKeys()
    {
        var m = new Machine();
        m.Press("g R/S f SST A 2 * g GSB g R/S f RCL");
        Assert.Equal("42.0000", m.Press("21 A"));
        Assert.Equal("4.0000", m.Press("16 f A"));
        m.Press("f RCL");
        Assert.Equal("4.0000", m.Press("16 A"));
    }

    [Fact]
    public void PauseShowsXAndCarriesOn()
    {
        var m = new Machine();
        m.Press("g R/S f SST A 1 f R/S 2 g GSB g R/S");
        Assert.Equal("2.0000", m.Press("f A"));
        Assert.Equal("1.0000", m.Press("x<>y"));
    }
}

public class SolveAndIntegrateTests
{
    [Fact]
    public void SolveFindsBothRoots()
    {
        var m = new Machine();
        // x² − 3x − 10, by Horner's method, with roots at 5 and −2.
        m.Press("g R/S f SST 0 3 - * 1 0 - g GSB g R/S");
        Assert.Equal("5.0000", m.Press("0 ENTER 10 f / 0"));
        Assert.Equal("0.0000", m.Press("Rdn Rdn"));
        Assert.Equal("-2.0000", m.Press("0 ENTER 10 CHS f / 0"));
    }

    [Fact]
    public void SolveReportsNoRoot()
    {
        var m = new Machine();
        // x² + 1 is never zero.
        m.Press("g R/S f SST 1 g sqrt 1 + g GSB g R/S");
        Assert.Equal("Error  8", m.Press("1 ENTER 2 f / 1"));
    }

    [Fact]
    public void SolveInAProgramSkipsWhenNoRootIsFound()
    {
        var m = new Machine();
        m.Press("g R/S f SST 1 g sqrt 1 + g GSB f SST A 1 ENTER 2 f / 1 7 7 g GSB g R/S");
        Assert.NotEqual("77.0000", m.Press("f A"));
    }

    [Fact]
    public void IntegrateBesselFunction()
    {
        var m = new Machine();
        // J₀(1) is 1/π times the integral of cos(sin θ) from 0 to π.
        m.Press("g R/S f SST 0 SIN COS g GSB g R/S g 8");
        Assert.Equal("2.4040", m.Press("0 ENTER g EEX f * 0"));
        Assert.Equal("0.7652", m.Press("g EEX /"));
    }

    [Fact]
    public void SolveTakesTheFirmwaresSteps()
    {
        var m = new Machine();
        // x² − 2 from guesses 1 and 2: the real machine stops between two neighbours.
        m.Press("g R/S f SST 0 g sqrt 2 - g GSB g R/S f 7 9");
        Assert.Equal("1.414213562", m.Press("1 ENTER 2 f / 0"));
        Assert.Equal("1.414213563", m.Press("x<>y"));
    }

    [Fact]
    public void IntegrateTakesTheFirmwaresSteps()
    {
        var m = new Machine();
        // x² from 0 to 1 in FIX 2 stops after seven samples, short of a third.
        m.Press("g R/S f SST 0 g sqrt g GSB g R/S f 7 2");
        Assert.Equal("0.33", m.Press("0 ENTER 1 f * 0"));
        Assert.Equal("0.333138021", m.Press("f 7 9"));
        Assert.Equal("0.005000000", m.Press("x<>y"));
    }

    [Fact]
    public void IntegrateLeavesTheLimitsInTheStack()
    {
        var m = new Machine();
        // The integral of x from 0 to 4 is 8.
        m.Press("g R/S f SST 2 g GSB g R/S");
        Assert.Equal("8.0000", m.Press("0 ENTER 4 f * 2"));
        Assert.Equal("4.0000", m.Press("Rdn Rdn"));
        Assert.Equal("0.0000", m.Press("Rdn"));
    }

    [Fact]
    public void MissingLabel()
    {
        var m = new Machine();
        Assert.Equal("Error  4", m.Press("0 ENTER 1 f / 9"));
    }
}

/// <summary>SOLVE inside ∫, ∫ inside SOLVE, and a search or an integral that is stopped partway.</summary>
public class NestedAndStoppedTests
{
    /// <summary>LBL A is the integral of x² from 0 to X, less 2; LBL B is x².</summary>
    private const string IntegralInSolve = "g R/S f SST A 0 x<>y f * B 2 - g GSB f SST B g sqrt g GSB g R/S";
    /// <summary>LBL A is the root of t² − X; LBL B is t² − R0.</summary>
    private const string SolveInIntegral = "g R/S f SST A STO 0 0 ENTER 9 f / B g GSB g GSB f SST B g sqrt RCL 0 - g GSB g R/S";

    [Fact]
    public void IntegralInsideSolve()
    {
        var m = new Machine();
        m.Press(IntegralInSolve);
        // A third of t³ is 2 where t is the cube root of 6.
        Assert.Equal("1.8171", m.Press("1 ENTER 3 f / A"));
    }

    [Fact]
    public void SolveInsideIntegral()
    {
        var m = new Machine();
        m.Press(SolveInIntegral);
        // The integral of √x from 1 to 4 is 14/3.
        Assert.Equal("4.6667", m.Press("1 ENTER 4 f * A"));
    }

    [Fact]
    public void SolveInsideSolveIsAnError()
    {
        var m = new Machine();
        m.Press("g R/S f SST A 0 ENTER 9 f / B g GSB g GSB f SST B g sqrt 1 - g GSB g R/S");
        Assert.Equal("Error  7", m.Press("1 ENTER 3 f / A"));
    }

    [Fact]
    public void IntegralInsideIntegralIsAnError()
    {
        var m = new Machine();
        m.Press("g R/S f SST A 0 x<>y f * B g GSB f SST B g sqrt g GSB g R/S");
        Assert.Equal("Error  7", m.Press("1 ENTER 3 f * A"));
    }

    /// <summary>
    /// Stops the run the keys start after every possible number of steps, resumes it with
    /// R/S, and expects the answer and the stack an undisturbed run leaves.
    /// </summary>
    private static void StopAndResume(string program, string start)
    {
        var whole = new Machine();
        whole.Press(program);
        whole.Press(start);
        string[] wanted = [whole.Display, whole.Press("x<>y"), whole.Press("Rdn"), whole.Press("Rdn")];

        var stops = 0;
        for (var steps = 1; steps <= 2000; steps++)
        {
            var m = new Machine();
            m.Press(program);
            var keys = Machine.Keys(start);
            foreach (var key in keys.Take(keys.Count - 1)) m.Calculator.Press(key);
            m.Calculator.Press(keys[keys.Count - 1]);
            for (var step = 0; step < steps; step++)
            {
                if (m.Calculator.Running) m.Calculator.Step();
            }
            // The run has ended: every stopping point has been tried.
            if (!m.Calculator.Running) break;
            m.Calculator.Press(Key.Rs);
            Assert.False(m.Calculator.Running, $"R/S did not stop the run after {steps} steps");
            stops += 1;
            string[] got = [m.Press("R/S"), m.Press("x<>y"), m.Press("Rdn"), m.Press("Rdn")];
            Assert.True(
                got.SequenceEqual(wanted),
                $"stopped after {steps} steps: expected [{string.Join(", ", wanted)}], actual [{string.Join(", ", got)}]");
        }
        Assert.True(stops > 10);
    }

    [Fact]
    public void SolveStoppedAnywhereResumes()
    {
        StopAndResume("g R/S f SST A g sqrt 2 - g GSB g R/S", "1 ENTER 3 f / A");
    }

    [Fact]
    public void IntegralStoppedAnywhereResumes()
    {
        StopAndResume("g R/S f SST A 1/x g GSB g R/S", "1 ENTER 4 f * A");
    }

    [Fact]
    public void IntegralInsideSolveStoppedAnywhereResumes()
    {
        StopAndResume(IntegralInSolve, "f 7 2 1 ENTER 3 f / A");
    }

    [Fact]
    public void SolveInsideIntegralStoppedAnywhereResumes()
    {
        StopAndResume(SolveInIntegral, "f 7 2 1 ENTER 4 f * A");
    }

    [Fact]
    public void ALoopOfNumbersStoppedAnywhereResumes()
    {
        // The stops fall among digit, EEX and CHS lines, and after ENTER and CLx.
        StopAndResume(
            "g R/S f SST A 14 STO 0 f SST B 12 ENTER 3.4 EEX 2 + g bsp 56 CHS ENTER f 5 0 GTO B g GSB g R/S",
            "GSB A");
    }

    [Fact]
    public void SubroutinesStoppedAnywhereResume()
    {
        StopAndResume(
            "g R/S f SST A 10 STO 0 0 f SST B GSB C f 5 0 GTO B g GSB f SST C 1 GSB D + g GSB f SST D 23 ENTER + g GSB g R/S",
            "GSB A");
    }

    [Fact]
    public void AKeyPressedInTheMiddleOfANumberLetsItFinish()
    {
        var m = new Machine();
        // LBL A, 1, 2, ENTER, 3, RTN.
        m.Press("g R/S f SST A 1 2 ENTER 3 g GSB g R/S");
        m.Calculator.Press(Key.Gsb);
        m.Calculator.Press(Key.Sqrt);
        while (!m.Calculator.Entering) m.Calculator.Step();
        // The program has keyed in the 1. The 2 and the ENTER that ends the number run
        // before it stops, so it stops on line 005.
        m.Calculator.Press(Key.Rs);
        Assert.False(m.Calculator.Running);
        Assert.Equal("12.0000", m.Display);
        Assert.Equal(5, m.Calculator.Pc);
        Assert.Equal("3.0000", m.Press("R/S"));
        Assert.Equal("12.0000", m.Press("x<>y"));
    }

    [Fact]
    public void SingleStepHandsOneSampleBackAndStops()
    {
        var m = new Machine();
        // x² − 2 with an R/S in it, so that SOLVE stops on its first sample.
        m.Press("g R/S f SST A g sqrt R/S 2 - g GSB g R/S");
        Assert.Equal("1.0000", m.Press("1 ENTER 3 f / A"));
        Assert.Equal("-1.0000", m.Press("SST SST"));
        // The RTN gives SOLVE its sample. The next one, at 3, waits at the label.
        Assert.Equal("3.0000", m.Press("SST"));
        Assert.False(m.Calculator.Running);
        Assert.Equal(1, m.Calculator.Pc);
        Assert.Equal("9.0000", m.Press("SST SST"));
    }

    [Fact]
    public void SingleStepOntoSolveStartsAfterTheLabel()
    {
        var m = new Machine();
        m.Press("g R/S f SST A 1 ENTER 3 f / B 7 * g GSB f SST B g sqrt 2 - g GSB g R/S");
        // SOLVE is on line 005 and LBL B on line 009.
        Assert.Equal("1.0000", m.Press("GTO A SST SST SST SST SST"));
        Assert.False(m.Calculator.Running);
        Assert.Equal(10, m.Calculator.Pc);
        Assert.Equal("-1.0000", m.Press("SST SST SST"));
        // Later samples start on the label itself.
        Assert.Equal("3.0000", m.Press("SST"));
        Assert.Equal(9, m.Calculator.Pc);
    }

    [Fact]
    public void SteppedDigitLinesMakeOneNumber()
    {
        var m = new Machine();
        m.Press("g R/S 1 2 ENTER 3 4 g R/S GTO CHS 000");
        Assert.Equal("12", m.Press("SST SST"));
        Assert.Equal("34", m.Press("SST SST SST"));
        // A number keyed in by hand is carried on by a stepped digit line too.
        Assert.Equal("734", m.Press("GTO CHS 004 7 SST SST"));
    }

    [Fact]
    public void SteppingPastTheLastLineGoesToLineZero()
    {
        var m = new Machine();
        m.Press("g R/S 1 2 ENTER 3 4 g R/S GTO CHS 000");
        m.Press("SST SST SST SST SST");
        Assert.Equal(0, m.Calculator.Pc);
        // The next step starts a new number on line 001.
        Assert.Equal("1", m.Press("SST"));
        Assert.Equal("34.0000", m.Press("x<>y"));
    }

    [Fact]
    public void RunningFromTheLastSteppedLineStartsAtTheTop()
    {
        var m = new Machine();
        // Leaving Program mode, the calculator is on the last line, 005.
        m.Press("g R/S 1 2 ENTER 3 4 g R/S");
        Assert.Equal("34.0000", m.Press("SST R/S"));
        Assert.Equal("4.0000", m.Press("Rdn Rdn"));
    }

    [Fact]
    public void SteppingOffTheEndOfASubroutineReturns()
    {
        var m = new Machine();
        m.Press("g R/S f SST A GSB B 5 g GSB f SST B 7 8 g R/S");
        Assert.Equal("78", m.Press("GTO A SST SST SST SST SST"));
        // The end of memory is the subroutine's RTN: the number ends and line 003 is next.
        Assert.Equal("5", m.Press("SST"));
        Assert.Empty(m.Calculator.ReturnStack);
        Assert.Equal("78.0000", m.Press("x<>y"));
    }

    [Fact]
    public void RunStopAtLineZeroTakesAPendingReturn()
    {
        var m = new Machine();
        m.Press("g R/S f SST A GSB B 5 g GSB f SST B R/S 7 g GSB g R/S");
        m.Press("f A");
        // Stopped on line 007 inside B. BST in Program mode walks back to line 000,
        // which keeps the return to line 003.
        m.Press("g R/S g SST g SST g SST g SST g SST g SST g SST g R/S");
        Assert.Equal(0, m.Calculator.Pc);
        Assert.Equal("5.0000", m.Press("R/S"));
        Assert.Empty(m.Calculator.ReturnStack);
    }

    [Fact]
    public void ProgramModeGTODropsPendingReturns()
    {
        var m = new Machine();
        m.Press("g R/S f SST A GSB B 5 g GSB f SST B R/S 7 g GSB g R/S");
        m.Press("f A g R/S GTO CHS 000 g R/S");
        Assert.Empty(m.Calculator.ReturnStack);
    }

    [Fact]
    public void ARunThatStopsPastTheLastLineIsAtLineZero()
    {
        var m = new Machine();
        m.Press("g R/S 7 g R/S");
        Assert.Equal("7.0000", m.Press("R/S"));
        Assert.Equal(0, m.Calculator.Pc);
    }

    [Fact]
    public void TheEndOfMemoryEnablesStackLift()
    {
        var m = new Machine();
        m.Press("g R/S ENTER g R/S");
        // ENTER leaves lift disabled, and the end of memory, like RTN, enables it again.
        Assert.Equal("5.0000", m.Press("5 R/S 7 Rdn Rdn"));
    }

    [Fact]
    public void ClearProgramInRunModeEnablesStackLift()
    {
        var m = new Machine();
        Assert.Equal("5.0000", m.Press("5 ENTER f Rdn 7 Rdn Rdn"));
    }

    [Fact]
    public void KeyboardGTODropsPendingReturns()
    {
        var m = new Machine();
        m.Press("g R/S f SST A GSB B 5 g GSB f SST B R/S 7 g GSB f SST C 9 g GSB g R/S");
        m.Press("f A");
        // Stopped inside B with a return to A pending, which GTO throws away.
        Assert.Equal("9.0000", m.Press("GTO C R/S"));
        Assert.Empty(m.Calculator.ReturnStack);
    }

    [Fact]
    public void KeyboardGTOAbandonsSolve()
    {
        var m = new Machine();
        m.Press("g R/S f SST A g sqrt R/S 2 - g GSB g R/S");
        Assert.Equal("1.0000", m.Press("1 ENTER 3 f / A"));
        // The function now runs as an ordinary program, and its RTN ends it.
        Assert.Equal("-1.0000", m.Press("GTO A R/S R/S"));
        Assert.Null(m.Calculator.Solve);
        Assert.Equal("1.0000", m.Press("1 ENTER 3 f / A"));
    }

    [Fact]
    public void KeyboardGTOLineAbandonsTheIntegral()
    {
        var m = new Machine();
        m.Press("g R/S f SST A 1/x R/S g GSB g R/S");
        m.Press("1 ENTER 4 f * A");
        m.Press("GTO CHS 0 0 1");
        Assert.Null(m.Calculator.Integrate);
        Assert.Empty(m.Calculator.ReturnStack);
    }
}

public class ComplexTests
{
    [Fact]
    public void EnteringAndAdding()
    {
        var m = new Machine();
        Assert.Equal("2.0000", m.Press("2 ENTER 3 f TAN"));
        Assert.True(m.Calculator.Display.Complex);
        Assert.Equal("3.0000", m.Imaginary());
        Assert.Equal("6.0000", m.Press("4 ENTER 5 f TAN +"));
        Assert.Equal("8.0000", m.Imaginary());
        Assert.Equal("0.0600", m.Press("1/x"));
        Assert.Equal("-0.0800", m.Imaginary());
        Assert.Equal("-0.0800", m.Press("f -"));
        Assert.Equal("0.0600", m.Imaginary());
    }

    [Fact]
    public void SquareRootOfMinusOne()
    {
        var m = new Machine();
        Assert.Equal("Error  0", m.Press("1 CHS sqrt"));
        m.Press("bsp g 4 8");
        Assert.Equal("0.0000", m.Press("sqrt"));
        Assert.Equal("1.0000", m.Imaginary());
        m.Press("g 5 8");
        Assert.False(m.Calculator.Display.Complex);
    }

    [Fact]
    public void MultiplicationAndPowers()
    {
        var m = new Machine();
        // (1 + 2i)(3 + 4i) = −5 + 10i.
        Assert.Equal("-5.0000", m.Press("1 ENTER 2 f TAN 3 ENTER 4 f TAN *"));
        Assert.Equal("10.0000", m.Imaginary());
        // e^(iπ) = −1.
        m.Press("g 8 0 ENTER g EEX f TAN ex");
        Assert.Equal("-1.0000", m.Display);
        // |3 + 4i| = 5.
        Assert.Equal("5.0000", m.Press("3 ENTER 4 f TAN g CHS"));
        Assert.Equal("0.0000", m.Imaginary());
    }

    [Fact]
    public void InverseSineOutsideTheUnitInterval()
    {
        var m = new Machine();
        m.Press("g 8 g 4 8");
        Assert.Equal("1.5708", m.Press("2.404 g SIN"));
        Assert.Equal("-1.5239", m.Imaginary());
    }

    [Fact]
    public void PolarConversionUsesTheComplexNumber()
    {
        var m = new Machine();
        Assert.Equal("5.0000", m.Press("3 ENTER 4 f TAN g 1"));
        Assert.Equal("53.1301", m.Imaginary());
        Assert.Equal("3.0000", m.Press("f 1"));
        Assert.Equal("4.0000", m.Imaginary());
    }
}

public class MatrixTests
{
    /// <summary>The manual's 2 × 2 system: 3.8x + 7.2y = 16.5 and 1.3x − 0.9y = −22.1.</summary>
    private static Machine System()
    {
        var m = new Machine();
        m.Press("f CHS 0 2 ENTER f SIN A 2 ENTER 1 f SIN B f CHS 1 f RCL");
        m.Press("3.8 STO A 7.2 STO A 1.3 STO A .9 CHS STO A 16.5 STO B 22.1 CHS STO B f RCL");
        return m;
    }

    [Fact]
    public void DimensionsAndDescriptors()
    {
        var m = System();
        Assert.Equal("A     2  2", m.Press("RCL CHS A"));
        Assert.Equal("b     2  1", m.Press("RCL CHS B"));
        Assert.Equal("1.0000", m.Press("RCL SIN B"));
        Assert.Equal("2.0000", m.Press("x<>y"));
        Assert.Equal("19 40  0-0", m.Hold("g RCL"));
    }

    [Fact]
    public void StoringShowsTheElement()
    {
        var m = new Machine();
        m.Press("2 ENTER 3 f SIN C f CHS 1 f RCL");
        Assert.Equal("C  1,1", m.Hold("5 STO C"));
        Assert.Equal("C  1,2", m.Hold("6 STO C"));
        Assert.Equal("C  1,3", m.Hold("RCL C"));
        Assert.Equal("0.0000", m.Display);
        Assert.Equal("2.0000", m.Press("RCL 0"));
        Assert.Equal("1.0000", m.Press("RCL 1"));
    }

    [Fact]
    public void SolvingALinearSystem()
    {
        var m = System();
        Assert.Equal("C     2  1", m.Press("f EEX C RCL CHS B RCL CHS A /"));
        m.Press("f CHS 1 f RCL");
        Assert.Equal("-11.2887", m.Press("RCL C"));
        Assert.Equal("8.2496", m.Press("RCL C"));
        // The divisor is left as its LU decomposition.
        Assert.Equal("A--   2  2", m.Press("f RCL RCL CHS A"));
    }

    [Fact]
    public void DeterminantAndInverse()
    {
        var m = System();
        Assert.Equal("-12.7800", m.Press("f EEX D RCL CHS A f CHS 9"));
        Assert.Equal("E     2  2", m.Press("RCL CHS A f EEX E 1/x"));
        Assert.Equal("0.0704", m.Press("1 ENTER 1 RCL g E"));
        Assert.Equal("-0.2973", m.Press("2 ENTER 2 RCL g E"));
    }

    [Fact]
    public void NormsAndTranspose()
    {
        var m = System();
        Assert.Equal("27.5801", m.Press("RCL CHS B f CHS 8"));
        Assert.Equal("11.0000", m.Press("RCL CHS A f CHS 7"));
        Assert.Equal("b     1  2", m.Press("RCL CHS B f CHS 4"));
        Assert.Equal("-22.1000", m.Press("1 ENTER 2 RCL g B"));
    }

    [Fact]
    public void ScalarAndMatrixArithmetic()
    {
        var m = System();
        Assert.Equal("C     2  1", m.Press("f EEX C RCL CHS B 2 *"));
        Assert.Equal("-44.2000", m.Press("2 ENTER 1 RCL g C"));
        Assert.Equal("d     2  1", m.Press("f EEX D RCL CHS A RCL CHS B *"));
        // 3.8 × 16.5 + 7.2 × −22.1.
        Assert.Equal("-96.4200", m.Press("1 ENTER 1 RCL g D"));
        Assert.Equal("Error 11", m.Press("RCL CHS B RCL CHS A *"));
    }

    [Fact]
    public void StoringByTheStack()
    {
        var m = System();
        Assert.Equal("9.0000", m.Press("9 ENTER 2 ENTER 1 STO g A"));
        Assert.Equal("9.0000", m.Press("2 ENTER 1 RCL g A"));
        Assert.Equal("Error  3", m.Press("3 ENTER 1 RCL g A"));
    }

    [Fact]
    public void CopyingAndFilling()
    {
        var m = System();
        m.Press("RCL CHS A STO CHS D");
        Assert.Equal("d     2  2", m.Press("RCL CHS D"));
        Assert.Equal("7.2000", m.Press("1 ENTER 2 RCL g D"));
        m.Press("5 STO CHS D");
        Assert.Equal("5.0000", m.Press("2 ENTER 2 RCL g D"));
    }

    [Fact]
    public void TransposeProduct()
    {
        var m = System();
        // AᵀA for the system's A.
        Assert.Equal("C     2  2", m.Press("f EEX C RCL CHS A ENTER f CHS 5"));
        Assert.Equal("16.1300", m.Press("1 ENTER 1 RCL g C"));
        Assert.Equal("26.1900", m.Press("1 ENTER 2 RCL g C"));
    }

    [Fact]
    public void ComplexMatrixTransformations()
    {
        var m = new Machine();
        // One complex number, 1 + 2i, as a 1 × 2 matrix.
        m.Press("1 ENTER 2 f SIN A f CHS 1 f RCL 1 STO A 2 STO A f RCL");
        Assert.Equal("A     2  1", m.Press("RCL CHS A f +"));
        Assert.Equal("2.0000", m.Press("2 ENTER 1 RCL g A"));
        Assert.Equal("A     2  2", m.Press("RCL CHS A f CHS 2"));
        Assert.Equal("-2.0000", m.Press("1 ENTER 2 RCL g A"));
        Assert.Equal("A     2  1", m.Press("RCL CHS A f CHS 3"));
        Assert.Equal("A     1  2", m.Press("RCL CHS A g +"));
    }

    [Fact]
    public void RunningOutOfMemory()
    {
        var m = new Machine();
        Assert.Equal("Error 10", m.Press("8 ENTER 8 f SIN A"));
        m.Press("bsp");
        Assert.Equal("7.0000", m.Press("6 ENTER 7 f SIN A"));
        Assert.Equal("19  4  0-0", m.Hold("g RCL"));
    }
}

/// <summary>Behaviour taken from the HP-15C's own firmware, by way of sn15c-firmware.</summary>
public class FirmwareBehaviourTests
{
    [Fact]
    public void RandomNumbers()
    {
        var m = new Machine();
        Assert.Equal("0.1018", m.Press("f ENTER"));
        Assert.Equal("1017980433", m.Hold("f bsp"));
        Assert.Equal("0.7365", m.Press("f ENTER"));
        Assert.Equal("7365289446", m.Hold("f bsp"));
        // The seed is the number's digits taken as a fraction.
        Assert.Equal("0.1250", m.Press("12.5 STO ENTER RCL ENTER"));
    }

    [Fact]
    public void SingularMatrix()
    {
        var m = new Machine();
        m.Press("f CHS 0 3 ENTER f SIN A f CHS 1 f RCL");
        m.Press("1 STO A 2 STO A 3 STO A 4 STO A 5 STO A 6 STO A 7 STO A 8 STO A 9 STO A f RCL");
        // The result matrix's old descriptor shows while the key is held.
        Assert.Equal("C     0  0", m.Hold("f EEX C RCL CHS A f CHS 9"));
        Assert.Equal("-2.7420  -09", m.Display);
        Assert.Equal("2741999999", m.Hold("f bsp"));
        Assert.Equal("C--   3  3", m.Press("RCL CHS C"));
    }

    [Fact]
    public void StatisticsUseThirteenDigits()
    {
        var m = new Machine();
        // One point gives a regression line only because of rounding in the sums.
        m.Press("f GSB 2 ENTER 745.5256 S+");
        Assert.Equal("2.0000", m.Press("f S+"));
    }

    [Fact]
    public void RecallArithmeticLeavesLastX()
    {
        var m = new Machine();
        m.Press("5 STO 1 2 ENTER 3 + RCL + 1");
        Assert.Equal("3.0000", m.Press("g ENTER"));
    }

    [Fact]
    public void PrefixKeys()
    {
        var m = new Machine();
        // STO f 5 is f 5, the exchange with a register, and not STO 5.
        m.Press("7 STO 2 9");
        Assert.Equal("7.0000", m.Press("STO f 4 2"));
        Assert.Equal("9.0000", m.Press("RCL 2"));
    }

    [Fact]
    public void FunctionsGiveTheFirmwaresLastDigits()
    {
        var m = new Machine();
        // The real machine works to thirteen digits, and is now and then one out in the tenth.
        Assert.Equal("0.781298118", m.Press("f 7 9 g 8 .71 g COS"));
        m.Press("f bsp");
        Assert.Equal(Value.OfNumber(new DecimalFloat(false, 7_812_981_175, -1)), m.Calculator.X);
        Assert.Equal("4.946420426", m.Press("g 7 78.570766 TAN"));
        // A third of an hour is twenty minutes, not nineteen minutes and sixty seconds.
        Assert.Equal("0.2000", m.Press("f 7 4 3 1/x f 2"));
    }

    [Fact]
    public void ANumberKeyedInTooSmallIsZero()
    {
        var m = new Machine();
        Assert.Equal("0.0000", m.Press(".017 EEX 99 CHS"));
        Assert.Equal("5.0000", m.Press("5 ENTER"));
    }

    [Fact]
    public void LargeAnglesUseTheCalculatorsPi()
    {
        var m = new Machine();
        Assert.Equal("-4.1000  -10", m.Press("g 8 3.141592654 SIN"));
    }
}

/// <summary>ON <c>×</c>, the self-test, which ends with everything on the glass lit.</summary>
public class SelfTestTests
{
    /// <summary>Off, then ON held while <c>×</c> goes down, then both let go.</summary>
    private static void SelfTested(Calculator calc)
    {
        calc.Press(Key.On);
        calc.KeyDown(Key.On);
        calc.KeyDown(Key.Multiply);
        calc.KeyUp();
    }

    [Fact]
    public void OnWithMultiplyLightsEverything()
    {
        var calc = new Calculator();
        SelfTested(calc);
        Assert.Equal("-8,8,8,8,8,8,8,8,8,8,", calc.Display.Text);
        Assert.Equal(Lcd.EverythingLit(), calc.Display);
        Assert.True(calc.Display.Begin && calc.Display.Dmy && calc.Display.User && calc.Display.Prgm);
    }

    [Fact]
    public void TheNextKeyOnlyClearsIt()
    {
        var calc = new Calculator();
        calc.Press(Key.D7);
        calc.Press(Key.Enter);
        var before = calc.Display;
        SelfTested(calc);
        calc.Press(Key.D5);
        Assert.Equal(before, calc.Display);
        calc.Press(Key.D5);
        Assert.NotEqual(before, calc.Display);
    }

    [Fact]
    public void OnSwitchesOffFromIt()
    {
        var calc = new Calculator();
        SelfTested(calc);
        calc.Press(Key.On);
        Assert.False(calc.IsOn);
        calc.Press(Key.On);
        Assert.NotEqual(Lcd.EverythingLit(), calc.Display);
    }

    [Fact]
    public void MultiplyWithoutOnHeldIsOrdinary()
    {
        var calc = new Calculator();
        calc.Press(Key.On);
        calc.Press(Key.On);
        calc.Press(Key.Multiply);
        Assert.NotEqual(Lcd.EverythingLit(), calc.Display);
    }
}
