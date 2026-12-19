// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN15C.Engine;

/// <summary>What a stack or storage register holds: a number, or the descriptor of one of the five matrices.</summary>
public readonly record struct Value
{
    /// <summary>The number, or zero for a descriptor.</summary>
    public DecimalFloat Number { get; }
    /// <summary>0 to 4 for the descriptor of matrix A to E, or null for a number.</summary>
    public int? Matrix { get; }

    private Value(DecimalFloat number, int? matrix)
    {
        Number = number;
        Matrix = matrix;
    }

    public static readonly Value Zero = default;

    public static Value OfNumber(DecimalFloat number) => new(number, null);
    public static Value OfMatrix(int index) => new(DecimalFloat.Zero, index);

    public bool IsMatrix => Matrix != null;
}

/// <summary>HP-15C calculator engine.</summary>
public sealed partial class Calculator
{
    public enum TransientKind
    {
        Text,
        /// <summary>A program line shown in Run mode while SST or BST is held.</summary>
        Line,
        /// <summary>The imaginary part of X, shown while (i) is held.</summary>
        Imaginary,
        /// <summary>A matrix element's name, row and column, shown while its letter key is held.</summary>
        Element,
        /// <summary>
        /// The result matrix's descriptor as it stood before a matrix operation, shown
        /// while the key is held: its number, rows, columns, and whether it was in LU form.
        /// </summary>
        Descriptor,
    }

    /// <summary>What the display shows only while a key is down.</summary>
    /// <param name="Kind">Which kind of display.</param>
    /// <param name="Text">The message of a <see cref="TransientKind.Text"/>.</param>
    /// <param name="Line">The program line of a <see cref="TransientKind.Line"/>.</param>
    /// <param name="Matrix">0 to 4 for the matrix of an element or a descriptor.</param>
    /// <param name="Row">The element's row, or the descriptor's number of rows.</param>
    /// <param name="Column">The element's column, or the descriptor's number of columns.</param>
    /// <param name="Lu">Whether the descriptor's matrix was in LU form.</param>
    public readonly record struct TransientDisplay(
        TransientKind Kind, string? Text = null, int Line = 0, int Matrix = 0, int Row = 0, int Column = 0, bool Lu = false)
    {
        public static TransientDisplay OfText(string text) => new(TransientKind.Text, Text: text);
        public static TransientDisplay OfLine(int line) => new(TransientKind.Line, Line: line);
        public static readonly TransientDisplay Imaginary = new(TransientKind.Imaginary);
        public static TransientDisplay OfElement(int matrix, int row, int column) =>
            new(TransientKind.Element, Matrix: matrix, Row: row, Column: column);
        public static TransientDisplay OfDescriptor(int matrix, int rows, int columns, bool lu) =>
            new(TransientKind.Descriptor, Matrix: matrix, Row: rows, Column: columns, Lu: lu);
        public bool IsLine => Kind == TransientKind.Line;
    }

    /// <summary>What a key held in Run mode will do when it is released.</summary>
    public enum HeldKey
    {
        /// <summary>SST: execute the line on display.</summary>
        Step,
        /// <summary>R/S, GSB or a label key: start the program.</summary>
        Run,
    }

    /// <summary>One program line.</summary>
    /// <param name="Op">The instruction.</param>
    /// <param name="User">Keyed in User mode, for the matrix-element instructions that step R0 and R1.</param>
    public readonly record struct Instruction(Op Op, bool User = false);

    /// <summary>An Error display raised by the calculator's own checks.</summary>
    public sealed class CalcError(int code) : EngineException($"Error {code}")
    {
        public int Code { get; } = code;
    }

    /// <summary>Flag 8 is Complex mode and flag 9 is overflow.</summary>
    public const int ComplexFlag = 8;
    public const int OverflowFlag = 9;

    public Value X = Value.Zero;
    public Value Y = Value.Zero;
    public Value Z = Value.Zero;
    public Value T = Value.Zero;
    public Value LastX = Value.Zero;
    /// <summary>The imaginary stack. It exists only in Complex mode.</summary>
    public DecimalFloat Xi = DecimalFloat.Zero;
    public DecimalFloat Yi = DecimalFloat.Zero;
    public DecimalFloat Zi = DecimalFloat.Zero;
    public DecimalFloat Ti = DecimalFloat.Zero;
    public DecimalFloat LastXi = DecimalFloat.Zero;

    /// <summary>R0 to R65. R.0 to R.9 are 10 to 19. Only those up to <see cref="DataRegisters"/> exist.</summary>
    public Value[] Registers = new Value[66];
    public Value IndexRegister = Value.Zero;
    /// <summary>The number of the highest data storage register.</summary>
    public int DataRegisters = 19;
    public Matrix[] Matrices = FreshMatrices();
    public int ResultMatrix;

    public bool[] Flags = new bool[10];
    public Firmware.AngleMode TrigMode = Firmware.AngleMode.Degrees;
    public DecimalFloat.Format Format = DecimalFloat.Format.Fix;
    public int Places = 4;
    public bool UserMode;
    public ulong RandomSeed;

    /// <summary>Program memory. Line 000 is the top of memory; line n holds <c>Program[n - 1]</c>.</summary>
    public List<Instruction> Program = [];
    /// <summary>The current line: shown in Program mode, and the next to execute in Run mode.</summary>
    public int Pc;
    /// <summary>Lines to return to. The negative entries mark where SOLVE and ∫ called their function.</summary>
    public List<int> ReturnStack = [];
    public bool ProgramMode;
    public bool Running;
    /// <summary>Set by PSE so the app can hold the display for a moment before continuing.</summary>
    public bool Pausing;
    public SolveState? Solve;
    public IntegrateState? Integrate;

    /// <summary>Keys pressed so far towards the instruction being keyed in.</summary>
    public List<Key> EntryKeys = [];
    /// <summary>Set when f is pressed after another prefix key.</summary>
    public bool? FAfterPrefix;
    /// <summary>The keys a prefix takes by their gold legends: A to E, MATRIX, DIM, (i), I, RESULT and RAN#.</summary>
    public static readonly IReadOnlySet<Key> GoldOperands = new HashSet<Key>
    {
        Key.Sqrt, Key.Ex, Key.Tenx, Key.Yx, Key.Inv, Key.Chs, Key.Sin, Key.Cos, Key.Tan, Key.Eex, Key.Enter,
    };
    public bool Entering;
    public NumberEntry Entry = new();
    public bool LiftEnabled = true;
    /// <summary>Set by ← and CLx: the next number keyed in leaves the imaginary part of X alone.</summary>
    public bool KeepsImaginary;

    public int? Error;
    /// <summary>Continuous Memory has just been reset.</summary>
    public bool PowerError;
    /// <summary>What the display shows only while a key is down.</summary>
    public TransientDisplay? Transient;
    public HeldKey? HeldAction;
    public bool IsOn = true;
    /// <summary>Set by ON <c>.</c>: the decimal point shows as a comma and the digit separators as points.</summary>
    public bool MarksSwapped;
    /// <summary>
    /// Set while the ON press that switched the calculator on is still down: true until
    /// another key has been pressed with it, false after.
    /// </summary>
    public bool? WakingWithOn;
    /// <summary>Set by ON <c>×</c>, the self-test: every segment and annunciator shows until a key is pressed.</summary>
    public bool? SelfTest;

    public bool ComplexMode => Flags[ComplexFlag];

    private static Matrix[] FreshMatrices() => [new(), new(), new(), new(), new()];

    /// <summary>A separate calculator in the same state.</summary>
    public Calculator Clone()
    {
        var copy = new Calculator();
        copy.CopyFrom(this);
        return copy;
    }

    /// <summary>Takes on every part of another calculator's state.</summary>
    public void CopyFrom(Calculator other)
    {
        X = other.X;
        Y = other.Y;
        Z = other.Z;
        T = other.T;
        LastX = other.LastX;
        Xi = other.Xi;
        Yi = other.Yi;
        Zi = other.Zi;
        Ti = other.Ti;
        LastXi = other.LastXi;
        Registers = (Value[])other.Registers.Clone();
        IndexRegister = other.IndexRegister;
        DataRegisters = other.DataRegisters;
        Matrices = other.Matrices.Select(matrix => matrix.Clone()).ToArray();
        ResultMatrix = other.ResultMatrix;
        Flags = (bool[])other.Flags.Clone();
        TrigMode = other.TrigMode;
        Format = other.Format;
        Places = other.Places;
        UserMode = other.UserMode;
        RandomSeed = other.RandomSeed;
        Program = [.. other.Program];
        Pc = other.Pc;
        ReturnStack = [.. other.ReturnStack];
        ProgramMode = other.ProgramMode;
        Running = other.Running;
        Pausing = other.Pausing;
        Solve = other.Solve?.Clone();
        Integrate = other.Integrate?.Clone();
        EntryKeys = [.. other.EntryKeys];
        FAfterPrefix = other.FAfterPrefix;
        Entering = other.Entering;
        Entry = other.Entry.Clone();
        LiftEnabled = other.LiftEnabled;
        KeepsImaginary = other.KeepsImaginary;
        Error = other.Error;
        PowerError = other.PowerError;
        Transient = other.Transient;
        HeldAction = other.HeldAction;
        IsOn = other.IsOn;
        MarksSwapped = other.MarksSwapped;
        WakingWithOn = other.WakingWithOn;
        SelfTest = other.SelfTest;
    }

    // ---- Key handling ----

    /// <summary>
    /// A key pressed and released at once. Displays that exist only while a key is held
    /// are gone afterwards; use <see cref="KeyDown"/> and <see cref="KeyUp"/> to see them.
    /// </summary>
    public bool Press(Key key)
    {
        var handled = KeyDown(key);
        KeyUp();
        return handled;
    }

    /// <summary>The key is released: held displays go away, and SST, R/S and GSB now act.</summary>
    public void KeyUp()
    {
        WakingWithOn = null;
        Transient = null;
        switch (HeldAction)
        {
            case HeldKey.Step:
            {
                LeaveEndOfMemory();
                var line = Pc == 0 ? 1 : Pc;
                var beginsSearch = false;
                if (line <= Program.Count)
                {
                    beginsSearch = Program[line - 1].Op.Kind is OpKind.Solve or OpKind.Integrate;
                }
                Step();
                // Stepped onto SOLVE or ∫, the first sample starts on the line after the label.
                if (beginsSearch && Error == null && Running && Pc >= 1 && Pc <= Program.Count
                    && Program[Pc - 1].Op.Kind == OpKind.Label)
                {
                    Pc += 1;
                }
                // SST takes one line and stops, even where the line is SOLVE or ∫, or the RTN
                // that hands a sample back to one of them: the next sample waits at its label.
                Running = false;
                // Past the last line is the end of memory, which shows as line 000.
                if (Pc > Program.Count) Pc = 0;
                break;
            }
            case HeldKey.Run:
                LeaveEndOfMemory();
                Running = true;
                break;
        }
        HeldAction = null;
    }

    /// <summary>
    /// SST or R/S at the end of memory, which is where line 000 is: the end is a return, so
    /// digit entry ends and a pending return is taken before anything runs. With none
    /// pending, line 001 is next.
    /// </summary>
    private void LeaveEndOfMemory()
    {
        if (!(Pc == 0 || Pc > Program.Count)) return;
        EndEntry();
        if (ReturnStack.Count > 0 && ReturnStack[^1] >= 0)
        {
            var pending = ReturnStack[^1];
            ReturnStack.RemoveAt(ReturnStack.Count - 1);
            Pc = pending;
        }
        else if (ReturnStack.Count == 0)
        {
            Pc = 0;
        }
        else
        {
            // A return to SOLVE or ∫, which the step itself makes.
            Pc = Program.Count + 1;
        }
    }

    /// <summary>The key goes down. Returns false if the key did nothing.</summary>
    public bool KeyDown(Key key)
    {
        Transient = null;
        HeldAction = null;
        Pausing = false;
        if (key == Key.On)
        {
            IsOn = !IsOn;
            EntryKeys = [];
            FAfterPrefix = null;
            Error = null;
            PowerError = false;
            Entering = false;
            ProgramMode = false;
            Flags[OverflowFlag] = false;
            WakingWithOn = IsOn;
            SelfTest = null;
            return true;
        }
        if (!IsOn) return true;
        if (WakingWithOn != null)
        {
            if (WakingWithOn == true)
            {
                // ON `.` swaps the point and the comma, ON `×` shows the self-test's
                // display, and ON `−` resets Continuous Memory.
                if (key == Key.Dot) MarksSwapped = !MarksSwapped;
                if (key == Key.Multiply) SelfTest = true;
                if (key == Key.Subtract)
                {
                    CopyFrom(new Calculator());
                    PowerError = true;
                }
            }
            WakingWithOn = false;
            return true;
        }
        if (SelfTest == true)
        {
            // The key that ends the self-test's display does nothing else.
            SelfTest = null;
            return true;
        }
        if (PowerError)
        {
            PowerError = false;
            return true;
        }
        if (Error != null)
        {
            Error = null;
            EntryKeys = [];
            FAfterPrefix = null;
            return true;
        }
        if (Running)
        {
            // Any key halts a running program. The original does not look at the keyboard
            // while a program is keying a number in: the number is finished, by the line
            // after it, before the program stops.
            var lines = 0;
            while (Running && Entering && Error == null && lines < 100)
            {
                Step();
                lines += 1;
            }
            Running = false;
            if (Pc > Program.Count) Pc = 0;
            return true;
        }
        return Handle(key);
    }

    /// <summary>Adds a key to the sequence being keyed in, and acts once it makes a whole instruction.</summary>
    private bool Handle(Key key)
    {
        Key? lastKey = EntryKeys.Count > 0 ? EntryKeys[^1] : null;
        if (key == Key.ShiftF)
        {
            // After another prefix, f is kept to one side until the next key shows what it is for.
            if (EntryKeys.Count == 0 || lastKey == Key.ShiftF || lastKey == Key.ShiftG || FAfterPrefix == true)
            {
                // A second f, or f after g, drops whatever came before.
                EntryKeys = [Key.ShiftF];
                FAfterPrefix = null;
            }
            else
            {
                FAfterPrefix = true;
            }
            return true;
        }
        if (key == Key.ShiftG)
        {
            // STO g and RCL g address a matrix element by the stack. Anywhere else g starts afresh.
            if (EntryKeys is [Key.Sto] or [Key.Rcl] && FAfterPrefix != true) EntryKeys.Add(Key.ShiftG);
            else EntryKeys = [Key.ShiftG];
            FAfterPrefix = null;
            return true;
        }
        if (FAfterPrefix == true)
        {
            // The f is unnecessary before a key the prefix takes by its gold legend, as in
            // STO f A. Before any other key it starts afresh, as in STO f 5, which is f 5.
            FAfterPrefix = null;
            // GTO CHS takes CHS by its own name, and HYP takes SIN, COS and TAN by theirs.
            var plain = (EntryKeys is [Key.Gto] && key == Key.Chs) || (EntryKeys.Count == 2 && lastKey == Key.Gto);
            var kept = GoldOperands.Contains(key) && !plain;
            if (kept && Op.Classify([.. EntryKeys, key], UserMode).Kind == ParseKind.Invalid) kept = false;
            if (!kept) EntryKeys = [Key.ShiftF];
        }
        EntryKeys.Add(key);
        var (kind, op) = Op.Classify(EntryKeys, UserMode);
        switch (kind)
        {
            case ParseKind.Incomplete:
                return true;
            case ParseKind.Invalid:
            {
                // A key that doesn't belong to the sequence ends it and acts on its own, or
                // with the shift key that came just before it.
                var hadPrefix = EntryKeys.Count > 1;
                Key? shift = EntryKeys.Count > 1 && EntryKeys[^2] is Key.ShiftF or Key.ShiftG ? EntryKeys[^2] : null;
                var hadMoreThanShift = EntryKeys.Count > 2;
                EntryKeys = [];
                if (shift is { } shiftKey && hadMoreThanShift)
                {
                    EntryKeys = [shiftKey];
                    return Handle(key);
                }
                return hadPrefix && Handle(key);
            }
            default:
                EntryKeys = [];
                if (ProgramMode) return ProgramEntry(op);
                Keyboard(op);
                return true;
        }
    }

    /// <summary>Executes an instruction keyed in Run mode.</summary>
    public void Keyboard(Op op)
    {
        try
        {
            switch (op.Kind)
            {
                case OpKind.Backspace:
                    Backspace();
                    break;
                case OpKind.GotoLine:
                    EndEntry();
                    if (!(op.Arg <= Program.Count)) throw new CalcError(4);
                    // GTO from the keyboard drops pending returns, and a SOLVE or ∫ under way.
                    ResetProgramPosition();
                    Pc = op.Arg!.Value;
                    break;
                case OpKind.Gto:
                {
                    Perform(op, inProgram: false, user: UserMode);
                    var line = Pc;
                    ResetProgramPosition();
                    Pc = line;
                    break;
                }
                case OpKind.Sst:
                    // A stepped digit line carries on a number being keyed in.
                    Transient = TransientDisplay.OfLine(NextLine);
                    HeldAction = HeldKey.Step;
                    break;
                case OpKind.Bst:
                    EndEntry();
                    Pc = Pc == 0 ? Program.Count : Pc - 1;
                    Transient = TransientDisplay.OfLine(Pc);
                    break;
                case OpKind.ProgramMode:
                    EndEntry();
                    ProgramMode = true;
                    break;
                case OpKind.ClearProgram:
                    // In Run mode this only goes to line 000, and enables stack lift.
                    EndEntry();
                    EnableLift();
                    ResetProgramPosition();
                    break;
                case OpKind.ClearPrefix:
                    EndEntry();
                    if (!X.IsMatrix) Transient = TransientDisplay.OfText(DecimalFloat.Padded(X.Number.Mantissa, 10));
                    break;
                case OpKind.Memory:
                    EndEntry();
                    Transient = TransientDisplay.OfText(MemoryText);
                    break;
                case OpKind.User:
                    EndEntry();
                    UserMode = !UserMode;
                    break;
                case OpKind.Imaginary:
                    EndEntry();
                    if (!ComplexMode) throw new CalcError(3);
                    Transient = TransientDisplay.Imaginary;
                    break;
                case OpKind.Fn when op.Fn == Fn.RunStop:
                    EndEntry();
                    Transient = TransientDisplay.OfLine(NextLine);
                    HeldAction = HeldKey.Run;
                    break;
                case OpKind.Gsb:
                {
                    EndEntry();
                    var line = Target(op.Arg);
                    ResetProgramPosition();
                    Pc = line;
                    Transient = TransientDisplay.OfLine(line);
                    HeldAction = HeldKey.Run;
                    EnableLift();
                    break;
                }
                case OpKind.Solve:
                case OpKind.Integrate:
                    EndEntry();
                    ResetProgramPosition();
                    Perform(op, inProgram: false, user: UserMode);
                    // The line of the label shows for as long as the key is held.
                    Transient = TransientDisplay.OfLine(Target(op.Arg));
                    break;
                default:
                    Perform(op, inProgram: false, user: UserMode);
                    break;
            }
        }
        catch (CalcError failure)
        {
            Error = failure.Code;
            Entering = false;
        }
        catch (EngineException)
        {
            // As in the original, a failure that no check turned into an Error ends the
            // instruction without one.
        }
    }

    /// <summary>Back to line 000 with no subroutine returns pending and no SOLVE or ∫ under way.</summary>
    public void ResetProgramPosition()
    {
        Pc = 0;
        ReturnStack = [];
        Solve = null;
        Integrate = null;
    }

    // ---- Stack ----

    /// <summary>
    /// The line that will execute next. Line 000 is the end of memory as well as its top:
    /// from there it is the line a pending return goes back to, or line 001 if there is
    /// one. A return to SOLVE or ∫ shows as line 000.
    /// </summary>
    public int NextLine
    {
        get
        {
            if (!(Pc == 0 || Pc > Program.Count)) return Pc;
            if (ReturnStack.Count > 0) return Math.Max(ReturnStack[^1], 0);
            return Program.Count == 0 ? 0 : 1;
        }
    }

    public void EndEntry() => Entering = false;

    public void EnableLift()
    {
        LiftEnabled = true;
        KeepsImaginary = false;
    }

    public void Lift()
    {
        T = Z;
        Z = Y;
        Y = X;
        Ti = Zi;
        Zi = Yi;
        Yi = Xi;
    }

    /// <summary>A number keyed in or recalled: the stack lifts unless the last operation disabled it.</summary>
    public void Push(Value value, DecimalFloat imaginary = default)
    {
        if (LiftEnabled)
        {
            Lift();
            Xi = imaginary;
        }
        else if (!KeepsImaginary)
        {
            Xi = imaginary;
        }
        X = value;
        EnableLift();
    }

    public void Push(DecimalFloat value) => Push(Value.OfNumber(value));

    /// <summary>The result of a one-number function replaces X.</summary>
    private void Unary(Value result, DecimalFloat? imaginary = null)
    {
        LastX = X;
        LastXi = Xi;
        X = result;
        if (imaginary is { } part) Xi = part;
    }

    private void Unary(DecimalFloat result, DecimalFloat? imaginary = null) => Unary(Value.OfNumber(result), imaginary);

    /// <summary>The result of a two-number function replaces X and Y, and the stack drops.</summary>
    private void Binary(Value result, DecimalFloat imaginary = default)
    {
        LastX = X;
        LastXi = Xi;
        X = result;
        Xi = imaginary;
        Y = Z;
        Z = T;
        Yi = Zi;
        Zi = Ti;
    }

    private void Binary(DecimalFloat result, DecimalFloat imaginary = default) => Binary(Value.OfNumber(result), imaginary);

    /// <summary>The number in a register. A matrix descriptor where a number is needed is Error 1.</summary>
    public static DecimalFloat NumberIn(Value value)
    {
        if (value.IsMatrix) throw new CalcError(1);
        return value.Number;
    }

    /// <summary>Notes an overflow by setting flag 9, which makes the display blink.</summary>
    private DecimalFloat Checked((DecimalFloat Value, bool Overflow) result)
    {
        if (result.Overflow) Flags[OverflowFlag] = true;
        return result.Value;
    }

    private DecimalFloat Rounded(DD value) => Checked(DecimalFloat.Rounded(value));

    // ---- Digit entry ----

    private void BeginEntry()
    {
        if (Entering) return;
        Push(Value.Zero);
        Entry = new NumberEntry();
        Entering = true;
    }

    private void UpdateEntry()
    {
        var result = Entry.Evaluated;
        // A zero has no sign, however it was arrived at.
        if (result.Value.IsZero) Entry.Negative = false;
        X = Value.OfNumber(Checked(result));
        LiftEnabled = true;
        // A number keyed past either end of the range ends digit entry there, as the
        // largest number or as zero.
        var underflowed = result.Value.IsZero && Entry.Exponent != null
            && Entry.Mantissa.Any(digit => digit is > '0' and <= '9');
        if (result.Overflow || underflowed) Entering = false;
    }

    private void EnterDigit(int digit)
    {
        if (Entering && Entry.Exponent == null && Entry.DigitCount >= 10) return;
        BeginEntry();
        if (Entry.Exponent is { } exponent)
        {
            var text = exponent + digit;
            Entry.Exponent = text[^2..];
        }
        else
        {
            Entry.Mantissa += digit.ToString();
        }
        UpdateEntry();
    }

    private void EnterPoint()
    {
        BeginEntry();
        if (Entry.Exponent != null || Entry.Mantissa.Contains('.')) return;
        Entry.Mantissa += Entry.Mantissa.Length == 0 ? "0." : ".";
        UpdateEntry();
    }

    /// <summary>
    /// EEX. With no number keyed in, the mantissa is taken to be 1. It is ignored when the
    /// mantissa has more than seven digits before the point.
    /// </summary>
    private void EnterExponent()
    {
        if (Entering)
        {
            if (Entry.Exponent != null) return;
            if (Entry.Value.IsZero)
            {
                // An exponent with no mantissa, or a mantissa of zero, is taken to be of 1.
                Entry.Mantissa = "1";
            }
            else if (Entry.IntegerDigitCount > 7)
            {
                return;
            }
        }
        else
        {
            BeginEntry();
            Entry.Mantissa = "1";
        }
        Entry.Exponent = "00";
        UpdateEntry();
    }

    /// <summary>
    /// ←: takes back the last digit keyed, or clears X once digit entry has ended. With the
    /// display blinking after an overflow, it only stops the blinking.
    /// </summary>
    private void Backspace()
    {
        if (Flags[OverflowFlag])
        {
            Flags[OverflowFlag] = false;
            return;
        }
        if (Entering)
        {
            if (Entry.Exponent is { } exponent)
            {
                // The exponent's digits go first, then its sign, then the exponent itself.
                if (exponent != "00") Entry.Exponent = "0" + exponent[..1];
                else if (Entry.ExponentNegative) Entry.ExponentNegative = false;
                else Entry.Exponent = null;
            }
            else
            {
                Entry.Mantissa = Entry.Mantissa[..^1];
            }
            if (Entry.Mantissa.Length != 0)
            {
                UpdateEntry();
                return;
            }
        }
        ClearX();
    }

    private void ClearX()
    {
        X = Value.Zero;
        Entering = false;
        LiftEnabled = false;
        KeepsImaginary = true;
    }

    // ---- Display ----

    /// <summary>Numbers and program lines with the point and the comma exchanged, after ON <c>.</c>.</summary>
    private LcdCell[] Marked(LcdCell[] cells)
    {
        if (!MarksSwapped) return cells;
        return cells.Select(cell => new LcdCell(cell.Char, cell.Comma, cell.Dot)).ToArray();
    }

    /// <summary>The number or the matrix descriptor as the display format shows it.</summary>
    public LcdCell[] CellsFor(Value value) =>
        value.Matrix is { } index ? DescriptorCells(index) : Marked(value.Number.Cells(Format, Places));

    /// <summary>True while the display should blink: flag 9 is set after an overflow.</summary>
    public bool Blinking => IsOn && Flags[OverflowFlag] && !Running;

    /// <summary>What the LCD shows now.</summary>
    public Lcd Display
    {
        get
        {
            var display = new Lcd();
            // Switched on, the display stays blank until ON is let go.
            if (!IsOn || WakingWithOn != null) return display;
            if (SelfTest == true) return Lcd.EverythingLit();
            int? shownLine = Transient is { IsLine: true } held ? held.Line : null;
            display.User = UserMode;
            display.F = (EntryKeys.Count > 0 && EntryKeys[^1] == Key.ShiftF) || FAfterPrefix == true;
            display.G = EntryKeys.Count > 0 && EntryKeys[^1] == Key.ShiftG;
            display.Rad = TrigMode == Firmware.AngleMode.Radians;
            display.Grad = TrigMode == Firmware.AngleMode.Grads;
            display.Complex = ComplexMode;
            // A line shown in Run mode, by SST or by a key that starts a program, does not light PRGM.
            display.Prgm = ProgramMode;

            string? text = null;
            var heldDescriptor = Transient is { Kind: TransientKind.Descriptor };
            if (PowerError)
            {
                text = " Pr Error";
            }
            else if (Error is { } code && !heldDescriptor)
            {
                // An error in a matrix operation waits for the key to be let go.
                text = " Error" + (code < 10 ? $"  {code}" : $" {code}");
            }
            else if (Transient is { Kind: TransientKind.Text, Text: { } message })
            {
                text = message;
            }
            // "R" is the raised r of "running", a different shape from the r in "Error".
            if (text == null && Running && shownLine == null) text = " Running";
            if (text != null)
            {
                for (var i = 0; i < text.Length && i < Lcd.CellCount - 1; i++) display.Cells[i + 1].Char = text[i];
            }
            else if (ProgramMode || shownLine != null)
            {
                display.Cells = Marked(LineCells(shownLine ?? Pc));
            }
            else if (Transient is { Kind: TransientKind.Imaginary })
            {
                display.Cells = Marked(Xi.Cells(Format, Places));
            }
            else if (Transient is { Kind: TransientKind.Element } element)
            {
                display.Cells = ElementCells(element.Matrix, element.Row, element.Column);
            }
            else if (Transient is { Kind: TransientKind.Descriptor } descriptor)
            {
                display.Cells = DescriptorCells(descriptor.Matrix, descriptor.Row, descriptor.Column, descriptor.Lu);
            }
            else if (Entering)
            {
                display.Cells = Marked(Entry.Cells);
            }
            else
            {
                display.Cells = CellsFor(X);
            }
            return display;
        }
    }
}
