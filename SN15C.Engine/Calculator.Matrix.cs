// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

namespace SN15C.Engine;

/// <summary>One of the five matrices, A to E. Elements are held row by row.</summary>
public sealed class Matrix
{
    public int Rows;
    public int Columns;
    public DecimalFloat[] Elements = [];
    /// <summary>Set when the elements are an LU decomposition, with the row exchanges that went with it.</summary>
    public int[]? Pivots;

    public Matrix() { }

    public Matrix(int rows, int columns, DecimalFloat[] elements, int[]? pivots = null)
    {
        Rows = rows;
        Columns = columns;
        Elements = elements;
        Pivots = pivots;
    }

    public bool IsLU => Pivots != null;
    public bool IsSquare => Rows == Columns;

    public DecimalFloat this[int row, int column]
    {
        get => Elements[(row - 1) * Columns + column - 1];
        set => Elements[(row - 1) * Columns + column - 1] = value;
    }

    /// <summary>A separate matrix with the same dimensions and elements.</summary>
    public Matrix Clone() => new(Rows, Columns, (DecimalFloat[])Elements.Clone(), (int[]?)Pivots?.Clone());
}

/// <summary>Matrix functions.</summary>
public sealed partial class Calculator
{
    private static readonly char[] Names = ['A', 'b', 'C', 'd', 'E'];

    // ---- Dimensions and memory ----

    /// <summary>
    /// Changes a matrix's dimensions. Elements keep their order, row by row: extra ones are
    /// dropped from the end and new ones are zero. Error 10 if the pool hasn't the registers.
    /// </summary>
    public void Redimension(int index, int rows, int columns)
    {
        var count = rows * columns;
        if (!(count - Matrices[index].Elements.Length <= UncommittedRegisters)) throw new CalcError(10);
        var elements = new DecimalFloat[count];
        Array.Copy(Matrices[index].Elements, elements, Math.Min(count, Matrices[index].Elements.Length));
        Matrices[index] = new Matrix(count == 0 ? 0 : rows, count == 0 ? 0 : columns, elements);
    }

    /// <summary>Stores a whole matrix of results, redimensioning the matrix to fit.</summary>
    private void Assign(int index, int rows, int columns, DD[] values, int[]? pivots = null)
    {
        var elements = new DecimalFloat[values.Length];
        for (var i = 0; i < values.Length; i++) elements[i] = Rounded(values[i]);
        Assign(index, rows, columns, elements, pivots);
    }

    private void Assign(int index, int rows, int columns, DecimalFloat[] elements, int[]? pivots = null)
    {
        var count = rows * columns;
        if (!(count - Matrices[index].Elements.Length <= UncommittedRegisters)) throw new CalcError(10);
        // A matrix of one element is its own LU decomposition, and isn't marked as one.
        Matrices[index] = new Matrix(
            rows, columns, (DecimalFloat[])elements.Clone(), count == 1 ? null : (int[]?)pivots?.Clone());
    }

    private int MatrixInIndex() => IndexRegister.Matrix ?? throw new CalcError(11);

    /// <summary>DIM: y rows and x columns for a matrix, or the number of the highest data register for DIM (i).</summary>
    private void SetDimensions(Dimension dimension)
    {
        switch (dimension.Kind)
        {
            case DimensionKind.Matrix:
                Resize(dimension.Number);
                break;
            case DimensionKind.Index:
                Resize(MatrixInIndex());
                break;
            default:
            {
                if (NumberIn(X).IntegerMagnitude is not { } requested || !(requested <= 65)) throw new CalcError(10);
                var highest = (int)Math.Max(requested, 1);
                if (!(DataRegisters - highest + UncommittedRegisters >= 0)) throw new CalcError(10);
                // Registers that leave the data storage pool lose what they held.
                if (highest < DataRegisters)
                {
                    for (var index = highest + 1; index <= DataRegisters; index++) Registers[index] = Value.Zero;
                }
                DataRegisters = highest;
                break;
            }
        }
    }

    private void Resize(int index)
    {
        if (NumberIn(Y).IntegerMagnitude is not { } rows || NumberIn(X).IntegerMagnitude is not { } columns
            || !(rows <= 64 && columns <= 64))
        {
            throw new CalcError(10);
        }
        Redimension(index, (int)rows, (int)columns);
    }

    /// <summary>RCL DIM: rows into Y and columns into X.</summary>
    private void RecallDimensions(Dimension dimension)
    {
        int index;
        switch (dimension.Kind)
        {
            case DimensionKind.Matrix:
                index = dimension.Number;
                break;
            case DimensionKind.Index:
                index = MatrixInIndex();
                break;
            default:
                Push(DecimalFloat.FromInt(DataRegisters));
                return;
        }
        Push(DecimalFloat.FromInt(Matrices[index].Rows));
        LiftEnabled = true;
        Push(DecimalFloat.FromInt(Matrices[index].Columns));
    }

    // ---- Elements ----

    private (int Matrix, int Row, int Column) ElementIndex(int? matrix)
    {
        var index = matrix ?? MatrixInIndex();
        if (NumberIn(Y).IntegerMagnitude is not { } row || NumberIn(X).IntegerMagnitude is not { } column
            || !(row >= 1 && column >= 1 && row <= Matrices[index].Rows && column <= Matrices[index].Columns))
        {
            throw new CalcError(3);
        }
        return (index, (int)row, (int)column);
    }

    /// <summary>STO g: the value in Z goes to the element at row y, column x, and comes down to X.</summary>
    public TransientDisplay StoreElementByStack(int? matrix)
    {
        var (index, row, column) = ElementIndex(matrix);
        var value = NumberIn(Z);
        Matrices[index][row, column] = value;
        X = Z;
        Xi = Zi;
        Y = T;
        Yi = Ti;
        Z = T;
        Zi = Ti;
        return TransientDisplay.OfElement(index, row, column);
    }

    /// <summary>RCL g: the element at row y, column x replaces them in X.</summary>
    public TransientDisplay RecallElementByStack(int? matrix)
    {
        var (index, row, column) = ElementIndex(matrix);
        X = Value.OfNumber(Matrices[index][row, column]);
        Xi = DecimalFloat.Zero;
        Y = Z;
        Yi = Zi;
        Z = T;
        Zi = Ti;
        return TransientDisplay.OfElement(index, row, column);
    }

    /// <summary>STO MATRIX: copies the matrix whose descriptor is in X, or stores the number in X in every element.</summary>
    private void StoreMatrix(int index)
    {
        if (X.Matrix is { } source)
        {
            if (source == index) return;
            var copy = Matrices[source].Clone();
            if (!(copy.Elements.Length - Matrices[index].Elements.Length <= UncommittedRegisters))
            {
                throw new CalcError(10);
            }
            Matrices[index] = copy;
        }
        else
        {
            var elements = new DecimalFloat[Matrices[index].Elements.Length];
            Array.Fill(elements, X.Number);
            Matrices[index].Elements = elements;
            Matrices[index].Pivots = null;
        }
    }

    private void NegateMatrix(int index)
    {
        Matrices[index].Elements = Matrices[index].Elements.Select(element => element.Negated).ToArray();
    }

    // ---- Arithmetic ----

    private DD[] Values(int index) => Matrices[index].Elements.Select(element => element.ToDD()).ToArray();

    /// <summary>+ − × ÷ with a matrix descriptor in X, Y or both. The answer goes to the result matrix.</summary>
    private void MatrixArithmetic(Arithmetic operation)
    {
        var result = ResultMatrix;
        var before = ResultDescriptor;
        var shown = true;
        try
        {
            if (Y.Matrix is { } a && X.Matrix is { } b)
            {
                Matrix left = Matrices[a], right = Matrices[b];
                switch (operation)
                {
                    case Arithmetic.Add:
                    case Arithmetic.Subtract:
                    {
                        if (!(left.Rows == right.Rows && left.Columns == right.Columns)) throw new CalcError(11);
                        DD[] first = Values(a), second = Values(b);
                        var values = new DD[first.Length];
                        for (var i = 0; i < values.Length; i++)
                        {
                            values[i] = operation == Arithmetic.Add ? first[i] + second[i] : first[i] - second[i];
                        }
                        Assign(result, left.Rows, left.Columns, values);
                        break;
                    }
                    case Arithmetic.Multiply:
                        if (!(left.Columns == right.Rows && result != a && result != b)) throw new CalcError(11);
                        Assign(result, left.Rows, right.Columns, Product(left, right));
                        break;
                    default:
                    {
                        // X⁻¹Y, by solving with the LU decomposition of X, which replaces X.
                        if (!(right.IsSquare && right.Rows == left.Rows && result != b)) throw new CalcError(11);
                        // A single element is divided by as a number is, with no substitute for zero.
                        if (right.Rows == 1 && right.Elements[0].IsZero)
                        {
                            // The result matrix has been given the dividend by then.
                            Assign(result, 1, left.Columns, left.Elements);
                            throw new CalcError(0);
                        }
                        var (lu, pivots) = Decomposition(b);
                        var n = right.Rows;
                        var values = new DecimalFloat[n * left.Columns];
                        for (var column = 0; column < left.Columns; column++)
                        {
                            var side = new DecimalFloat[n];
                            for (var row = 0; row < n; row++) side[row] = left.Elements[row * left.Columns + column];
                            var solution = SolveSystem(lu, pivots, side, n);
                            for (var row = 0; row < n; row++) values[row * left.Columns + column] = solution[row];
                        }
                        Assign(result, n, left.Columns, values);
                        if (result != b) Assign(b, n, n, lu, pivots);
                        break;
                    }
                }
            }
            else if (Y.Matrix is { } matrix)
            {
                var scalar = X.Number;
                var s = scalar.ToDD();
                if (operation == Arithmetic.Divide && scalar.IsZero)
                {
                    // Dividing by a zero number is refused before the result matrix is looked at.
                    shown = false;
                    throw new CalcError(0);
                }
                var values = Values(matrix).Select(element => operation switch
                {
                    Arithmetic.Add => element + s,
                    Arithmetic.Subtract => element - s,
                    Arithmetic.Multiply => element * s,
                    _ => element / s,
                }).ToArray();
                Assign(result, Matrices[matrix].Rows, Matrices[matrix].Columns, values);
            }
            else if (X.Matrix is { } divisor)
            {
                var scalar = Y.Number;
                var s = scalar.ToDD();
                if (operation == Arithmetic.Divide)
                {
                    if (Matrices[divisor].Rows == 1 && Matrices[divisor].Columns == 1
                        && Matrices[divisor].Elements[0].IsZero)
                    {
                        // A single zero element is divided by as a number is. The result matrix
                        // has been given it by then.
                        Assign(result, 1, 1, [DecimalFloat.Zero]);
                        throw new CalcError(0);
                    }
                    Assign(result, Matrices[divisor].Rows, Matrices[divisor].Columns, Inverse(divisor, scalar));
                }
                else
                {
                    var values = Values(divisor).Select(element => operation switch
                    {
                        Arithmetic.Add => s + element,
                        Arithmetic.Subtract => s - element,
                        _ => s * element,
                    }).ToArray();
                    Assign(result, Matrices[divisor].Rows, Matrices[divisor].Columns, values);
                }
            }
            else
            {
                return;
            }
            Binary(Value.OfMatrix(result));
        }
        finally
        {
            if (!Running && shown) Transient = before;
        }
    }

    /// <summary>The product of two matrices, each sum of products accumulated to thirteen digits.</summary>
    private static DecimalFloat[] Product(Matrix left, Matrix right, bool transposingLeft = false) =>
        ExtendedProduct(left, right, transposingLeft).Select(element => element.Rounded).ToArray();

    /// <summary>
    /// The elements of a product as the machine has them before they are stored: each a
    /// sum of thirteen-digit products, taken in order.
    /// </summary>
    private static Extended[] ExtendedProduct(Matrix left, Matrix right, bool transposingLeft = false)
    {
        var rows = transposingLeft ? left.Columns : left.Rows;
        var inner = transposingLeft ? left.Rows : left.Columns;
        var values = new List<Extended>();
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < right.Columns; column++)
            {
                var sum = Extended.Zero;
                for (var k = 0; k < inner; k++)
                {
                    var a = transposingLeft ? left.Elements[k * left.Columns + row] : left.Elements[row * left.Columns + k];
                    sum = sum + new Extended(a) * new Extended(right.Elements[k * right.Columns + column]);
                }
                values.Add(sum);
            }
        }
        return values.ToArray();
    }

    /// <summary>1/x on a matrix descriptor: the inverse goes to the result matrix.</summary>
    private void InvertMatrix(int index)
    {
        var before = ResultDescriptor;
        var inverse = Inverse(index, DecimalFloat.One);
        Assign(ResultMatrix, Matrices[index].Rows, Matrices[index].Columns, inverse);
        if (!Running) Transient = before;
        Unary(Value.OfMatrix(ResultMatrix));
    }

    /// <summary>
    /// The inverse, or with <paramref name="scalar"/> that multiple of it. As on the HP-15C, U and L are
    /// each inverted and the two inverses multiplied, and the row exchanges are then undone
    /// as column exchanges. Every element is rounded to ten digits as it is found.
    /// </summary>
    private DecimalFloat[] Inverse(int index, DecimalFloat scalar)
    {
        var matrix = Matrices[index];
        if (!matrix.IsSquare) throw new CalcError(11);
        var n = matrix.Rows;
        var (lu, pivots) = Decomposition(index);
        var one = new Extended(DecimalFloat.One);
        // The inverse of U, a column at a time by back-substitution.
        var upper = new DecimalFloat[n * n];
        for (var k = 0; k < n; k++)
        {
            upper[k * n + k] = (one / new Extended(lu[k * n + k])).Rounded;
            for (var row = k - 1; row >= 0; row--)
            {
                var sum = Extended.Zero;
                for (var j = row + 1; j <= k; j++) sum = sum + new Extended(lu[row * n + j]) * new Extended(upper[j * n + k]);
                upper[row * n + k] = (sum / new Extended(lu[row * n + row])).Rounded.Negated;
            }
        }
        // The inverse of L, which like L has ones on its diagonal.
        var lower = new DecimalFloat[n * n];
        for (var k = 0; k < n; k++)
        {
            lower[k * n + k] = DecimalFloat.One;
            for (var row = k + 1; row < n; row++)
            {
                var sum = Extended.Zero;
                for (var j = k; j < row; j++) sum = sum + new Extended(lu[row * n + j]) * new Extended(lower[j * n + k]);
                lower[row * n + k] = sum.Rounded.Negated;
            }
        }
        var x = new DecimalFloat[n * n];
        for (var row = 0; row < n; row++)
        {
            for (var column = 0; column < n; column++)
            {
                var sum = Extended.Zero;
                for (var j = Math.Max(row, column); j < n; j++)
                {
                    sum = sum + new Extended(upper[row * n + j]) * new Extended(lower[j * n + column]);
                }
                x[row * n + column] = sum.Rounded;
            }
        }
        for (var k = n - 1; k >= 0; k--)
        {
            if (pivots[k] == k) continue;
            for (var row = 0; row < n; row++)
            {
                (x[row * n + k], x[row * n + pivots[k]]) = (x[row * n + pivots[k]], x[row * n + k]);
            }
        }
        if (scalar != DecimalFloat.One)
        {
            for (var i = 0; i < x.Length; i++) x[i] = (new Extended(x[i]) * new Extended(scalar)).Rounded;
        }
        return x;
    }

    /// <summary>
    /// The LU decomposition of a square matrix by the Doolittle method, with partial
    /// pivoting: the multipliers of L below the diagonal and U on and above it, and the
    /// row each step exchanged with. A matrix already in LU form is used as it stands.
    /// Sums of products are carried to thirteen digits and each element is rounded to ten
    /// as it is stored. A zero pivot is replaced by a very small number, so that a
    /// singular matrix still gives an answer.
    /// </summary>
    private (DecimalFloat[] Lu, int[] Pivots) Decomposition(int index)
    {
        var matrix = Matrices[index];
        var n = matrix.Rows;
        var lu = (DecimalFloat[])matrix.Elements.Clone();
        if (matrix.Pivots is { } known) return (lu, (int[])known.Clone());
        var pivots = new int[n];
        // The size of the largest element of each column sets the size of its substitute pivot.
        var scales = new int?[n];
        for (var column = 0; column < n; column++)
        {
            for (var row = 0; row < n; row++)
            {
                var element = lu[row * n + column];
                if (!element.IsZero && (scales[column] == null || element.Exponent > scales[column]))
                {
                    scales[column] = element.Exponent;
                }
            }
        }

        // The element less the products of the L and U elements already found for it.
        Extended Reduced(int row, int column, int count)
        {
            var sum = Extended.Zero;
            for (var j = 0; j < count; j++) sum = sum + new Extended(lu[row * n + j]) * new Extended(lu[j * n + column]);
            return new Extended(lu[row * n + column]) - sum;
        }

        for (var k = 0; k < n; k++)
        {
            var pivot = k;
            var largest = DecimalFloat.Zero;
            for (var row = k; row < n; row++)
            {
                var value = Reduced(row, k, k).Rounded;
                lu[row * n + k] = value;
                if (largest.ToDD() < value.Magnitude.ToDD())
                {
                    largest = value.Magnitude;
                    pivot = row;
                }
            }
            pivots[k] = pivot;
            if (pivot != k)
            {
                for (var column = 0; column < n; column++)
                {
                    (lu[k * n + column], lu[pivot * n + column]) = (lu[pivot * n + column], lu[k * n + column]);
                }
            }
            if (lu[k * n + k].IsZero)
            {
                lu[k * n + k] = new DecimalFloat(false, 1_000_000_000, Math.Max((scales[k] ?? -89) - 10, -99));
            }
            for (var row = k + 1; row < n; row++)
            {
                lu[row * n + k] = (new Extended(lu[row * n + k]) / new Extended(lu[k * n + k])).Rounded;
            }
            for (var column = k + 1; column < n; column++) lu[k * n + column] = Reduced(k, column, k).Rounded;
        }
        return (lu, pivots);
    }

    /// <summary>Solves LUx = b for one right-hand side.</summary>
    private static DecimalFloat[] SolveSystem(DecimalFloat[] lu, int[] pivots, DecimalFloat[] b, int n)
    {
        var x = (DecimalFloat[])b.Clone();
        for (var k = 0; k < n; k++)
        {
            if (pivots[k] != k) (x[k], x[pivots[k]]) = (x[pivots[k]], x[k]);
        }
        for (var row = 0; row < n; row++)
        {
            var sum = Extended.Zero;
            for (var column = 0; column < row; column++) sum = sum + new Extended(lu[row * n + column]) * new Extended(x[column]);
            x[row] = (new Extended(x[row]) - sum).Rounded;
        }
        for (var row = n - 1; row >= 0; row--)
        {
            var sum = Extended.Zero;
            for (var column = row + 1; column < n; column++)
            {
                sum = sum + new Extended(lu[row * n + column]) * new Extended(x[column]);
            }
            x[row] = ((new Extended(x[row]) - sum) / new Extended(lu[row * n + row])).Rounded;
        }
        return x;
    }

    // ---- MATRIX functions ----

    /// <summary>MATRIX 0 to 9.</summary>
    private void MatrixFunction(int function, bool inProgram)
    {
        var before = ResultDescriptor;
        switch (function)
        {
            case 0:
                Matrices = FreshMatrices();
                break;
            case 1:
                CheckRegister(1);
                Registers[0] = Value.OfNumber(DecimalFloat.One);
                Registers[1] = Value.OfNumber(DecimalFloat.One);
                break;
            case 2:
            {
                // Zᴾ to Z̃: the real part X over the imaginary part Y becomes [X −Y; Y X].
                var index = MatrixInX();
                var matrix = Matrices[index];
                if (matrix.Rows % 2 != 0) throw new CalcError(11);
                int half = matrix.Rows / 2, n = matrix.Columns;
                var values = new DD[matrix.Rows * 2 * n];
                for (var row = 0; row < half; row++)
                {
                    for (var column = 0; column < n; column++)
                    {
                        var real = matrix.Elements[row * n + column].ToDD();
                        var imaginary = matrix.Elements[(half + row) * n + column].ToDD();
                        values[row * 2 * n + column] = real;
                        values[row * 2 * n + n + column] = imaginary.Negated;
                        values[(half + row) * 2 * n + column] = imaginary;
                        values[(half + row) * 2 * n + n + column] = real;
                    }
                }
                Assign(index, matrix.Rows, 2 * n, values);
                break;
            }
            case 3:
            {
                // Z̃ back to Zᴾ: the left half of the columns.
                var index = MatrixInX();
                var matrix = Matrices[index];
                if (matrix.Columns % 2 != 0) throw new CalcError(11);
                var n = matrix.Columns / 2;
                var values = new List<DD>();
                for (var row = 0; row < matrix.Rows; row++)
                {
                    for (var column = 0; column < n; column++) values.Add(matrix.Elements[row * matrix.Columns + column].ToDD());
                }
                Assign(index, matrix.Rows, n, values.ToArray());
                break;
            }
            case 4:
            {
                var index = MatrixInX();
                var matrix = Matrices[index];
                var values = new List<DD>();
                for (var column = 0; column < matrix.Columns; column++)
                {
                    for (var row = 0; row < matrix.Rows; row++) values.Add(matrix.Elements[row * matrix.Columns + column].ToDD());
                }
                Assign(index, matrix.Columns, matrix.Rows, values.ToArray());
                break;
            }
            case 5:
            {
                // YᵀX into the result matrix.
                if (Y.Matrix is not { } a || X.Matrix is not { } b) throw new CalcError(11);
                Matrix left = Matrices[a], right = Matrices[b];
                if (!(left.Rows == right.Rows && ResultMatrix != a && ResultMatrix != b)) throw new CalcError(11);
                Assign(ResultMatrix, left.Columns, right.Columns, Product(left, right, transposingLeft: true));
                Binary(Value.OfMatrix(ResultMatrix));
                if (!inProgram) Transient = before;
                break;
            }
            case 6:
            {
                // The residual R − YX replaces the result matrix R.
                if (Y.Matrix is not { } a || X.Matrix is not { } b) throw new CalcError(11);
                Matrix left = Matrices[a], right = Matrices[b], result = Matrices[ResultMatrix];
                if (!(left.Columns == right.Rows && result.Rows == left.Rows && result.Columns == right.Columns
                    && ResultMatrix != a && ResultMatrix != b))
                {
                    throw new CalcError(11);
                }
                // The product is taken from the result while it still has thirteen digits, which
                // is what keeps the digits that cancel. Rounding it first would lose them.
                var product = ExtendedProduct(left, right);
                var values = new DecimalFloat[result.Elements.Length];
                for (var i = 0; i < values.Length; i++) values[i] = (new Extended(result.Elements[i]) - product[i]).Rounded;
                Assign(ResultMatrix, result.Rows, result.Columns, values);
                Binary(Value.OfMatrix(ResultMatrix));
                if (!inProgram) Transient = before;
                break;
            }
            case 7:
            case 8:
            {
                // The norms double as a test in a program: with a number in X, the next line is skipped.
                if (X.Matrix is not { } index)
                {
                    LastX = X;
                    LastXi = Xi;
                    if (inProgram) Pc += 1;
                    return;
                }
                var matrix = Matrices[index];
                var norm = DD.Zero;
                if (function == 7)
                {
                    for (var row = 0; row < matrix.Rows; row++)
                    {
                        var sum = DD.Zero;
                        for (var column = 0; column < matrix.Columns; column++)
                        {
                            sum = sum + matrix.Elements[row * matrix.Columns + column].ToDD().Magnitude;
                        }
                        if (norm < sum) norm = sum;
                    }
                }
                else
                {
                    // The machine adds the squares in order with thirteen digits, dropping what
                    // falls off the end, and takes the root the same way, so the last digit is
                    // not always the one exact arithmetic would give.
                    var squares = Extended.Zero;
                    foreach (var element in matrix.Elements) squares = squares + new Extended(element) * new Extended(element);
                    Unary(squares.SquareRoot.Rounded);
                    return;
                }
                Unary(Rounded(norm));
                break;
            }
            default:
            {
                // The determinant, leaving the LU decomposition in the result matrix.
                var index = MatrixInX();
                if (!Matrices[index].IsSquare) throw new CalcError(11);
                var n = Matrices[index].Rows;
                var (lu, pivots) = Decomposition(index);
                // A single element is its own determinant, with no substitute for zero.
                if (n == 1) lu = (DecimalFloat[])Matrices[index].Elements.Clone();
                var determinant = new Extended(DecimalFloat.One);
                for (var k = 0; k < n; k++)
                {
                    determinant = determinant * new Extended(lu[k * n + k]);
                    if (pivots[k] != k) determinant = determinant.Negated;
                }
                Assign(ResultMatrix, n, n, lu, pivots);
                Unary(determinant.Rounded);
                if (!inProgram) Transient = before;
                break;
            }
        }
    }

    private int MatrixInX() => X.Matrix ?? throw new CalcError(11);

    /// <summary>
    /// Py,x on a descriptor: Zᶜ, with real and imaginary parts in alternate columns, becomes
    /// Zᴾ, with the real parts above the imaginary parts.
    /// </summary>
    private void ComplexToPartitioned(int index)
    {
        var matrix = Matrices[index];
        if (matrix.Columns % 2 != 0) throw new CalcError(11);
        int m = matrix.Rows, n = matrix.Columns / 2;
        var values = new DD[m * matrix.Columns];
        for (var row = 0; row < m; row++)
        {
            for (var column = 0; column < n; column++)
            {
                values[row * n + column] = matrix.Elements[row * 2 * n + 2 * column].ToDD();
                values[(m + row) * n + column] = matrix.Elements[row * 2 * n + 2 * column + 1].ToDD();
            }
        }
        Assign(index, 2 * m, n, values);
    }

    /// <summary>Cy,x on a descriptor: Zᴾ back to Zᶜ.</summary>
    private void PartitionedToComplex(int index)
    {
        var matrix = Matrices[index];
        if (matrix.Rows % 2 != 0) throw new CalcError(11);
        int m = matrix.Rows / 2, n = matrix.Columns;
        var values = new DD[matrix.Rows * n];
        for (var row = 0; row < m; row++)
        {
            for (var column = 0; column < n; column++)
            {
                values[row * 2 * n + 2 * column] = matrix.Elements[row * n + column].ToDD();
                values[row * 2 * n + 2 * column + 1] = matrix.Elements[(m + row) * n + column].ToDD();
            }
        }
        Assign(index, m, 2 * n, values);
    }

    // ---- Display ----

    /// <summary>A descriptor: the matrix's name, two dashes if it is in LU form, then rows and columns.</summary>
    public LcdCell[] DescriptorCells(int index)
    {
        var matrix = Matrices[index];
        return DescriptorCells(index, matrix.Rows, matrix.Columns, matrix.IsLU);
    }

    public static LcdCell[] DescriptorCells(int index, int rows, int columns, bool lu)
    {
        var cells = Lcd.BlankCells();
        cells[1].Char = Names[index];
        if (lu)
        {
            cells[2].Char = '-';
            cells[3].Char = '-';
        }
        var rowText = rows.ToString();
        for (var offset = 0; offset < rowText.Length; offset++) cells[7 - offset].Char = rowText[^(offset + 1)];
        var columnText = columns.ToString();
        for (var offset = 0; offset < columnText.Length; offset++) cells[10 - offset].Char = columnText[^(offset + 1)];
        return cells;
    }

    /// <summary>The result matrix's descriptor as it stands, for showing while the key is held.</summary>
    public TransientDisplay ResultDescriptor
    {
        get
        {
            var matrix = Matrices[ResultMatrix];
            return TransientDisplay.OfDescriptor(ResultMatrix, matrix.Rows, matrix.Columns, matrix.IsLU);
        }
    }

    /// <summary>The element being stored or recalled: the matrix's name, then <c>row,column</c>.</summary>
    public static LcdCell[] ElementCells(int index, int row, int column)
    {
        var cells = Lcd.BlankCells();
        cells[1].Char = Names[index];
        var rowText = row.ToString();
        for (var offset = 0; offset < rowText.Length; offset++) cells[4 - offset].Char = rowText[^(offset + 1)];
        cells[4].Comma = true;
        var columnText = column.ToString();
        for (var offset = 0; offset < columnText.Length; offset++) cells[5 + offset].Char = columnText[offset];
        return cells;
    }
}
