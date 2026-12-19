// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SN15C.Engine;

/// <summary>Continuous memory: the calculator's state as text, to keep between launches.</summary>
public static class CalculatorStore
{
    /// <summary>A number as its sign, ten digits and exponent, such as <c>-1234567890e-12</c>.</summary>
    private sealed class DecimalFloatConverter : JsonConverter<DecimalFloat>
    {
        public override DecimalFloat Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            var text = reader.GetString() ?? throw new JsonException();
            var negative = text.StartsWith('-');
            var parts = (negative ? text[1..] : text).Split('e');
            if (parts.Length != 2) throw new JsonException();
            var mantissa = ulong.Parse(parts[0], CultureInfo.InvariantCulture);
            var exponent = int.Parse(parts[1], CultureInfo.InvariantCulture);
            var inRange = mantissa == 0 || (mantissa is >= 1_000_000_000 and <= 9_999_999_999 && exponent is >= -99 and <= 99);
            if (!inRange) throw new JsonException();
            return mantissa == 0 ? DecimalFloat.Zero : new DecimalFloat(negative, mantissa, exponent);
        }

        public override void Write(Utf8JsonWriter writer, DecimalFloat value, JsonSerializerOptions options) =>
            writer.WriteStringValue(
                (value.Negative ? "-" : "") + value.Mantissa.ToString(CultureInfo.InvariantCulture) + "e"
                + value.Exponent.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>A number as <see cref="DecimalFloatConverter"/> writes it, or 0 to 4 for the descriptor of matrix A to E.</summary>
    private sealed class ValueConverter : JsonConverter<Value>
    {
        private static readonly DecimalFloatConverter Numbers = new();

        public override Value Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String) return Value.OfNumber(Numbers.Read(ref reader, type, options));
            if (reader.TokenType != JsonTokenType.Number) throw new JsonException();
            var index = reader.GetInt32();
            if (index is < 0 or > 4) throw new JsonException();
            return Value.OfMatrix(index);
        }

        public override void Write(Utf8JsonWriter writer, Value value, JsonSerializerOptions options)
        {
            if (value.Matrix is { } index) writer.WriteNumberValue(index);
            else Numbers.Write(writer, value.Number, options);
        }
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        IncludeFields = true,
        IgnoreReadOnlyProperties = true,
        Converters = { new DecimalFloatConverter(), new ValueConverter(), new JsonStringEnumConverter() },
    };

    public static string Save(Calculator calculator) => JsonSerializer.Serialize(calculator, Options);

    /// <summary>
    /// The calculator as it was saved, woken up as the real machine wakes: in Run mode,
    /// with nothing running and no key half pressed. Null if the text can't be read.
    /// </summary>
    public static Calculator? Load(string? saved)
    {
        if (string.IsNullOrWhiteSpace(saved)) return null;
        Calculator? calculator;
        try
        {
            calculator = JsonSerializer.Deserialize<Calculator>(saved, Options);
        }
        catch (Exception failure) when (failure is JsonException or FormatException or OverflowException
            or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
        if (calculator == null || !IsSound(calculator)) return null;
        calculator.Transient = null;
        calculator.HeldAction = null;
        calculator.ProgramMode = false;
        calculator.Running = false;
        calculator.Pausing = false;
        calculator.WakingWithOn = null;
        calculator.SelfTest = null;
        calculator.EntryKeys = [];
        calculator.FAfterPrefix = null;
        return calculator;
    }

    /// <summary>Whether saved state has the shape the engine relies on.</summary>
    private static bool IsSound(Calculator calculator)
    {
        if (calculator.Registers is not { Length: 66 } || calculator.Flags is not { Length: 10 }
            || calculator.Matrices is not { Length: 5 } || calculator.Program == null
            || calculator.ReturnStack == null || calculator.Entry?.Mantissa == null || calculator.EntryKeys == null)
        {
            return false;
        }
        var lines = calculator.Program.Count;
        if (calculator.Pc < 0 || calculator.Pc > lines + 1 || calculator.Places is < 0 or > 9) return false;
        if (calculator.DataRegisters is < 1 or > 65 || calculator.ResultMatrix is < 0 or > 4) return false;
        if (!Enum.IsDefined(calculator.TrigMode) || !Enum.IsDefined(calculator.Format)) return false;
        if (calculator.Entry.Mantissa.Any(c => !char.IsAsciiDigit(c) && c != '.')) return false;
        if (calculator.Entry.Exponent is { } exponent && (exponent.Length != 2 || !exponent.All(char.IsAsciiDigit)))
        {
            return false;
        }
        if (calculator.Entering && calculator.Entry.Mantissa.Length == 0) return false;
        if (!calculator.Matrices.All(IsSound)) return false;
        if (calculator.Integrate is { } integrate && (integrate.Table is not { Length: 7 } || integrate.Level is < 0 or > 9))
        {
            return false;
        }
        return calculator.Program.All(instruction => IsSound(instruction.Op));
    }

    private static bool IsSound(Matrix? matrix)
    {
        if (matrix?.Elements == null || matrix.Rows < 0 || matrix.Columns < 0) return false;
        if (matrix.Rows > 64 || matrix.Columns > 64 || matrix.Elements.Length != matrix.Rows * matrix.Columns) return false;
        if (matrix.Pivots is not { } pivots) return true;
        return matrix.IsSquare && pivots.Length == matrix.Rows && pivots.All(pivot => pivot >= 0 && pivot < matrix.Rows);
    }

    private static bool IsSound(Op op)
    {
        if (!Enum.IsDefined(op.Kind) || !Enum.IsDefined(op.Fn) || !Enum.IsDefined(op.Format) || !Enum.IsDefined(op.Trig)
            || !Enum.IsDefined(op.Register.Kind) || !Enum.IsDefined(op.Dimension.Kind)
            || (op.Arith != null && !Enum.IsDefined(op.Arith.Value)) || !op.IsProgrammable)
        {
            return false;
        }
        if (op.Register.Number < 0 || op.Register.Number > (op.Register.Kind == RegisterKind.Matrix ? 4 : 19)) return false;
        if (op.Dimension.Number is < 0 or > 4) return false;
        return op.Kind switch
        {
            OpKind.Digit or OpKind.Test or OpKind.Matrix => op.Arg is >= 0 and <= 9,
            OpKind.StoMatrix or OpKind.RclMatrix or OpKind.Result => op.Arg is >= 0 and <= 4,
            OpKind.StoElement or OpKind.RclElement => op.Arg is null or (>= 0 and <= 4),
            OpKind.Display or OpKind.SetFlag or OpKind.ClearFlag or OpKind.TestFlag => op.Arg is null or (>= 0 and <= 9),
            OpKind.Label or OpKind.Solve or OpKind.Integrate => op.Arg is >= 0 and <= 24,
            OpKind.Gto or OpKind.Gsb => op.Arg is null or (>= 0 and <= 24),
            _ => true,
        };
    }
}
