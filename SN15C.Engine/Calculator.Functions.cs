// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN15C.Engine;

/// <summary>Executing instructions: the stack, the numeric functions, storage and flags.</summary>
public sealed partial class Calculator
{
    /// <summary>
    /// Executes one instruction, from the keyboard or as a line of a running program.
    /// <paramref name="user"/> says whether a matrix-element instruction steps R0 and R1.
    /// </summary>
    public void Perform(Op op, bool inProgram, bool user)
    {
        switch (op.Kind)
        {
            case OpKind.Digit:
                EnterDigit(op.Arg!.Value);
                return;
            case OpKind.Dot:
                EnterPoint();
                return;
            case OpKind.Eex:
                EnterExponent();
                return;
            case OpKind.Chs when Entering:
                if (Entry.Exponent != null) Entry.ExponentNegative = !Entry.ExponentNegative;
                else if (!Entry.Value.IsZero) Entry.Negative = !Entry.Negative;
                UpdateEntry();
                return;
            case OpKind.Enter:
                EndEntry();
                Lift();
                LiftEnabled = false;
                KeepsImaginary = false;
                return;
            case OpKind.Clx:
                ClearX();
                return;
        }

        EndEntry();
        switch (op.Kind)
        {
            case OpKind.Chs:
                if (X.Matrix is { } negated)
                {
                    NegateMatrix(negated);
                }
                else
                {
                    // Changing the sign of zero does nothing at all, stack lift included.
                    if (X.Number.IsZero) return;
                    X = Value.OfNumber(X.Number.Negated);
                }
                break;
            case OpKind.Fn:
                if (Function(op.Fn, inProgram)) return;
                break;
            case OpKind.Sto:
                Store(op.Register, op.Arith, user, inProgram);
                break;
            case OpKind.Rcl:
                Recall(op.Register, op.Arith, user, inProgram);
                break;
            case OpKind.StoElement:
            {
                // From the keyboard, the element's name shows while the key is held.
                var shown = StoreElementByStack(op.Arg);
                if (!inProgram) Transient = shown;
                break;
            }
            case OpKind.RclElement:
            {
                var shown = RecallElementByStack(op.Arg);
                if (!inProgram) Transient = shown;
                break;
            }
            case OpKind.StoMatrix:
                StoreMatrix(op.Arg!.Value);
                break;
            case OpKind.RclMatrix:
                Push(Value.OfMatrix(op.Arg!.Value));
                break;
            case OpKind.StoResult:
                if (X.Matrix is not { } result) throw new CalcError(11);
                ResultMatrix = result;
                break;
            case OpKind.RclResult:
                Push(Value.OfMatrix(ResultMatrix));
                break;
            case OpKind.StoRandom:
            {
                // The seed is the number's ten digits taken as a fraction: 12.5 gives 0.125. A
                // number below one is used as it is, to ten decimal places.
                var seed = NumberIn(X);
                RandomSeed = seed.Exponent >= 0
                    ? seed.Mantissa
                    : (seed.Exponent < -10 ? 0 : seed.Mantissa / (ulong)DecimalFloat.Pow10(-seed.Exponent - 1));
                break;
            }
            case OpKind.RclRandom:
                Push(DecimalFloat.Make(false, RandomSeed, -10).Value);
                break;
            case OpKind.RclSigma:
            {
                // Σx into X and Σy into Y.
                CheckRegister(7);
                Value sumX = Registers[3], sumY = Registers[5];
                Push(sumY);
                LiftEnabled = true;
                Push(sumX);
                break;
            }
            case OpKind.Dim:
                SetDimensions(op.Dimension);
                break;
            case OpKind.RclDim:
                RecallDimensions(op.Dimension);
                break;
            case OpKind.Exchange:
            {
                var stored = Read(op.Register);
                Write(op.Register, X);
                X = stored;
                break;
            }
            case OpKind.Dse:
                if (Count(op.Register, -1) && inProgram) Pc += 1;
                break;
            case OpKind.Isg:
                if (Count(op.Register, 1) && inProgram) Pc += 1;
                break;
            case OpKind.Display:
                Format = op.Format;
                Places = op.Arg ?? IndexDigits();
                break;
            case OpKind.SetFlag:
                SetFlag(FlagNumber(op.Arg), true);
                break;
            case OpKind.ClearFlag:
                SetFlag(FlagNumber(op.Arg), false);
                break;
            case OpKind.TestFlag:
                if (!Flags[FlagNumber(op.Arg)] && inProgram) Pc += 1;
                break;
            case OpKind.Test:
                if (!Comparison(op.Arg!.Value) && inProgram) Pc += 1;
                break;
            case OpKind.Matrix:
                MatrixFunction(op.Arg!.Value, inProgram);
                break;
            case OpKind.Result:
                ResultMatrix = op.Arg!.Value;
                break;
            case OpKind.Label:
                break;
            case OpKind.Gto:
                Pc = Target(op.Arg);
                break;
            case OpKind.Gsb:
            {
                var line = Target(op.Arg);
                if (!(ReturnStack.Count(entry => entry >= 0) < 7)) throw new CalcError(5);
                ReturnStack.Add(Pc);
                Pc = line;
                break;
            }
            case OpKind.Solve:
                BeginSolve(op.Arg!.Value, inProgram);
                break;
            case OpKind.Integrate:
                BeginIntegrate(op.Arg!.Value, inProgram);
                break;
            case OpKind.Hyperbolic:
                Hyperbolic(op.Trig);
                break;
            case OpKind.InverseHyperbolic:
                InverseHyperbolic(op.Trig);
                break;
        }
        if (!op.IsNeutral) EnableLift();
    }

    /// <summary>
    /// Executes a function that takes no further keys. Returns true if it has already
    /// settled stack lift itself.
    /// </summary>
    private bool Function(Fn fn, bool inProgram)
    {
        switch (fn)
        {
            // Stack.
            case Fn.RollDown:
                (X, Y, Z, T) = (Y, Z, T, X);
                (Xi, Yi, Zi, Ti) = (Yi, Zi, Ti, Xi);
                break;
            case Fn.RollUp:
                (X, Y, Z, T) = (T, X, Y, Z);
                (Xi, Yi, Zi, Ti) = (Ti, Xi, Yi, Zi);
                break;
            case Fn.Swap:
                (X, Y) = (Y, X);
                (Xi, Yi) = (Yi, Xi);
                break;
            case Fn.LastX:
                Push(LastX, LastXi);
                break;
            case Fn.Pi:
                Push(DecimalFloat.Pi);
                break;

            // Arithmetic.
            case Fn.Add:
                DoArithmetic(Arithmetic.Add);
                break;
            case Fn.Subtract:
                DoArithmetic(Arithmetic.Subtract);
                break;
            case Fn.Multiply:
                DoArithmetic(Arithmetic.Multiply);
                break;
            case Fn.Divide:
                DoArithmetic(Arithmetic.Divide);
                break;

            // One-number functions.
            case Fn.Sqrt:
                OneNumber(Firmware.RealSqrt, Firmware.ComplexSqrt);
                break;
            case Fn.Square:
                OneNumber(Firmware.RealSquare, Firmware.ComplexSquare);
                break;
            case Fn.Reciprocal:
                if (X.Matrix is { } inverted) InvertMatrix(inverted);
                else OneNumber(Firmware.RealReciprocal, Firmware.ComplexReciprocal);
                break;
            case Fn.Exp:
                OneNumber(Firmware.RealExp, Firmware.ComplexExp);
                break;
            case Fn.Ln:
                OneNumber(Firmware.RealLn, Firmware.ComplexLn);
                break;
            case Fn.TenX:
                OneNumber(Firmware.RealTenToX, Firmware.ComplexTenToX);
                break;
            case Fn.Log:
                OneNumber(Firmware.RealLog, Firmware.ComplexLog);
                break;
            case Fn.Abs:
                if (ComplexMode)
                {
                    var (size, imaginary) = Taken(Firmware.ComplexAbs(NumberIn(X), Xi));
                    Unary(size, imaginary);
                }
                else
                {
                    Unary(NumberIn(X).Magnitude);
                }
                break;
            case Fn.Int:
                Unary(NumberIn(X).IntegerPart);
                break;
            case Fn.Frac:
                Unary(NumberIn(X).FractionalPart);
                break;
            case Fn.Round:
                Unary(RoundedToDisplay(NumberIn(X)));
                break;
            case Fn.Factorial:
                Unary(Taken(Firmware.RealFactorial(NumberIn(X))));
                break;
            case Fn.Sin:
            {
                var mode = TrigMode;
                OneNumber(value => Firmware.RealSin(value, mode), Firmware.ComplexSin);
                break;
            }
            case Fn.Cos:
            {
                var mode = TrigMode;
                OneNumber(value => Firmware.RealCos(value, mode), Firmware.ComplexCos);
                break;
            }
            case Fn.Tan:
            {
                var mode = TrigMode;
                OneNumber(value => Firmware.RealTan(value, mode), Firmware.ComplexTan);
                break;
            }
            case Fn.Asin:
            {
                var mode = TrigMode;
                OneNumber(value => Firmware.RealAsin(value, mode), Firmware.ComplexAsin);
                break;
            }
            case Fn.Acos:
            {
                var mode = TrigMode;
                OneNumber(value => Firmware.RealAcos(value, mode), Firmware.ComplexAcos);
                break;
            }
            case Fn.Atan:
            {
                var mode = TrigMode;
                OneNumber(value => Firmware.RealAtan(value, mode), Firmware.ComplexAtan);
                break;
            }
            case Fn.ToHMS:
                Unary(Taken(Firmware.RealToHMS(NumberIn(X))));
                break;
            case Fn.ToHours:
                Unary(Taken(Firmware.RealToHours(NumberIn(X))));
                break;
            case Fn.ToRadians:
                Unary(Taken(Firmware.RealToRadians(NumberIn(X))));
                break;
            case Fn.ToDegrees:
                Unary(Taken(Firmware.RealToDegrees(NumberIn(X))));
                break;

            // Two-number functions.
            case Fn.Power:
                Power();
                break;
            case Fn.Percent:
            {
                DecimalFloat b = NumberIn(Y), a = NumberIn(X);
                Unary(Taken(Firmware.RealPercent(b, a)));
                break;
            }
            case Fn.DeltaPercent:
            {
                DecimalFloat b = NumberIn(Y), a = NumberIn(X);
                Unary(Taken(Firmware.RealPercentChange(b, a)));
                break;
            }
            case Fn.ToPolar:
                ToPolar();
                break;
            case Fn.ToRectangular:
                ToRectangular();
                break;
            case Fn.Permutations:
                if (X.Matrix is { } complex) ComplexToPartitioned(complex);
                else Counting(combinations: false);
                break;
            case Fn.Combinations:
                if (X.Matrix is { } partitioned) PartitionedToComplex(partitioned);
                else Counting(combinations: true);
                break;

            // Complex mode.
            case Fn.ComplexI:
            {
                // The number in X becomes the imaginary part of the number in Y.
                var imaginary = NumberIn(X);
                NumberIn(Y);
                SetFlag(ComplexFlag, true);
                X = Y;
                Xi = imaginary;
                Y = Z;
                Z = T;
                Yi = Zi;
                Zi = Ti;
                break;
            }
            case Fn.ReIm:
            {
                var real = NumberIn(X);
                SetFlag(ComplexFlag, true);
                X = Value.OfNumber(Xi);
                Xi = real;
                break;
            }

            // Modes.
            case Fn.Deg:
                TrigMode = Firmware.AngleMode.Degrees;
                break;
            case Fn.Rad:
                TrigMode = Firmware.AngleMode.Radians;
                break;
            case Fn.Grad:
                TrigMode = Firmware.AngleMode.Grads;
                break;

            // Statistics.
            case Fn.SigmaPlus:
            case Fn.SigmaMinus:
                Accumulate(removing: fn == Fn.SigmaMinus);
                return true;
            case Fn.Mean:
            {
                var n = new Extended(Statistic(2));
                if (n.IsZero) throw new CalcError(2);
                var meanX = Checked((new Extended(Statistic(3)) / n).Result);
                var meanY = Checked((new Extended(Statistic(5)) / n).Result);
                PushPair(meanX, meanY);
                break;
            }
            case Fn.StandardDeviation:
            {
                var sums = Sums();
                var scale = sums.N * (sums.N - new Extended(DecimalFloat.One));
                if (scale.IsZero) throw new CalcError(2);
                Extended varianceX = sums.M / scale, varianceY = sums.NN / scale;
                if (varianceX.Negative || varianceY.Negative) throw new CalcError(2);
                var deviationX = Checked(varianceX.SquareRoot.Result);
                var deviationY = Checked(varianceY.SquareRoot.Result);
                PushPair(deviationX, deviationY);
                break;
            }
            case Fn.LinearRegression:
            {
                var sums = Sums();
                if (sums.M.IsZero) throw new CalcError(2);
                var slope = Checked((sums.P / sums.M).Result);
                var divisor = sums.N * sums.M;
                if (divisor.IsZero)
                {
                    // The HP-15C has made room in the stack and put the slope in Y by the time
                    // it finds it can't work out the intercept.
                    if (LiftEnabled) Lift();
                    Lift();
                    Y = Value.OfNumber(slope);
                    Yi = DecimalFloat.Zero;
                    throw new CalcError(2);
                }
                var above = sums.M * sums.SumY;
                var below = sums.P * sums.SumX;
                var intercept = (above - below) / divisor;
                PushPair(Checked(intercept.Result), slope);
                break;
            }
            case Fn.YHat:
            {
                var value = new Extended(NumberIn(X));
                var sums = Sums();
                var divisor = sums.N * sums.M;
                var product = sums.M * sums.NN;
                if (divisor.IsZero || product.IsZero || product.Negative) throw new CalcError(2);
                var estimate = (sums.M * sums.SumY + sums.P * (sums.N * value - sums.SumX)) / divisor;
                var correlation = sums.P / product.SquareRoot;
                // The estimate replaces X, and the correlation coefficient goes in above it.
                LastX = X;
                LastXi = Xi;
                T = Z;
                Z = Y;
                Ti = Zi;
                Zi = Yi;
                Y = Value.OfNumber(Checked(correlation.Result));
                Yi = DecimalFloat.Zero;
                X = Value.OfNumber(Checked(estimate.Result));
                break;
            }
            case Fn.ClearSigma:
                CheckRegister(7);
                for (var index = 2; index <= 7; index++) Registers[index] = Value.Zero;
                X = Value.Zero;
                Y = Value.Zero;
                Z = Value.Zero;
                T = Value.Zero;
                Xi = DecimalFloat.Zero;
                Yi = DecimalFloat.Zero;
                Zi = DecimalFloat.Zero;
                Ti = DecimalFloat.Zero;
                break;
            case Fn.ClearReg:
                Registers = new Value[Registers.Length];
                IndexRegister = Value.Zero;
                break;
            case Fn.Random:
                // The HP-15C's own generator, with the full period of 10¹⁰ whatever the seed.
                RandomSeed = (ulong)(((UInt128)RandomSeed * 1_574_352_261u + 1_017_980_433u) % 10_000_000_000ul);
                Push(DecimalFloat.Make(false, RandomSeed, -10).Value);
                break;

            // Tests.
            case Fn.XLessEqualY:
            {
                DecimalFloat a = NumberIn(X), b = NumberIn(Y);
                if (DecimalFloat.Compare(a, b) > 0 && inProgram) Pc += 1;
                break;
            }
            case Fn.XEqualZero:
                if (!Comparison(-1) && inProgram) Pc += 1;
                break;

            // Program control.
            case Fn.RunStop:
                if (inProgram) Running = false;
                break;
            case Fn.Pse:
                if (inProgram) Pausing = true;
                break;
            case Fn.Rtn:
                if (inProgram) ReturnFromSubroutine();
                else ResetProgramPosition();
                break;
        }
        return false;
    }

    // ---- One-number functions ----

    /// <summary>
    /// Applies a one-number function to X, real or complex as the mode is. Both are worked
    /// out as the HP-15C's own firmware works them out, to the last digit.
    /// </summary>
    private void OneNumber(
        Func<DecimalFloat, Firmware.RealResult> real, Func<DecimalFloat, DecimalFloat, Firmware.ComplexResult> firmware)
    {
        var value = NumberIn(X);
        if (!ComplexMode)
        {
            Unary(Taken(real(value)));
            return;
        }
        var (realPart, imaginaryPart) = Taken(firmware(value, Xi));
        Unary(realPart, imaginaryPart);
    }

    /// <summary>
    /// Takes an answer from the firmware's arithmetic: an error stops the function, and an
    /// overflow sets flag 9.
    /// </summary>
    private (DecimalFloat, DecimalFloat) Taken(Firmware.ComplexResult result)
    {
        if (result.Error is { } code) throw new CalcError(code);
        if (result.Overflow) Flags[OverflowFlag] = true;
        return (result.Re, result.Im);
    }

    /// <summary>Takes a real answer from the firmware's arithmetic in the same way.</summary>
    private DecimalFloat Taken(Firmware.RealResult result)
    {
        if (result.Error is { } code) throw new CalcError(code);
        if (result.Overflow) Flags[OverflowFlag] = true;
        return result.Value;
    }

    private void Hyperbolic(Trig trig)
    {
        OneNumber(
            value => trig switch
            {
                Trig.Sin => Firmware.RealSinh(value),
                Trig.Cos => Firmware.RealCosh(value),
                _ => Firmware.RealTanh(value),
            },
            (re, im) => trig switch
            {
                Trig.Sin => Firmware.ComplexSinh(re, im),
                Trig.Cos => Firmware.ComplexCosh(re, im),
                _ => Firmware.ComplexTanh(re, im),
            });
    }

    private void InverseHyperbolic(Trig trig)
    {
        OneNumber(
            value => trig switch
            {
                Trig.Sin => Firmware.RealAsinh(value),
                Trig.Cos => Firmware.RealAcosh(value),
                _ => Firmware.RealAtanh(value),
            },
            (re, im) => trig switch
            {
                Trig.Sin => Firmware.ComplexAsinh(re, im),
                Trig.Cos => Firmware.ComplexAcosh(re, im),
                _ => Firmware.ComplexAtanh(re, im),
            });
    }

    /// <summary>RND: the number as the display shows it.</summary>
    private DecimalFloat RoundedToDisplay(DecimalFloat value)
    {
        switch (Format)
        {
            case DecimalFloat.Format.Fix:
                // Rounded to the decimal places of FIX even where the display has gone over to
                // scientific notation: a large number is left alone, and a small one becomes zero.
                return value.RoundedToDecimalPlaces(Places);
            default:
                return value.RoundedToSignificantDigits(Places + 1);
        }
    }

    // ---- Two-number functions ----

    /// <summary>+ − × ÷ on numbers, complex numbers and matrices.</summary>
    private void DoArithmetic(Arithmetic operation)
    {
        if (X.IsMatrix || Y.IsMatrix)
        {
            MatrixArithmetic(operation);
            return;
        }
        DecimalFloat a = NumberIn(Y), b = NumberIn(X);
        if (ComplexMode)
        {
            var result = operation switch
            {
                Arithmetic.Add => Firmware.ComplexAdd(a, Yi, b, Xi),
                Arithmetic.Subtract => Firmware.ComplexSubtract(a, Yi, b, Xi),
                Arithmetic.Multiply => Firmware.ComplexMultiply(a, Yi, b, Xi),
                _ => Firmware.ComplexDivide(a, Yi, b, Xi),
            };
            var (real, imaginary) = Taken(result);
            Binary(real, imaginary);
            return;
        }
        Binary(Combine(operation, a, b));
    }

    /// <summary>One arithmetic operation in exact decimal.</summary>
    private DecimalFloat Combine(Arithmetic operation, DecimalFloat a, DecimalFloat b)
    {
        switch (operation)
        {
            case Arithmetic.Add: return Checked(DecimalFloat.Add(a, b));
            case Arithmetic.Subtract: return Checked(DecimalFloat.Subtract(a, b));
            case Arithmetic.Multiply: return Checked(DecimalFloat.Multiply(a, b));
            default:
                if (DecimalFloat.Divide(a, b) is not { } result) throw new CalcError(0);
                return Checked(result);
        }
    }

    /// <summary>y^x.</summary>
    private void Power()
    {
        DecimalFloat @base = NumberIn(Y), exponent = NumberIn(X);
        if (ComplexMode)
        {
            var (real, imaginary) = Taken(Firmware.ComplexPower(@base, Yi, exponent, Xi));
            Binary(real, imaginary);
            return;
        }
        Binary(Taken(Firmware.RealPower(@base, exponent)));
    }

    /// <summary>
    /// →P: rectangular x, y to magnitude r in X and angle θ in Y. In Complex mode it works
    /// on the real and imaginary parts of X instead.
    /// </summary>
    private void ToPolar()
    {
        var a = NumberIn(X);
        if (ComplexMode)
        {
            var (size, angle) = Taken(Firmware.ComplexToPolar(a, Xi, TrigMode));
            SetPair(size, angle);
            return;
        }
        var result = Firmware.RealToPolar(a, NumberIn(Y), TrigMode);
        var magnitude = Taken(result);
        SetPair(magnitude, result.Second ?? DecimalFloat.Zero);
    }

    /// <summary>→R: magnitude r in X and angle θ in Y to rectangular x and y.</summary>
    private void ToRectangular()
    {
        var size = NumberIn(X);
        if (ComplexMode)
        {
            var (first, second) = Taken(Firmware.ComplexToRectangular(size, Xi, TrigMode));
            SetPair(first, second);
            return;
        }
        var result = Firmware.RealToRectangular(size, NumberIn(Y), TrigMode);
        var real = Taken(result);
        SetPair(real, result.Second ?? DecimalFloat.Zero);
    }

    /// <summary>Stores a pair of results in X and Y, or in the two parts of X in Complex mode.</summary>
    private void SetPair(DecimalFloat first, DecimalFloat second)
    {
        LastX = X;
        LastXi = Xi;
        X = Value.OfNumber(first);
        if (ComplexMode) Xi = second;
        else Y = Value.OfNumber(second);
    }

    /// <summary>Py,x and Cy,x.</summary>
    private void Counting(bool combinations)
    {
        DecimalFloat total = NumberIn(Y), chosen = NumberIn(X);
        var result = combinations ? Firmware.RealCombinations(total, chosen) : Firmware.RealPermutations(total, chosen);
        Binary(Taken(result));
    }

    // ---- Statistics ----

    private DecimalFloat Statistic(int index)
    {
        CheckRegister(7);
        return NumberIn(Registers[index]);
    }

    /// <summary>
    /// The sums in R2 to R7 and the combinations of them the formulas use.
    /// They are worked out to thirteen digits from the ten-digit sums, as the HP-15C does.
    /// </summary>
    private (Extended N, Extended SumX, Extended SumY, Extended M, Extended NN, Extended P) Sums()
    {
        Extended n = new(Statistic(2)), sumX = new(Statistic(3)), sumX2 = new(Statistic(4));
        Extended sumY = new(Statistic(5)), sumY2 = new(Statistic(6)), sumXY = new(Statistic(7));
        return (n, sumX, sumY, n * sumX2 - sumX * sumX, n * sumY2 - sumY * sumY, n * sumXY - sumX * sumY);
    }

    /// <summary>Σ+ and Σ−: adds the point in X and Y to the sums, or takes it out, and shows n.</summary>
    private void Accumulate(bool removing)
    {
        DecimalFloat a = NumberIn(X), b = NumberIn(Y);
        CheckRegister(7);
        for (var index = 2; index <= 7; index++) NumberIn(Registers[index]);
        // Each product goes into its sum with thirteen digits, and the sum is then rounded to ten.
        Extended ea = new(a), eb = new(b);
        Extended[] terms = [new Extended(DecimalFloat.One), ea, ea * ea, eb, eb * eb, ea * eb];
        for (var offset = 0; offset < terms.Length; offset++)
        {
            var current = new Extended(NumberIn(Registers[2 + offset]));
            var term = terms[offset];
            Registers[2 + offset] = Value.OfNumber(Checked((removing ? current - term : current + term).Result));
        }
        LastX = X;
        LastXi = Xi;
        X = Registers[2];
        LiftEnabled = false;
        KeepsImaginary = false;
    }

    /// <summary>Two results placed in X and Y, lifting the stack for each as stack lift allows.</summary>
    private void PushPair(DecimalFloat first, DecimalFloat second)
    {
        Push(second);
        LiftEnabled = true;
        Push(first);
    }

    // ---- Tests ----

    /// <summary>
    /// The conditional tests: TEST 0 to 9, and −1 for x = 0. Only x = 0, x ≠ 0, x = y and
    /// x ≠ y take complex numbers and matrix descriptors.
    /// </summary>
    private bool Comparison(int test)
    {
        switch (test)
        {
            case -1:
            case 0:
            {
                var isZero = !X.IsMatrix && X.Number.IsZero && (!ComplexMode || Xi.IsZero);
                return test == -1 ? isZero : !isZero;
            }
            case 5:
            case 6:
            {
                var equal = X == Y && (!ComplexMode || Xi == Yi);
                return test == 5 ? equal : !equal;
            }
            default:
            {
                var a = NumberIn(X);
                var againstZero = a.Sign;
                var againstY = test >= 7 ? DecimalFloat.Compare(a, NumberIn(Y)) : 0;
                return test switch
                {
                    1 => againstZero > 0,
                    2 => againstZero < 0,
                    3 => againstZero >= 0,
                    4 => againstZero <= 0,
                    7 => againstY > 0,
                    8 => againstY < 0,
                    _ => againstY >= 0,
                };
            }
        }
    }

    // ---- Flags ----

    private int FlagNumber(int? flag)
    {
        if (flag is { } named) return named;
        var number = IndexMagnitude();
        if (!(number <= 9)) throw new CalcError(6);
        return (int)number;
    }

    /// <summary>Sets or clears a flag. Flag 8 is Complex mode, which takes five registers for the imaginary stack.</summary>
    public void SetFlag(int flag, bool value)
    {
        if (flag == ComplexFlag && value != Flags[flag])
        {
            if (value)
            {
                if (!(UncommittedRegisters >= 5)) throw new CalcError(10);
            }
            Xi = DecimalFloat.Zero;
            Yi = DecimalFloat.Zero;
            Zi = DecimalFloat.Zero;
            Ti = DecimalFloat.Zero;
            LastXi = DecimalFloat.Zero;
        }
        Flags[flag] = value;
    }

    // ---- Storage registers ----

    /// <summary>The whole part of the number in the Index register, with its sign.</summary>
    private long IndexInteger() => NumberIn(IndexRegister).IntegerValue ?? throw new CalcError(3);

    private long IndexMagnitude() => Math.Abs(IndexInteger());

    /// <summary>The number of display digits the Index register asks for: its whole part, held to 0 to 9.</summary>
    private int IndexDigits()
    {
        var value = NumberIn(IndexRegister);
        if (value.Negative) return 0;
        return (int)Math.Min(value.IntegerValue ?? 9, 9);
    }

    /// <summary>Error 3 if the storage register doesn't exist.</summary>
    private void CheckRegister(long index)
    {
        if (!(index >= 0 && index <= DataRegisters)) throw new CalcError(3);
    }

    private enum LocationKind
    {
        Register, Index, Element,
    }

    /// <summary>Where an instruction's register is: a storage register, the Index register, or a matrix element.</summary>
    private readonly record struct Location(LocationKind Kind, int Number = 0, int Row = 0, int Column = 0);

    private Location Locate(Register register)
    {
        switch (register.Kind)
        {
            case RegisterKind.Direct:
                CheckRegister(register.Number);
                return new Location(LocationKind.Register, register.Number);
            case RegisterKind.Index:
                return new Location(LocationKind.Index);
            case RegisterKind.Indirect:
            {
                if (IndexRegister.Matrix is { } matrix) return ElementLocation(matrix);
                var number = IndexMagnitude();
                CheckRegister(number);
                return new Location(LocationKind.Register, (int)number);
            }
            default:
                return ElementLocation(register.Number);
        }
    }

    /// <summary>The matrix element that R0 (row) and R1 (column) point to.</summary>
    private Location ElementLocation(int matrix)
    {
        if (NumberIn(Registers[0]).IntegerValue is not { } row || NumberIn(Registers[1]).IntegerValue is not { } column
            || !(row >= 1 && column >= 1 && row <= Matrices[matrix].Rows && column <= Matrices[matrix].Columns))
        {
            throw new CalcError(3);
        }
        return new Location(LocationKind.Element, matrix, (int)row, (int)column);
    }

    private Value Read(Location location) => location.Kind switch
    {
        LocationKind.Register => Registers[location.Number],
        LocationKind.Index => IndexRegister,
        _ => Value.OfNumber(Matrices[location.Number][location.Row, location.Column]),
    };

    private void Write(Location location, Value value)
    {
        switch (location.Kind)
        {
            case LocationKind.Register:
                Registers[location.Number] = value;
                break;
            case LocationKind.Index:
                IndexRegister = value;
                break;
            default:
                Matrices[location.Number][location.Row, location.Column] = NumberIn(value);
                break;
        }
    }

    private Value Read(Register register) => Read(Locate(register));

    private void Write(Register register, Value value) => Write(Locate(register), value);

    /// <summary>
    /// After a matrix element is stored or recalled in User mode, R1 and then R0 step on
    /// to the next element. Returns true when they wrap round to the first.
    /// </summary>
    private bool StepElement(Location location)
    {
        if (location.Kind != LocationKind.Element) return false;
        var matrix = location.Number;
        var row = location.Row;
        var column = location.Column;
        column += 1;
        if (column > Matrices[matrix].Columns)
        {
            column = 1;
            row += 1;
        }
        if (row > Matrices[matrix].Rows) row = 1;
        Registers[0] = Value.OfNumber(DecimalFloat.FromInt(row));
        Registers[1] = Value.OfNumber(DecimalFloat.FromInt(column));
        return row == 1 && column == 1;
    }

    /// <summary>From the keyboard, the element's name, row and column show while the key is held.</summary>
    private void ShowElement(Location location, bool inProgram)
    {
        if (!inProgram && location.Kind == LocationKind.Element)
        {
            Transient = TransientDisplay.OfElement(location.Number, location.Row, location.Column);
        }
    }

    private void Store(Register register, Arithmetic? arithmetic, bool user, bool inProgram)
    {
        var location = Locate(register);
        if (arithmetic is { } operation)
        {
            DecimalFloat stored = NumberIn(Read(location)), operand = NumberIn(X);
            var result = Combine(operation, stored, operand);
            Write(location, Value.OfNumber(result));
            return;
        }
        Write(location, X);
        ShowElement(location, inProgram);
        if (user && StepElement(location) && inProgram) Pc += 1;
    }

    private void Recall(Register register, Arithmetic? arithmetic, bool user, bool inProgram)
    {
        var location = Locate(register);
        if (arithmetic is { } operation)
        {
            // Recall arithmetic leaves LAST X as it was.
            DecimalFloat operand = NumberIn(X), stored = NumberIn(Read(location));
            X = Value.OfNumber(Combine(operation, operand, stored));
            return;
        }
        Push(Read(location));
        ShowElement(location, inProgram);
        if (user && StepElement(location) && inProgram) Pc += 1;
    }

    /// <summary>DSE and ISG: steps the counter nnnnn.xxxyy by yy and reports whether the loop is over.</summary>
    private bool Count(Register register, int direction)
    {
        var location = Locate(register);
        var control = NumberIn(Read(location));
        var fraction = control.Magnitude.FractionalPart;
        var digits = (long)(fraction.ToDD() * new DD(100_000)).Truncated.Hi;
        var goal = digits / 100;
        var stepSize = digits % 100 == 0 ? 1 : digits % 100;
        // A number too large to count with is left as it is, and tested as it stands.
        if (control.IntegerValue is not { } counter) return direction > 0 ? !control.Negative : control.Negative;
        var next = counter + direction * stepSize;
        var whole = DecimalFloat.FromInt(next);
        var value = next < 0 ? DecimalFloat.Subtract(whole, fraction).Value : DecimalFloat.Add(whole, fraction).Value;
        Write(location, Value.OfNumber(value));
        return direction > 0 ? next > goal : next <= goal;
    }
}
