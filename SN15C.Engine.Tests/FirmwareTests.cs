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
/// Replays key sequences recorded from the HP-15C's own firmware and checks that
/// SN-15C shows the same thing, position for position, after every key.
///
/// The recordings in <c>Fixtures/</c> were made by running HP's original microcode on a
/// processor simulator. They hold only keys and the displays that resulted, so they
/// run here without the ROM. They are the same files the macOS app is tested with.
/// </summary>
public class FirmwareTests
{
    [Theory]
    [InlineData("math")]
    [InlineData("number-entry-and-display")]
    [InlineData("statistics")]
    [InlineData("complex")]
    [InlineData("matrix")]
    [InlineData("matrix-residuals-and-norms")]
    [InlineData("program-entry")]
    [InlineData("program-run")]
    [InlineData("registers-flags-and-stack")]
    [InlineData("solve-and-integrate")]
    [InlineData("solve-and-integrate-nested")]
    [InlineData("solve-and-integrate-stopped")]
    [InlineData("stepping-and-end-of-memory")]
    [InlineData("corrected-differences")]
    public void MatchesTheRecordedFirmware(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".txt");
        // Only the line ending goes: a display's trailing blanks are part of it.
        var lines = File.ReadAllText(path).Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);

        var problems = new List<string>();
        var sequences = 0;
        string? knownDifference = null;
        var index = 0;
        while (index < lines.Length)
        {
            var line = lines[index];
            if (line.StartsWith('#'))
            {
                index += 1;
                continue;
            }
            if (line.StartsWith('!'))
            {
                knownDifference = line[2..];
                index += 1;
                continue;
            }
            var keys = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var entries = lines[index + 1].Split('\t');
            index += 2;
            sequences += 1;

            var mismatch = FirstMismatch(keys, entries);
            if (knownDifference != null)
            {
                // A recorded difference that has gone away deserves a look: either the
                // engine changed, or the note in the README is out of date.
                if (mismatch == null) problems.Add($"no longer differs ({knownDifference}):\n  {line}");
            }
            else if (mismatch != null)
            {
                problems.Add($"{mismatch}\n  {line}");
            }
            knownDifference = null;
        }

        Assert.True(sequences > 0);
        Assert.True(
            problems.Count == 0,
            $"{problems.Count} of {sequences} sequences in {name} disagree with the firmware:\n"
            + string.Join("\n", problems.Take(5)));
    }

    /// <summary>Plays the keys and returns a description of the first step whose display differs.</summary>
    private static string? FirstMismatch(string[] keys, string[] entries)
    {
        if (keys.Length != entries.Length) return $"fixture has {entries.Length} entries for {keys.Length} keys";
        var calc = new Calculator();
        for (var step = 0; step < keys.Length; step++)
        {
            var name = keys[step];
            if (KeyExtensions.Parse(name) is not { } key) return $"unknown key {name}";
            calc.KeyDown(key);
            var held = Snapshot(calc);
            calc.KeyUp();
            if (calc.Running) calc.Run(maxSteps: 200_000);
            var shown = Snapshot(calc);

            var fields = entries[step].Split('|');
            if (shown.Display != fields[0] || shown.Annunciators != fields[1])
            {
                return $"step {step + 1} ({name}): firmware \"{fields[0]}\" [{fields[1]}], "
                    + $"SN-15C \"{shown.Display}\" [{shown.Annunciators}]";
            }
            // A display that exists only while the key is down: the mantissa, MEM, a matrix
            // descriptor or element name, and the program line shown by SST, BST, R/S and
            // GSB in Run mode.
            if (fields.Length == 5 && (held.Display != fields[2] || held.Annunciators != fields[3]))
            {
                return $"step {step + 1} ({name}) while held: firmware \"{fields[2]}\" [{fields[3]}], "
                    + $"SN-15C \"{held.Display}\" [{held.Annunciators}]";
            }
        }
        return null;
    }

    /// <summary>
    /// The display as the fixtures write it: all eleven positions, untrimmed, with
    /// "." and "," following the position they belong to, plus the lit annunciators.
    /// </summary>
    private static (string Display, string Annunciators) Snapshot(Calculator calc)
    {
        var lcd = calc.Display;
        var annunciators = "";
        if (lcd.User) annunciators += "U";
        if (lcd.F) annunciators += "f";
        if (lcd.G) annunciators += "g";
        if (lcd.Grad) annunciators += "G";
        if (lcd.Rad || lcd.Grad) annunciators += "R";
        if (lcd.Complex) annunciators += "C";
        if (lcd.Prgm) annunciators += "P";
        if (calc.Blinking) annunciators += "*";
        return (lcd.RawText, annunciators);
    }
}
