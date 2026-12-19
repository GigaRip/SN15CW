// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using System;
using System.Linq;
using SN15C.Engine;
using Xunit;
using CalcKey = SN15C.Engine.Key;

namespace SN15C.App.Tests;

/// <summary>The keyboard as it is laid out on the face.</summary>
public class KeyLayoutTests
{
    [Fact]
    public void LayoutHasOneButtonForEveryKey()
    {
        var keys = KeyLayout.Keys.Select(spec => spec.Key).ToList();
        Assert.Equal(39, keys.Count);
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.Equal(Enum.GetValues<CalcKey>().Order(), keys.Order());
    }

    [Fact]
    public void LayoutFillsTheGridAroundTheTallEnterKey()
    {
        var cells = KeyLayout.Keys.Select(spec => spec.Row * 10 + spec.Col).ToHashSet();
        Assert.Equal(39, cells.Count);
        Assert.All(KeyLayout.Keys, spec => Assert.InRange(spec.Row, 0, 3));
        Assert.All(KeyLayout.Keys, spec => Assert.InRange(spec.Col, 0, 9));
        // ENTER is two rows tall, so the cell under it is the only gap.
        var enter = KeyLayout.Keys.Single(spec => spec.Key == CalcKey.Enter);
        Assert.Equal((2, 5), (enter.Row, enter.Col));
        Assert.Equal([35], Enumerable.Range(0, 40).Except(cells));
    }

    [Fact]
    public void KeycodesFollowTheGrid()
    {
        // A key's code in Program mode is its row and column, the tenth column counting as 0.
        foreach (var spec in KeyLayout.Keys)
        {
            if (spec.Key.Digit() != null || spec.Key is CalcKey.On or CalcKey.ShiftF or CalcKey.ShiftG) continue;
            Assert.Equal($"{spec.Row + 1}{(spec.Col + 1) % 10}", spec.Key.Keycode());
        }
    }

    [Fact]
    public void TheFiveLetteredKeysCarryTheirLetters()
    {
        // A to E are the gold legends of the first five keys, in order.
        var letters = KeyLayout.Keys.Where(spec => spec.Row == 0 && spec.Col < 5).OrderBy(spec => spec.Col).Select(spec => spec.F);
        Assert.Equal(["A", "B", "C", "D", "E"], letters);
    }

    [Fact]
    public void TheClearBracketSitsOverItsFourKeys()
    {
        var clear = Assert.Single(KeyLayout.Groups);
        var under = KeyLayout.Keys
            .Where(spec => spec.Row == clear.Row && spec.Col >= clear.FirstCol && spec.Col <= clear.LastCol)
            .OrderBy(spec => spec.Col)
            .Select(spec => spec.F);
        Assert.Equal(["Σ", "PRGM", "REG", "PREFIX"], under);
    }

    [Fact]
    public void EveryLegendCanBeSet()
    {
        // The markup parses, and nothing in it is left without a width.
        foreach (var spec in KeyLayout.Keys)
        {
            foreach (var markup in new[] { spec.Label, spec.F, spec.G })
            {
                if (markup == null) continue;
                var legend = new Legend(markup, 12, LegendWeight.Medium);
                Assert.True(legend.Width > 0 && legend.Height > 0, markup);
            }
        }
    }
}
