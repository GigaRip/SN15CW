// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN15C.Engine;

/// <summary>A function that takes no further keys: one press, or a prefix and one press.</summary>
public enum Fn
{
    Sqrt, Exp, TenX, Power, Reciprocal, Sin, Cos, Tan, Add, Subtract, Multiply, Divide,
    RollDown, Swap, SigmaPlus, RunStop,
    Pse, ClearSigma, ClearReg, Random, ToRectangular, ToHMS, ToRadians, ReIm, Frac,
    Factorial, YHat, LinearRegression, Permutations, ComplexI,
    Square, Ln, Log, Percent, DeltaPercent, Abs, Deg, Rad, Grad, XLessEqualY,
    Asin, Acos, Atan, Pi, XEqualZero, Rtn, RollUp, Round, LastX, ToPolar, ToHours,
    ToDegrees, Int, Mean, StandardDeviation, SigmaMinus, Combinations,
}

public static class Fns
{
    public static readonly IReadOnlyDictionary<Key, Fn> Plain = new Dictionary<Key, Fn>
    {
        [Key.Sqrt] = Fn.Sqrt, [Key.Ex] = Fn.Exp, [Key.Tenx] = Fn.TenX, [Key.Yx] = Fn.Power, [Key.Inv] = Fn.Reciprocal,
        [Key.Sin] = Fn.Sin, [Key.Cos] = Fn.Cos, [Key.Tan] = Fn.Tan, [Key.Add] = Fn.Add, [Key.Subtract] = Fn.Subtract,
        [Key.Multiply] = Fn.Multiply, [Key.Divide] = Fn.Divide, [Key.RollDown] = Fn.RollDown, [Key.Swap] = Fn.Swap,
        [Key.SigmaPlus] = Fn.SigmaPlus, [Key.Rs] = Fn.RunStop,
    };

    public static readonly IReadOnlyDictionary<Key, Fn> Gold = new Dictionary<Key, Fn>
    {
        [Key.Rs] = Fn.Pse, [Key.Gsb] = Fn.ClearSigma, [Key.Swap] = Fn.ClearReg, [Key.Enter] = Fn.Random,
        [Key.D1] = Fn.ToRectangular, [Key.D2] = Fn.ToHMS, [Key.D3] = Fn.ToRadians, [Key.Subtract] = Fn.ReIm,
        [Key.Sto] = Fn.Frac, [Key.D0] = Fn.Factorial, [Key.Dot] = Fn.YHat, [Key.SigmaPlus] = Fn.LinearRegression,
        [Key.Add] = Fn.Permutations, [Key.Tan] = Fn.ComplexI,
    };

    public static readonly IReadOnlyDictionary<Key, Fn> Blue = new Dictionary<Key, Fn>
    {
        [Key.Sqrt] = Fn.Square, [Key.Ex] = Fn.Ln, [Key.Tenx] = Fn.Log, [Key.Yx] = Fn.Percent,
        [Key.Inv] = Fn.DeltaPercent, [Key.Chs] = Fn.Abs, [Key.D7] = Fn.Deg, [Key.D8] = Fn.Rad, [Key.D9] = Fn.Grad,
        [Key.Divide] = Fn.XLessEqualY, [Key.Sin] = Fn.Asin, [Key.Cos] = Fn.Acos, [Key.Tan] = Fn.Atan,
        [Key.Eex] = Fn.Pi, [Key.Multiply] = Fn.XEqualZero, [Key.Gsb] = Fn.Rtn, [Key.RollDown] = Fn.RollUp,
        [Key.Swap] = Fn.Round, [Key.Enter] = Fn.LastX, [Key.D1] = Fn.ToPolar, [Key.D2] = Fn.ToHours,
        [Key.D3] = Fn.ToDegrees, [Key.Sto] = Fn.Int, [Key.D0] = Fn.Mean, [Key.Dot] = Fn.StandardDeviation,
        [Key.SigmaPlus] = Fn.SigmaMinus, [Key.Add] = Fn.Combinations,
    };

    private static readonly Dictionary<Fn, string[]> AllCodes = MakeCodes();

    private static Dictionary<Fn, string[]> MakeCodes()
    {
        var codes = new Dictionary<Fn, string[]>();
        foreach (var (key, fn) in Plain) codes[fn] = [key.Keycode()];
        foreach (var (key, fn) in Gold) codes[fn] = ["42", key.Keycode()];
        foreach (var (key, fn) in Blue) codes[fn] = ["43", key.Keycode()];
        return codes;
    }

    public static string[] Codes(this Fn fn) => AllCodes.TryGetValue(fn, out var codes) ? codes : [];

    /// <summary>The functions that leave stack lift as it was.</summary>
    public static bool IsNeutral(this Fn fn) =>
        fn is Fn.Deg or Fn.Rad or Fn.Grad or Fn.RunStop or Fn.Pse or Fn.ClearReg or Fn.ClearSigma;
}

public enum RegisterKind
{
    /// <summary>R0 to R9, and R.0 to R.9 as 10 to 19.</summary>
    Direct,
    /// <summary>The Index register itself.</summary>
    Index,
    /// <summary>The register, or matrix, that the Index register points to.</summary>
    Indirect,
    /// <summary>The element of matrix A to E that R0 and R1 point to.</summary>
    Matrix,
}

/// <summary>How a storage instruction names where the number is kept.</summary>
/// <param name="Kind">Which kind of place.</param>
/// <param name="Number">The register's number, or 0 to 4 for the matrix.</param>
public readonly record struct Register(RegisterKind Kind, int Number = 0)
{
    public static Register Direct(int number) => new(RegisterKind.Direct, number);
    public static readonly Register Index = new(RegisterKind.Index);
    public static readonly Register Indirect = new(RegisterKind.Indirect);
    public static Register Matrix(int index) => new(RegisterKind.Matrix, index);

    public string Code => Kind switch
    {
        RegisterKind.Direct => Op.DigitCode(Number),
        RegisterKind.Index => "25",
        RegisterKind.Indirect => "24",
        _ => (11 + Number).ToString(),
    };
}

public enum DimensionKind
{
    Matrix,
    /// <summary>The matrix whose descriptor is in the Index register.</summary>
    Index,
    /// <summary>DIM (i): the number of data storage registers.</summary>
    Registers,
}

/// <summary>What DIM and RCL DIM are applied to.</summary>
/// <param name="Kind">Which kind of thing.</param>
/// <param name="Number">0 to 4 for the matrix.</param>
public readonly record struct Dimension(DimensionKind Kind, int Number = 0)
{
    public static Dimension Matrix(int index) => new(DimensionKind.Matrix, index);
    public static readonly Dimension Index = new(DimensionKind.Index);
    public static readonly Dimension Registers = new(DimensionKind.Registers);

    public string Code => Kind switch
    {
        DimensionKind.Matrix => (11 + Number).ToString(),
        DimensionKind.Index => "25",
        _ => "24",
    };
}

public enum Arithmetic
{
    Add, Subtract, Multiply, Divide,
}

public static class Arithmetics
{
    public static string Code(this Arithmetic arithmetic) => arithmetic switch
    {
        Arithmetic.Add => "40",
        Arithmetic.Subtract => "30",
        Arithmetic.Multiply => "20",
        _ => "10",
    };
}

public enum Trig
{
    Sin, Cos, Tan,
}

public static class Trigs
{
    public static string Code(this Trig trig) => trig switch
    {
        Trig.Sin => "23",
        Trig.Cos => "24",
        _ => "25",
    };
}

public enum OpKind
{
    Digit, Dot, Eex, Chs, Enter, Clx,
    Fn,
    Sto, Rcl,
    /// <summary>STO g and RCL g: the element whose row and column are in Y and X. No argument is the matrix in the Index register.</summary>
    StoElement, RclElement,
    StoMatrix, RclMatrix,
    StoResult, RclResult, StoRandom, RclRandom, RclSigma,
    Dim, RclDim,
    Exchange, Dse, Isg,
    Display,
    SetFlag, ClearFlag, TestFlag,
    Test,
    Matrix,
    Result,
    Label, Gto, Gsb,
    Solve, Integrate,
    Hyperbolic, InverseHyperbolic,
    // The rest cannot be recorded in a program.
    Backspace, GotoLine, Sst, Bst, ProgramMode, ClearProgram, ClearPrefix, Memory, User, Imaginary,
}

/// <summary>What the keys pressed so far amount to.</summary>
public enum ParseKind
{
    Incomplete, Invalid, Op,
}

/// <summary>
/// One whole instruction, decoded from the keys that make it up.
///
/// Labels are numbered 0–9, then 10–19 for .0 to .9, then 20–24 for A to E, the same
/// numbering the Index register uses for indirect branching. Where an instruction can
/// take its number from the Index register instead, <see cref="Arg"/> is null.
/// </summary>
/// <param name="Kind">Which instruction.</param>
/// <param name="Arg">The digit, matrix, flag, test, label, number of places or line it names.</param>
/// <param name="Arith">The storage arithmetic of a STO or RCL.</param>
/// <param name="Fn">The function of an <see cref="OpKind.Fn"/>.</param>
/// <param name="Register">The register of a STO, RCL, x exchange, DSE or ISG.</param>
/// <param name="Dimension">What a DIM or RCL DIM is applied to.</param>
/// <param name="Format">The display format of an <see cref="OpKind.Display"/>.</param>
/// <param name="Trig">The function of a HYP or HYP⁻¹.</param>
public readonly record struct Op(
    OpKind Kind, int? Arg = null, Arithmetic? Arith = null, Fn Fn = default, Register Register = default,
    Dimension Dimension = default, DecimalFloat.Format Format = default, Trig Trig = default)
{
    public static Op Digit(int digit) => new(OpKind.Digit, digit);
    public static Op OfFn(Fn fn) => new(OpKind.Fn, Fn: fn);
    public static Op Sto(Register register, Arithmetic? arithmetic = null) =>
        new(OpKind.Sto, Arith: arithmetic, Register: register);
    public static Op Rcl(Register register, Arithmetic? arithmetic = null) =>
        new(OpKind.Rcl, Arith: arithmetic, Register: register);
    public static Op StoElement(int? matrix) => new(OpKind.StoElement, matrix);
    public static Op RclElement(int? matrix) => new(OpKind.RclElement, matrix);
    public static Op StoMatrix(int matrix) => new(OpKind.StoMatrix, matrix);
    public static Op RclMatrix(int matrix) => new(OpKind.RclMatrix, matrix);
    public static Op Dim(Dimension dimension) => new(OpKind.Dim, Dimension: dimension);
    public static Op RclDim(Dimension dimension) => new(OpKind.RclDim, Dimension: dimension);
    public static Op Exchange(Register register) => new(OpKind.Exchange, Register: register);
    public static Op Dse(Register register) => new(OpKind.Dse, Register: register);
    public static Op Isg(Register register) => new(OpKind.Isg, Register: register);
    public static Op Display(DecimalFloat.Format format, int? places) => new(OpKind.Display, places, Format: format);
    public static Op SetFlag(int? flag) => new(OpKind.SetFlag, flag);
    public static Op ClearFlag(int? flag) => new(OpKind.ClearFlag, flag);
    public static Op TestFlag(int? flag) => new(OpKind.TestFlag, flag);
    public static Op Test(int test) => new(OpKind.Test, test);
    public static Op Matrix(int function) => new(OpKind.Matrix, function);
    public static Op Result(int matrix) => new(OpKind.Result, matrix);
    public static Op Label(int label) => new(OpKind.Label, label);
    public static Op Gto(int? label) => new(OpKind.Gto, label);
    public static Op Gsb(int? label) => new(OpKind.Gsb, label);
    public static Op Solve(int label) => new(OpKind.Solve, label);
    public static Op Integrate(int label) => new(OpKind.Integrate, label);
    public static Op Hyperbolic(Trig trig) => new(OpKind.Hyperbolic, Trig: trig);
    public static Op InverseHyperbolic(Trig trig) => new(OpKind.InverseHyperbolic, Trig: trig);
    public static Op GotoLine(int line) => new(OpKind.GotoLine, line);
    public static Op Of(OpKind kind) => new(kind);

    public bool IsFn(Fn fn) => Kind == OpKind.Fn && Fn == fn;

    public bool IsProgrammable => Kind switch
    {
        OpKind.Backspace or OpKind.GotoLine or OpKind.Sst or OpKind.Bst or OpKind.ProgramMode or OpKind.ClearProgram
            or OpKind.ClearPrefix or OpKind.Memory or OpKind.User or OpKind.Imaginary => false,
        _ => true,
    };

    /// <summary>True for the instructions that leave stack lift as it was.</summary>
    public bool IsNeutral => Kind switch
    {
        OpKind.Fn => Fn.IsNeutral(),
        OpKind.Display => true,
        _ => false,
    };

    /// <summary>True for the matrix-element instructions that step R0 and R1 in User mode.</summary>
    public bool StepsInUserMode =>
        Kind is OpKind.Sto or OpKind.Rcl && Arith == null
        && Register.Kind is RegisterKind.Matrix or RegisterKind.Indirect;

    // ---- Decoding keys ----

    private static (ParseKind, Op) Incomplete => (ParseKind.Incomplete, default);
    private static (ParseKind, Op) Invalid => (ParseKind.Invalid, default);
    private static (ParseKind, Op) Parsed(Op op) => (ParseKind.Op, op);

    /// <summary>Decides whether the keys pressed so far form a whole instruction or only the start of one.</summary>
    public static (ParseKind Kind, Op Op) Classify(IReadOnlyList<Key> keys, bool user)
    {
        var all = keys.ToArray();
        var rest = all.AsSpan(1);
        switch (all[0])
        {
            case Key.ShiftF:
                if (rest.Length == 0) return Incomplete;
                return ClassifyGold(rest[0], rest[1..], user);
            case Key.ShiftG:
                if (rest.Length == 0) return Incomplete;
                return ClassifyBlue(rest[0], rest[1..]);
            default:
                return ClassifyPlain(all[0], rest, user);
        }
    }

    private static (ParseKind, Op) ClassifyPlain(Key key, ReadOnlySpan<Key> rest, bool user)
    {
        if (key.Digit() is { } digit) return Parsed(Digit(digit));
        if (key.Letter() is { } letter && user) return Parsed(Gsb(20 + letter));
        switch (key)
        {
            case Key.Dot: return Parsed(Of(OpKind.Dot));
            case Key.Eex: return Parsed(Of(OpKind.Eex));
            case Key.Chs: return Parsed(Of(OpKind.Chs));
            case Key.Enter: return Parsed(Of(OpKind.Enter));
            case Key.Bsp: return Parsed(Of(OpKind.Backspace));
            case Key.Sst: return Parsed(Of(OpKind.Sst));
            case Key.Gto:
                if (rest.Length == 0) return Incomplete;
                if (rest[0] == Key.Chs)
                {
                    // GTO CHS nnn goes to a line number.
                    var line = 0;
                    foreach (var digitKey in rest[1..])
                    {
                        if (digitKey.Digit() is not { } lineDigit) return Invalid;
                        line = line * 10 + lineDigit;
                    }
                    return rest.Length == 4 ? Parsed(GotoLine(line)) : Incomplete;
                }
                if (rest[0] == Key.Tan) return Parsed(Gto(null));
                return ClassifyLabel(rest, label => Gto(label));
            case Key.Gsb:
                if (rest.Length == 0) return Incomplete;
                if (rest[0] == Key.Tan) return Parsed(Gsb(null));
                return ClassifyLabel(rest, label => Gsb(label));
            case Key.Sto:
            case Key.Rcl:
                return ClassifyStorage(key == Key.Sto, rest);
            default:
                return Fns.Plain.TryGetValue(key, out var fn) ? Parsed(OfFn(fn)) : Invalid;
        }
    }

    private static (ParseKind, Op) ClassifyStorage(bool storing, ReadOnlySpan<Key> rest)
    {
        if (rest.Length == 0) return Incomplete;
        var next = rest[0];
        var tail = rest[1..];
        switch (next)
        {
            case Key.Add:
            case Key.Subtract:
            case Key.Multiply:
            case Key.Divide:
            {
                var arithmetic = next == Key.Add ? Arithmetic.Add
                    : next == Key.Subtract ? Arithmetic.Subtract
                    : next == Key.Multiply ? Arithmetic.Multiply : Arithmetic.Divide;
                return ClassifyRegister(tail, register => storing ? Sto(register, arithmetic) : Rcl(register, arithmetic));
            }
            case Key.ShiftG:
            {
                if (tail.Length == 0) return Incomplete;
                var key = tail[0];
                if (key.Letter() is { } letter) return Parsed(storing ? StoElement(letter) : RclElement(letter));
                if (key == Key.Cos) return Parsed(storing ? StoElement(null) : RclElement(null));
                return Invalid;
            }
            case Key.Chs:
            {
                if (tail.Length == 0) return Incomplete;
                if (tail[0].Letter() is not { } letter) return Invalid;
                return Parsed(storing ? StoMatrix(letter) : RclMatrix(letter));
            }
            case Key.Eex:
                return Parsed(Of(storing ? OpKind.StoResult : OpKind.RclResult));
            case Key.Enter:
                return Parsed(Of(storing ? OpKind.StoRandom : OpKind.RclRandom));
            case Key.Sin when !storing:
                return ClassifyDimension(tail, dimension => RclDim(dimension));
            case Key.SigmaPlus when !storing:
                return Parsed(Of(OpKind.RclSigma));
            default:
                return ClassifyRegister(rest, register => storing ? Sto(register) : Rcl(register));
        }
    }

    private static (ParseKind, Op) ClassifyGold(Key key, ReadOnlySpan<Key> rest, bool user)
    {
        if (key.Letter() is { } letter)
        {
            // In User mode the gold shift gives these five keys their primary functions back.
            if (user && Fns.Plain.TryGetValue(key, out var primary)) return Parsed(OfFn(primary));
            return Parsed(Gsb(20 + letter));
        }
        switch (key)
        {
            case Key.Chs: return ClassifyDigit(rest, digit => Matrix(digit));
            case Key.D7: return ClassifyDigitOrIndex(rest, digits => Display(DecimalFloat.Format.Fix, digits));
            case Key.D8: return ClassifyDigitOrIndex(rest, digits => Display(DecimalFloat.Format.Sci, digits));
            case Key.D9: return ClassifyDigitOrIndex(rest, digits => Display(DecimalFloat.Format.Eng, digits));
            case Key.Divide: return ClassifyLabel(rest, label => Solve(label));
            case Key.Multiply: return ClassifyLabel(rest, label => Integrate(label));
            case Key.Sst: return ClassifyLabel(rest, label => Label(label));
            case Key.Gto: return ClassifyTrig(rest, trig => Hyperbolic(trig));
            case Key.Sin: return ClassifyDimension(rest, dimension => Dim(dimension));
            case Key.Cos: return Parsed(Of(OpKind.Imaginary));
            case Key.Eex:
                if (rest.Length == 0) return Incomplete;
                if (rest[0].Letter() is not { } matrix) return Invalid;
                return Parsed(Result(matrix));
            case Key.D4: return ClassifyRegister(rest, register => Exchange(register));
            case Key.D5: return ClassifyRegister(rest, register => Dse(register));
            case Key.D6: return ClassifyRegister(rest, register => Isg(register));
            case Key.RollDown: return Parsed(Of(OpKind.ClearProgram));
            case Key.Bsp: return Parsed(Of(OpKind.ClearPrefix));
            case Key.Rcl: return Parsed(Of(OpKind.User));
            default:
                return Fns.Gold.TryGetValue(key, out var fn) ? Parsed(OfFn(fn)) : Invalid;
        }
    }

    private static (ParseKind, Op) ClassifyBlue(Key key, ReadOnlySpan<Key> rest)
    {
        switch (key)
        {
            case Key.Gto: return ClassifyTrig(rest, trig => InverseHyperbolic(trig));
            case Key.D4: return ClassifyDigitOrIndex(rest, flag => SetFlag(flag));
            case Key.D5: return ClassifyDigitOrIndex(rest, flag => ClearFlag(flag));
            case Key.D6: return ClassifyDigitOrIndex(rest, flag => TestFlag(flag));
            case Key.Subtract: return ClassifyDigit(rest, test => Test(test));
            case Key.Sst: return Parsed(Of(OpKind.Bst));
            case Key.Rs: return Parsed(Of(OpKind.ProgramMode));
            case Key.Rcl: return Parsed(Of(OpKind.Memory));
            case Key.Bsp: return Parsed(Of(OpKind.Clx));
            default:
                return Fns.Blue.TryGetValue(key, out var fn) ? Parsed(OfFn(fn)) : Invalid;
        }
    }

    /// <summary>A label: a digit, a point and a digit, or a letter key.</summary>
    private static (ParseKind, Op) ClassifyLabel(ReadOnlySpan<Key> keys, Func<int, Op> make)
    {
        if (keys.Length == 0) return Incomplete;
        var key = keys[0];
        if (key.Digit() is { } digit) return Parsed(make(digit));
        if (key.Letter() is { } letter) return Parsed(make(20 + letter));
        if (key != Key.Dot) return Invalid;
        if (keys.Length < 2) return Incomplete;
        if (keys[1].Digit() is not { } second) return Invalid;
        return Parsed(make(10 + second));
    }

    /// <summary>A storage register: a digit, a point and a digit, I, (i), or a matrix's letter.</summary>
    private static (ParseKind, Op) ClassifyRegister(ReadOnlySpan<Key> keys, Func<Register, Op> make)
    {
        if (keys.Length == 0) return Incomplete;
        var key = keys[0];
        if (key.Digit() is { } digit) return Parsed(make(Register.Direct(digit)));
        if (key.Letter() is { } letter) return Parsed(make(Register.Matrix(letter)));
        if (key == Key.Tan) return Parsed(make(Register.Index));
        if (key == Key.Cos) return Parsed(make(Register.Indirect));
        if (key != Key.Dot) return Invalid;
        if (keys.Length < 2) return Incomplete;
        if (keys[1].Digit() is not { } second) return Invalid;
        return Parsed(make(Register.Direct(10 + second)));
    }

    private static (ParseKind, Op) ClassifyDimension(ReadOnlySpan<Key> keys, Func<Dimension, Op> make)
    {
        if (keys.Length == 0) return Incomplete;
        var key = keys[0];
        if (key.Letter() is { } letter) return Parsed(make(Dimension.Matrix(letter)));
        if (key == Key.Tan) return Parsed(make(Dimension.Index));
        if (key == Key.Cos) return Parsed(make(Dimension.Registers));
        return Invalid;
    }

    private static (ParseKind, Op) ClassifyDigit(ReadOnlySpan<Key> keys, Func<int, Op> make)
    {
        if (keys.Length == 0) return Incomplete;
        if (keys[0].Digit() is not { } digit) return Invalid;
        return Parsed(make(digit));
    }

    private static (ParseKind, Op) ClassifyDigitOrIndex(ReadOnlySpan<Key> keys, Func<int?, Op> make)
    {
        if (keys.Length == 0) return Incomplete;
        if (keys[0] == Key.Tan) return Parsed(make(null));
        if (keys[0].Digit() is not { } digit) return Invalid;
        return Parsed(make(digit));
    }

    private static (ParseKind, Op) ClassifyTrig(ReadOnlySpan<Key> keys, Func<Trig, Op> make)
    {
        if (keys.Length == 0) return Incomplete;
        return keys[0] switch
        {
            Key.Sin => Parsed(make(Trig.Sin)),
            Key.Cos => Parsed(make(Trig.Cos)),
            Key.Tan => Parsed(make(Trig.Tan)),
            _ => Invalid,
        };
    }

    // ---- Keycodes ----

    /// <summary>A register number or label as a keycode: <c>5</c>, or <c>.5</c> for 15.</summary>
    public static string DigitCode(int number) => number < 10 ? number.ToString() : "." + (number - 10);

    private static string LabelCode(int? label)
    {
        if (label is not { } number) return "25";
        return number >= 20 ? (11 + number - 20).ToString() : DigitCode(number);
    }

    private static string NumberCode(int? number) => number?.ToString() ?? "25";

    private static string MatrixCode(int? matrix) => matrix is { } index ? (11 + index).ToString() : "24";

    /// <summary>
    /// The keycodes shown for the instruction in Program mode. A code that begins with
    /// a point is a digit with the point in front of it.
    /// </summary>
    public string[] Codes => Kind switch
    {
        OpKind.Digit => [NumberCode(Arg)],
        OpKind.Dot => ["48"],
        OpKind.Eex => ["26"],
        OpKind.Chs => ["16"],
        OpKind.Enter => ["36"],
        OpKind.Clx => ["43", "35"],
        OpKind.Fn => Fn.Codes(),
        OpKind.Sto => Arith is { } arithmetic ? ["44", arithmetic.Code(), Register.Code] : ["44", Register.Code],
        OpKind.Rcl => Arith is { } arithmetic ? ["45", arithmetic.Code(), Register.Code] : ["45", Register.Code],
        OpKind.StoElement => ["44", "43", MatrixCode(Arg)],
        OpKind.RclElement => ["45", "43", MatrixCode(Arg)],
        OpKind.StoMatrix => ["44", "16", MatrixCode(Arg)],
        OpKind.RclMatrix => ["45", "16", MatrixCode(Arg)],
        OpKind.StoResult => ["44", "26"],
        OpKind.RclResult => ["45", "26"],
        OpKind.StoRandom => ["44", "36"],
        OpKind.RclRandom => ["45", "36"],
        OpKind.RclSigma => ["45", "49"],
        OpKind.Dim => ["42", "23", Dimension.Code],
        OpKind.RclDim => ["45", "23", Dimension.Code],
        OpKind.Exchange => ["42", "4", Register.Code],
        OpKind.Dse => ["42", "5", Register.Code],
        OpKind.Isg => ["42", "6", Register.Code],
        OpKind.Display =>
        [
            "42", Format == DecimalFloat.Format.Fix ? "7" : Format == DecimalFloat.Format.Sci ? "8" : "9",
            NumberCode(Arg),
        ],
        OpKind.SetFlag => ["43", "4", NumberCode(Arg)],
        OpKind.ClearFlag => ["43", "5", NumberCode(Arg)],
        OpKind.TestFlag => ["43", "6", NumberCode(Arg)],
        OpKind.Test => ["43", "30", NumberCode(Arg)],
        OpKind.Matrix => ["42", "16", NumberCode(Arg)],
        OpKind.Result => ["42", "26", MatrixCode(Arg)],
        OpKind.Label => ["42", "21", LabelCode(Arg)],
        OpKind.Gto => ["22", LabelCode(Arg)],
        OpKind.Gsb => ["32", LabelCode(Arg)],
        OpKind.Solve => ["42", "10", LabelCode(Arg)],
        OpKind.Integrate => ["42", "20", LabelCode(Arg)],
        OpKind.Hyperbolic => ["42", "22", Trig.Code()],
        OpKind.InverseHyperbolic => ["43", "22", Trig.Code()],
        _ => [],
    };

    /// <summary>Bytes of program memory the instruction takes: one, except for those the handbook lists as two.</summary>
    public int ByteCount(bool user)
    {
        switch (Kind)
        {
            case OpKind.Label:
            case OpKind.Gto when Arg != null:
            case OpKind.Gsb when Arg != null:
                return Arg is >= 10 and <= 19 ? 2 : 1;
            case OpKind.SetFlag:
            case OpKind.ClearFlag:
            case OpKind.TestFlag:
            case OpKind.Display:
            case OpKind.Solve:
            case OpKind.Integrate:
            case OpKind.Matrix:
            case OpKind.StoMatrix:
                return 2;
            case OpKind.Exchange:
            case OpKind.Dse:
            case OpKind.Isg:
                if (Register.Kind == RegisterKind.Direct) return Register.Number < 2 ? 1 : 2;
                return Register.Kind == RegisterKind.Matrix ? 2 : 1;
            case OpKind.Sto when Arith != null:
            case OpKind.Rcl when Arith != null:
                return 2;
            case OpKind.Sto:
            case OpKind.Rcl:
                if (Register.Kind is RegisterKind.Matrix or RegisterKind.Indirect) return user ? 2 : 1;
                return 1;
            case OpKind.StoElement when Arg == null:
            case OpKind.RclElement when Arg == null:
                return 2;
            default:
                return 1;
        }
    }
}
