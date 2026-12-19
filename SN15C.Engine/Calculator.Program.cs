// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN15C.Engine;

/// <summary>Keystroke programming: memory, editing, and execution.</summary>
public sealed partial class Calculator
{
    /// <summary>Return-stack entries marking where SOLVE and ∫ called the function they work on.</summary>
    public const int SolveMarker = -1;
    public const int IntegrateMarker = -2;

    // ---- Memory allocation ----

    public int ProgramBytes => Program.Sum(instruction => instruction.Op.ByteCount(instruction.User));

    /// <summary>Program lines take registers from the common pool seven bytes at a time.</summary>
    public int ProgramRegisters => (ProgramBytes + 6) / 7;

    public int MatrixElements => Matrices.Sum(matrix => matrix.Elements.Length);

    /// <summary>Registers taken for the time being by SOLVE and ∫: 5, or 23 with ∫ under way.</summary>
    private int AdvancedRegisters => Integrate != null ? 23 : (Solve != null ? 5 : 0);

    /// <summary>
    /// Registers in the common pool not yet given to programs, matrices, the imaginary
    /// stack, or SOLVE and ∫.
    /// </summary>
    public int UncommittedRegisters =>
        65 - DataRegisters - ProgramRegisters - MatrixElements - (ComplexMode ? 5 : 0) - AdvancedRegisters;

    /// <summary>
    /// The MEM display, <c>dd uu pp-b</c>: the highest data register, the uncommitted registers,
    /// the registers holding program lines, and the bytes left before another is taken.
    /// </summary>
    public string MemoryText
    {
        get
        {
            static string Pad(int number) => (number < 10 ? " " : "") + number;
            return $"{Pad(DataRegisters)} {Pad(UncommittedRegisters)} {Pad(ProgramRegisters)}-{ProgramRegisters * 7 - ProgramBytes}";
        }
    }

    // ---- Program mode: keying in and editing ----

    /// <summary>Records an instruction, or carries out one of the functions that edit the program.</summary>
    private bool ProgramEntry(Op op)
    {
        switch (op.Kind)
        {
            case OpKind.ProgramMode:
                ProgramMode = false;
                break;
            case OpKind.Sst:
                Pc = Pc >= Program.Count ? 0 : Pc + 1;
                break;
            case OpKind.Bst:
                Pc = Pc == 0 ? Program.Count : Pc - 1;
                break;
            case OpKind.Backspace:
                if (Pc > 0)
                {
                    Program.RemoveAt(Pc - 1);
                    Pc -= 1;
                }
                break;
            case OpKind.ClearProgram:
                Program = [];
                ResetProgramPosition();
                break;
            case OpKind.GotoLine:
                if (op.Arg <= Program.Count)
                {
                    // GTO drops pending returns in Program mode too.
                    ResetProgramPosition();
                    Pc = op.Arg!.Value;
                }
                else
                {
                    Error = 4;
                }
                break;
            case OpKind.Memory:
                Transient = TransientDisplay.OfText(MemoryText);
                break;
            case OpKind.User:
                UserMode = !UserMode;
                break;
            case OpKind.ClearPrefix:
            case OpKind.Imaginary:
                break;
            default:
            {
                var instruction = new Instruction(op, UserMode && op.StepsInUserMode);
                // A line that needs another register from the pool can't go in when none is left.
                var bytes = ProgramBytes + op.ByteCount(instruction.User);
                if (!((bytes + 6) / 7 - ProgramRegisters <= UncommittedRegisters))
                {
                    Error = 4;
                    return true;
                }
                // New lines go in after the one on display, which then becomes the new line.
                Program.Insert(Pc, instruction);
                Pc += 1;
                break;
            }
        }
        return true;
    }

    // ---- Execution ----

    /// <summary>
    /// Runs the program until it stops. The app steps the program itself so it
    /// can show progress; this is for tests and anything else that wants the result.
    /// </summary>
    public void Run(int maxSteps = 5_000_000)
    {
        var steps = 0;
        while (Running && steps < maxSteps)
        {
            if (Pausing) Pausing = false;
            Step();
            steps += 1;
        }
    }

    /// <summary>Executes the instruction on the current line and moves to the next.</summary>
    public void Step()
    {
        Pausing = false;
        if (Pc == 0) Pc = 1;
        var line = Pc;
        try
        {
            if (!(Pc <= Program.Count))
            {
                // The end of memory acts as RTN, and like RTN it ends a number being keyed in
                // and enables stack lift.
                EndEntry();
                EnableLift();
                ReturnFromSubroutine();
                return;
            }
            Pc += 1;
            var instruction = Program[line - 1];
            Perform(instruction.Op, inProgram: true, user: instruction.User);
        }
        catch (CalcError failure)
        {
            Error = failure.Code;
        }
        catch (EngineException)
        {
        }
        if (Error != null)
        {
            // Stop on the line that failed so it can be inspected in Program mode.
            Pc = Math.Min(line, Program.Count);
            Running = false;
            Entering = false;
        }
        // Stopped past the last line, the program is at the end of memory: line 000.
        if (!Running && Pc > Program.Count) Pc = 0;
    }

    /// <summary>
    /// RTN: back to the line after the GSB, or to SOLVE or ∫ if they made the call. With
    /// nothing to return to, the program stops at line 000.
    /// </summary>
    private void ReturnFromSubroutine()
    {
        if (ReturnStack.Count == 0)
        {
            Pc = 0;
            Running = false;
            return;
        }
        var line = ReturnStack[^1];
        ReturnStack.RemoveAt(ReturnStack.Count - 1);
        switch (line)
        {
            case SolveMarker:
                SolveReturned();
                break;
            case IntegrateMarker:
                IntegrateReturned();
                break;
            default:
                Pc = line;
                break;
        }
    }

    /// <summary>
    /// The line a GTO or GSB goes to. Null takes it from the Index register: a label
    /// if the number there is positive, a line number if it is negative, and the label
    /// of the same letter if it holds a matrix descriptor.
    /// </summary>
    public int Target(int? label)
    {
        if (label is { } named) return FindLabel(named);
        if (IndexRegister.Matrix is { } matrix) return FindLabel(20 + matrix);
        if (NumberIn(IndexRegister).IntegerValue is not { } number) throw new CalcError(4);
        if (number < 0)
        {
            if (!(-number <= Program.Count)) throw new CalcError(4);
            return (int)-number;
        }
        if (!(number <= 24)) throw new CalcError(4);
        return FindLabel((int)number);
    }

    /// <summary>Searches downward from the current line, wrapping at the end of memory, for a label.</summary>
    public int FindLabel(int label)
    {
        var count = Program.Count;
        var sought = Op.Label(label);
        for (var offset = 0; offset < count; offset++)
        {
            var line = (Math.Max(Pc, 1) - 1 + offset) % count + 1;
            if (Program[line - 1].Op == sought) return line;
        }
        throw new CalcError(4);
    }

    /// <summary>Calls the function SOLVE or ∫ is working on, with the stack filled with <paramref name="argument"/>.</summary>
    private void Call(int line, DecimalFloat argument, int marker)
    {
        var value = Value.OfNumber(argument);
        X = value;
        Y = value;
        Z = value;
        T = value;
        Xi = DecimalFloat.Zero;
        Yi = DecimalFloat.Zero;
        Zi = DecimalFloat.Zero;
        Ti = DecimalFloat.Zero;
        ReturnStack.Add(marker);
        Pc = line;
        Running = true;
        EnableLift();
    }

    // ---- SOLVE ----

    /// <summary>
    /// A search for a root in progress, done the way the HP-15C's own firmware does it,
    /// step for step and digit for digit. The function is called once for each sample;
    /// the state here is what carries the search from one call to the next.
    /// </summary>
    public sealed class SolveState
    {
        public int Line;
        /// <summary>The line to carry on from, and whether the search was started from the keyboard.</summary>
        public int Resume;
        public bool FromKeyboard;
        /// <summary>The sample being taken.</summary>
        public DecimalFloat Sample;
        /// <summary>
        /// The newest point kept and the function's value there. Until the function is
        /// seen to change sign this is the best point so far.
        /// </summary>
        public DecimalFloat Near;
        public DecimalFloat NearValue = DecimalFloat.Zero;
        /// <summary>The other point and its value. Zero for the value means there is none yet.</summary>
        public DecimalFloat Far;
        public DecimalFloat FarValue = DecimalFloat.Zero;
        /// <summary>How many more samples may fail to improve before the search gives up.</summary>
        public int Allowance = 3;
        /// <summary>
        /// Whether two samples of opposite sign are known, and whether the far value
        /// has been replaced by an estimate.
        /// </summary>
        public bool Bracketed;
        public bool Bent;

        public SolveState Clone() => (SolveState)MemberwiseClone();
    }

    private enum SolveOutcome
    {
        Sample, Root, ExactRoot, NoRoot,
    }

    /// <summary>SOLVE: the two initial guesses are in X and Y.</summary>
    private void BeginSolve(int label, bool inProgram)
    {
        if (Solve != null) throw new CalcError(7);
        var first = NumberIn(Y);
        var second = NumberIn(X);
        var line = FindLabel(label);
        if (!(UncommittedRegisters >= (Integrate == null ? 5 : 0))) throw new CalcError(10);
        if (first == second)
        {
            // Equal guesses are parted at the seventh digit.
            if (first.IsZero) first = new DecimalFloat(false, 1_000_000_000, -7);
            else if (first.Mantissa / 1000 % 10 == 9) first = first with { Mantissa = first.Mantissa - 1000 };
            else first = first with { Mantissa = first.Mantissa + 1000 };
        }
        Solve = new SolveState
        {
            Line = line, Resume = Pc, FromKeyboard = !inProgram, Sample = first, Near = first, Far = second,
        };
        Call(line, first, SolveMarker);
    }

    /// <summary>
    /// The function has returned its value for the sample asked for: decide on the next
    /// sample, or finish.
    /// </summary>
    private void SolveReturned()
    {
        if (Solve == null) return;
        var state = Solve.Clone();
        DecimalFloat value;
        try
        {
            value = NumberIn(X);
        }
        catch (CalcError)
        {
            Solve = null;
            throw;
        }
        var outcome = Advance(state, value);
        if (outcome == SolveOutcome.Sample)
        {
            Solve = state;
            Call(state.Line, state.Sample, SolveMarker);
            return;
        }
        // The root is left in X, the other point in Y and the function's value in Z; T
        // keeps what the function left in Y. With no root found, the keyboard shows
        // Error 8 and a program skips its next line.
        Solve = null;
        T = Y;
        Ti = Yi;
        if (outcome == SolveOutcome.ExactRoot)
        {
            X = Value.OfNumber(state.Sample);
            Y = Value.OfNumber(state.Sample);
            Z = Value.OfNumber(DecimalFloat.Zero);
        }
        else
        {
            X = Value.OfNumber(state.Near);
            Y = Value.OfNumber(state.Far);
            Z = Value.OfNumber(state.NearValue);
        }
        Xi = DecimalFloat.Zero;
        Yi = DecimalFloat.Zero;
        Zi = DecimalFloat.Zero;
        EnableLift();
        Pc = state.Resume;
        if (state.FromKeyboard)
        {
            Running = false;
            if (outcome == SolveOutcome.NoRoot) Error = 8;
        }
        else if (outcome == SolveOutcome.NoRoot)
        {
            Pc += 1;
        }
    }

    private static readonly Extended OnePlus = new(new DecimalFloat(false, 1_000_000_001, 0));
    private static readonly Extended OneMinus = new(new DecimalFloat(false, 9_999_999_999, -1));
    private static readonly Extended ExtendedOne = new(DecimalFloat.One);
    private static readonly Extended Half = new(new DecimalFloat(false, 5_000_000_000, -1));
    private static readonly Extended Hundred = new(DecimalFloat.FromInt(100));
    private static readonly Extended Thousand = new(DecimalFloat.FromInt(1000));
    private static readonly Extended Thousandth = new(new DecimalFloat(false, 1_000_000_000, -3));

    /// <summary>
    /// Takes the search one sample further. Sums, products and quotients carry thirteen
    /// digits; what is kept is rounded to ten.
    /// </summary>
    private static SolveOutcome Advance(SolveState state, DecimalFloat value)
    {
        var fresh = false;
        if (value.IsZero) return SolveOutcome.ExactRoot;
        if (!state.Bracketed)
        {
            if (state.NearValue.IsZero)
            {
                // The first sample: take the other guess next.
                state.NearValue = value;
                state.FarValue = DecimalFloat.Zero;
                state.Sample = state.Far;
                return SolveOutcome.Sample;
            }
            if (value.Negative != state.NearValue.Negative)
            {
                state.Bracketed = true;
                fresh = true;
            }
            else
            {
                if (DecimalFloat.Compare(value.Magnitude, state.NearValue.Magnitude) < 0)
                {
                    if (!state.FarValue.IsZero) state.Allowance = Math.Min(state.Allowance + 1, 3);
                    state.FarValue = state.NearValue;
                    state.Far = state.Near;
                    state.Near = state.Sample;
                    state.NearValue = value;
                }
                else if (state.FarValue.IsZero)
                {
                    state.FarValue = value;
                }
                else
                {
                    return Turn(state, value);
                }
                return Secant(state);
            }
        }
        else if (value.Negative != state.NearValue.Negative)
        {
            fresh = true;
        }
        else
        {
            Bend(state, value);
        }

        while (true)
        {
            if (fresh)
            {
                state.FarValue = state.NearValue;
                state.Far = state.Near;
                state.Bent = false;
            }
            state.NearValue = value;
            state.Near = state.Sample;
            var near = new Extended(state.Near);
            var span = near - new Extended(state.Far);
            var ratio = new Extended(state.FarValue) / new Extended(state.NearValue) - OnePlus;
            // The ratio is never zero: it is one value over another of the opposite sign.
            var move = (span / ratio).RoundedToTen;
            state.Sample = (move + near).Rounded;
            if (state.Sample == state.Near)
            {
                // The step is too small to show: move one unit in the last digit instead.
                state.Sample = Neighbour(state.Near, upward: !(new Extended(state.Far) - near).Negative);
                if (state.Sample == state.Far) return SolveOutcome.Root;
            }
            if (state.Sample == state.Far && !state.Bent)
            {
                value = state.FarValue;
                fresh = true;
                continue;
            }
            return SolveOutcome.Sample;
        }
    }

    /// <summary>
    /// The secant through the two points kept, taken no more than a hundred times their
    /// distance and then a little further.
    /// </summary>
    private static SolveOutcome Secant(SolveState state)
    {
        var nearValue = new Extended(state.NearValue);
        var near = new Extended(state.Near);
        var difference = new Extended(state.FarValue) - nearValue;
        var factor = Hundred;
        if (!difference.RoundedToTen.IsZero)
        {
            var slope = new Extended(((nearValue * OnePlus) / difference).Rounded);
            if ((slope - Hundred).RoundedToTen.Negative) factor = slope;
        }
        var span = near - new Extended(state.Far);
        var next = factor * span + near;
        next = next * (span.Negative == next.Negative ? OnePlus : OneMinus);
        state.Sample = next.Rounded;
        if (state.Sample == state.Near)
        {
            state.Sample = (span + near).Rounded;
            if (state.Sample == state.Near) return SolveOutcome.NoRoot;
        }
        return SolveOutcome.Sample;
    }

    /// <summary>
    /// A sample that is no better than the best: unless too many have failed, go to the
    /// turning point of the parabola through the three points.
    /// </summary>
    private static SolveOutcome Turn(SolveState state, DecimalFloat value)
    {
        if (state.Allowance == 0) return SolveOutcome.NoRoot;
        state.Allowance -= 1;
        Extended sample = new(state.Sample), near = new(state.Near), far = new(state.Far);
        var nearValue = new Extended(state.NearValue);
        var reach = sample - near;
        var farSpan = far - near;
        var farGap = sample - far;
        // Coincident points cannot happen with samples that differ, but a zero divisor
        // must not be divided by.
        if (reach.IsZero || farSpan.IsZero || farGap.IsZero) return SolveOutcome.NoRoot;
        var newSlope = (new Extended(value) - nearValue) / reach;
        var oldSlope = (new Extended(state.FarValue) - nearValue) / farSpan;
        var curve = (newSlope - oldSlope) / farGap;
        var width = curve.IsZero ? reach : reach - newSlope / curve;
        state.Far = (width * Half + near).Rounded;
        if (state.Far == state.Near)
        {
            state.Far = (reach * Half + near).Rounded;
            if (state.Far == state.Near)
            {
                state.Far = state.Sample;
                return SolveOutcome.NoRoot;
            }
        }
        if (state.Far == state.Sample) return SolveOutcome.NoRoot;
        state.FarValue = DecimalFloat.Zero;
        state.Sample = state.Far;
        return SolveOutcome.Sample;
    }

    /// <summary>
    /// A sample on the same side of the root as the last one: the value kept for the far
    /// end is replaced by one on the line through the two newest points, held between a
    /// thousandth and a thousand times the new value.
    /// </summary>
    private static void Bend(SolveState state, DecimalFloat value)
    {
        var sample = new Extended(state.Sample);
        var @new = new Extended(value);
        var opposite = @new.Negated;
        var limit = (opposite * Thousand).Rounded;
        state.Bent = true;
        var gap = sample - new Extended(state.Near);
        if (gap.IsZero)
        {
            state.FarValue = limit;
            return;
        }
        var rise = new Extended(state.NearValue) / @new - ExtendedOne;
        var quotient = (rise * (new Extended(state.Far) - sample)) / gap;
        var scale = (new Extended(quotient.Rounded) - ExtendedOne).RoundedToTen;
        if ((scale - Thousandth).RoundedToTen.Negative)
        {
            scale = scale with { Negative = false };
            var eased = (scale + Thousandth) / (scale + ExtendedOne);
            state.FarValue = (eased - Thousand).RoundedToTen.Negative ? (eased * opposite).Rounded : limit;
        }
        else if ((scale - Thousand).RoundedToTen.Negative)
        {
            state.FarValue = (scale * opposite).Rounded;
        }
        else
        {
            state.FarValue = limit;
        }
    }

    /// <summary>The ten-digit number next to <paramref name="value"/>, above it or below it.</summary>
    private static DecimalFloat Neighbour(DecimalFloat value, bool upward)
    {
        if (value.IsZero) return new DecimalFloat(!upward, 1_000_000_000, -99);
        var mantissa = value.Mantissa;
        var exponent = value.Exponent;
        if (upward != value.Negative)
        {
            mantissa += 1;
            if (mantissa == 10_000_000_000)
            {
                mantissa = 1_000_000_000;
                exponent += 1;
            }
        }
        else if (mantissa == 1_000_000_000)
        {
            mantissa = 9_999_999_999;
            exponent -= 1;
        }
        else
        {
            mantissa -= 1;
        }
        if (exponent > 99) return new DecimalFloat(value.Negative, 9_999_999_999, 99);
        if (exponent < -99) return DecimalFloat.Zero;
        return new DecimalFloat(value.Negative, mantissa, exponent);
    }

    // ---- Integration ----

    /// <summary>
    /// An integration in progress, done the way the HP-15C's own firmware does it, step
    /// for step and digit for digit. The interval is sampled in pairs that close in on its
    /// ends, each level doubling the count, and the levels are extrapolated in a Romberg
    /// table. What is worked on is the function's mean value; the width of the interval is
    /// multiplied in at the end. As with SOLVE, the state carries the work from one call of
    /// the function to the next.
    /// </summary>
    public sealed class IntegrateState
    {
        public int Line;
        public int Resume;
        public bool FromKeyboard;
        public DecimalFloat Lower;
        public DecimalFloat Upper;
        /// <summary>
        /// Which sample is awaited: 0 for the one at the middle, then 1 and 2 for the two
        /// of a pair.
        /// </summary>
        public int Awaiting;
        /// <summary>The mean value so far, what was lost in rounding it, and its uncertainty.</summary>
        public Extended Estimate = Extended.Zero;
        public Extended Correction = Extended.Zero;
        public Extended Uncertainty = Extended.Zero;
        /// <summary>Twice the number of pairs in the level, and the odd number of the pair.</summary>
        public Extended Count = Extended.Zero;
        public Extended Pair = Extended.Zero;
        /// <summary>The level's weighted sums of the function's values and of their uncertainties.</summary>
        public Extended Sum = Extended.Zero;
        public Extended UncertaintySum = Extended.Zero;
        /// <summary>The second sample point of the pair, and what the first one gave.</summary>
        public DecimalFloat Second = DecimalFloat.Zero;
        public Extended FirstValue = Extended.Zero;
        public Extended FirstUncertainty = Extended.Zero;
        /// <summary>The Romberg table's corrections from the level before, and the level's number.</summary>
        public Extended[] Table = new Extended[7];
        public int Level;
        /// <summary>The integral as the level before left it, which each sample puts in LAST X.</summary>
        public DecimalFloat Current = DecimalFloat.Zero;

        public IntegrateState Clone()
        {
            var copy = (IntegrateState)MemberwiseClone();
            copy.Table = (Extended[])Table.Clone();
            return copy;
        }
    }

    private static readonly Extended Quarter = new(new DecimalFloat(false, 2_500_000_000, -1));
    private static readonly Extended Two = new(DecimalFloat.FromInt(2));
    private static readonly Extended Three = new(DecimalFloat.FromInt(3));
    private static readonly Extended Four = new(DecimalFloat.FromInt(4));
    private static readonly Extended MinusOne = new(DecimalFloat.FromInt(-1));
    private static readonly Extended MinusOneAndAHalf = new(new DecimalFloat(true, 1_500_000_000, 0));

    /// <summary>∫: the lower limit is in Y and the upper limit in X.</summary>
    private void BeginIntegrate(int label, bool inProgram)
    {
        if (Integrate != null) throw new CalcError(7);
        DecimalFloat lower = NumberIn(Y), upper = NumberIn(X);
        var line = FindLabel(label);
        if (!(UncommittedRegisters >= (Solve == null ? 23 : 18))) throw new CalcError(10);
        var state = new IntegrateState
        {
            Line = line, Resume = Pc, FromKeyboard = !inProgram, Lower = lower, Upper = upper,
        };
        var low = new Extended(lower);
        var span = new Extended(upper) - low;
        if (span.IsZero)
        {
            FinishIntegrate(state, (DecimalFloat.Zero, false), (DecimalFloat.Zero, false));
            return;
        }
        Integrate = state;
        LastX = Value.OfNumber(DecimalFloat.Zero);
        LastXi = DecimalFloat.Zero;
        Call(line, (span * Half + low).Rounded, IntegrateMarker);
    }

    /// <summary>
    /// How uncertain a value of the function is taken to be: half a unit in the last
    /// digit the display format shows.
    /// </summary>
    private Extended UncertaintyOf(Extended value)
    {
        var size = value.IsZero ? -99 : value.Exponent;
        int exponent;
        if (Format != DecimalFloat.Format.Fix) exponent = size - Places - 1;
        else if (size + Places - 9 < 0) exponent = -(Places + 1);
        else exponent = size - 10;
        return new Extended(false, 5_000_000_000_000, exponent);
    }

    private void IntegrateReturned()
    {
        if (Integrate == null) return;
        var state = Integrate.Clone();
        Extended value;
        try
        {
            value = new Extended(NumberIn(X));
        }
        catch (CalcError)
        {
            Integrate = null;
            throw;
        }
        var size = UncertaintyOf(value);
        switch (state.Awaiting)
        {
            case 0:
                state.Estimate = value;
                state.Uncertainty = size;
                state.Count = Two;
                BeginLevel(state);
                break;
            case 1:
                state.FirstValue = value;
                state.FirstUncertainty = size;
                state.Awaiting = 2;
                Sample(state, state.Second);
                return;
            default:
            {
                var sizes = (size + state.FirstUncertainty).RoundedToTen;
                var position = state.Pair / state.Count;
                var weight = (position * position + MinusOne) * MinusOneAndAHalf;
                state.UncertaintySum = (weight * sizes + state.UncertaintySum).RoundedToTen;
                state.Sum = weight * (state.FirstValue + value) + state.Sum;
                state.Pair = (Two + state.Pair).RoundedToTen;
                break;
            }
        }
        while (true)
        {
            var left = state.Count - state.Pair;
            if (!left.RoundedToTen.Negative)
            {
                // The next pair, the same distance in from each end.
                Extended low = new(state.Lower), high = new(state.Upper);
                var inward = left / state.Count;
                var square = (inward * inward).RoundedToTen;
                var part = (state.Count + state.Count + state.Pair) * square;
                part = ((part / state.Count) * Quarter).RoundedToTen;
                var offset = ((high - low) * part).RoundedToTen;
                state.Second = (high - offset).Rounded;
                state.Awaiting = 1;
                Sample(state, (offset + low).Rounded);
                return;
            }
            if (EndLevel(state) is { } finished)
            {
                FinishIntegrate(state, finished.Result, finished.Uncertainty);
                return;
            }
            BeginLevel(state);
        }
    }

    /// <summary>Calls the function at a sample point, with the integral so far in LAST X.</summary>
    private void Sample(IntegrateState state, DecimalFloat point)
    {
        Integrate = state;
        LastX = Value.OfNumber(state.Current);
        LastXi = DecimalFloat.Zero;
        Call(state.Line, point, IntegrateMarker);
    }

    private static void BeginLevel(IntegrateState state)
    {
        state.Sum = Extended.Zero;
        state.UncertaintySum = Extended.Zero;
        var mean = (state.Correction + state.Estimate).RoundedToTen;
        state.Current = ((new Extended(state.Upper) - new Extended(state.Lower)) * mean).Rounded;
        state.Pair = ExtendedOne;
    }

    /// <summary>A ten-digit number times a small whole number, cut to ten digits.</summary>
    private static Extended Scaled(Extended value, ulong factor)
    {
        var exponent = value.Exponent;
        var digits = value.Mantissa / 1000 * factor;
        if (digits >= 10_000_000_000)
        {
            digits /= 10;
            exponent += 1;
        }
        return new Extended(value.Negative, digits * 1000, exponent);
    }

    /// <summary>
    /// Folds a finished level into the estimate and the Romberg table. Returns the
    /// integral and its uncertainty once the table has settled.
    /// </summary>
    private static ((DecimalFloat Value, bool Overflow) Result, (DecimalFloat Value, bool Overflow) Uncertainty)? EndLevel(
        IntegrateState state)
    {
        var half = Half;
        var count = state.Count;
        var square = (count * count.Negated).RoundedToTen;
        var levelUncertainty = (state.UncertaintySum / count).RoundedToTen;
        var change = state.Uncertainty / square - state.Uncertainty + levelUncertainty;
        state.Uncertainty = (change * half + state.Uncertainty).RoundedToTen;

        change = state.Sum / count - state.Estimate + state.Table[0];
        var share = (state.Estimate + state.Table[0]) / square;
        var mean = (change + share) * half + state.Estimate;

        count = Scaled(count, 2);
        state.Count = count;
        var divisor = (count * count + MinusOne).RoundedToTen;
        state.Uncertainty = (state.Uncertainty / divisor + state.Uncertainty).RoundedToTen;
        var extrapolated = mean + mean / divisor;
        var estimate = extrapolated.RoundedToTen;
        var correction = (extrapolated - estimate).RoundedToTen;
        var difference = (estimate - state.Estimate).RoundedToTen;
        state.Estimate = estimate;

        // Each column of the table is compared with what it was a level ago. The work is
        // done at the first column that has stopped moving after one that was settling.
        var last = Math.Min(state.Level, 6);
        bool settling = true, moving = true;
        var power = Extended.Zero;
        var column = 0;
        var finished = false;
        while (true)
        {
            if (settling) settling = false;
            else moving = false;
            power = (power * Four + Three).RoundedToTen;
            var moved = (correction - state.Table[column] + difference).RoundedToTen;
            var size = moved with { Negative = false };
            if ((Scaled(state.Uncertainty, 3) - size).RoundedToTen.Negative)
            {
                settling = false;
                moving = true;
                if (column < last && !moved.IsZero)
                {
                    var ratio = (state.Table[column].Negated + state.Table[column + 1]) * power / moved - Two;
                    if (ratio.RoundedToTen.Negative) settling = true;
                }
                else
                {
                    settling = true;
                }
            }
            state.Table[column] = correction;
            correction = (moved / power + correction).RoundedToTen;
            if (!moving)
            {
                finished = true;
                break;
            }
            column += 1;
            if (last < column) break;
        }
        state.Correction = correction;
        if (!finished)
        {
            if (state.Level < 6) state.Table[column] = correction;
            state.Level = Math.Min(state.Level + 1, 9);
            return null;
        }

        var span = new Extended(state.Upper) - new Extended(state.Lower);
        var result = (span * (correction + state.Estimate)).RoundedToTen;
        var width = span with { Negative = false };
        var unit = Extended.Zero;
        if (!result.IsZero) unit = new Extended(false, 5_000_000_000_000, result.Exponent - 10);
        return (result.Result, (width * state.Uncertainty + unit).Result);
    }

    /// <summary>Leaves the integral in X, its uncertainty in Y, and the limits in Z and T.</summary>
    private void FinishIntegrate(
        IntegrateState state, (DecimalFloat Value, bool Overflow) result, (DecimalFloat Value, bool Overflow) uncertainty)
    {
        Integrate = null;
        // The uncertainty is worked out first, so an overflow of either blinks the display.
        Y = Value.OfNumber(Checked(uncertainty));
        X = Value.OfNumber(Checked(result));
        Z = Value.OfNumber(state.Upper);
        T = Value.OfNumber(state.Lower);
        Xi = DecimalFloat.Zero;
        Yi = DecimalFloat.Zero;
        Zi = DecimalFloat.Zero;
        Ti = DecimalFloat.Zero;
        EnableLift();
        Pc = state.Resume;
        if (state.FromKeyboard) Running = false;
    }

    // ---- Display ----

    /// <summary>A program line as shown in Program mode: <c>001-42,21,11</c>.</summary>
    public LcdCell[] LineCells(int line)
    {
        var cells = Lcd.BlankCells();
        var number = DecimalFloat.Padded((ulong)line, 3) + "-";
        for (var index = 0; index < number.Length; index++) cells[index + 1].Char = number[index];
        if (!(line > 0 && line <= Program.Count)) return cells;
        var instruction = Program[line - 1];
        // A matrix-element instruction keyed in User mode shows a u in place of the dash.
        if (instruction.User) cells[4].Char = 'u';

        // Writes a code so that it ends at `end`. A code with a point has it in the position before its digit.
        int Place(string code, int end)
        {
            var position = end;
            for (var index = code.Length - 1; index >= 0; index--)
            {
                var character = code[index];
                if (character == '.') cells[position].Dot = true;
                else cells[position].Char = character;
                position -= 1;
            }
            return position;
        }

        var codes = instruction.Op.Codes;
        if (codes.Length == 3)
        {
            // Three codes are packed into two positions each, with commas between.
            int[] ends = [6, 8, 10];
            for (var index = 0; index < 3; index++)
            {
                Place(codes[index], ends[index]);
                if (ends[index] != 10) cells[ends[index]].Comma = true;
            }
        }
        else
        {
            // One or two codes sit right-justified with a single blank between them.
            var position = 10;
            for (var index = codes.Length - 1; index >= 0; index--)
            {
                position = Place(codes[index], position);
                if (!codes[index].StartsWith('.')) position -= 1;
            }
        }
        return cells;
    }
}
