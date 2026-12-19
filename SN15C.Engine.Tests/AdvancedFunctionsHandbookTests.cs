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
/// Worked examples from the HP-15C Advanced Functions Handbook (00015-90011, August 1982),
/// keyed in as printed, with every display the handbook shows checked.
///
/// Keys are written as <c>Machine</c> takes them: a shifted function is the shift followed by the
/// key it is printed on, so <c>f SST</c> is LBL, <c>g GSB</c> is RTN, <c>f /</c> is SOLVE and <c>f *</c> is ∫.
/// </summary>
public class AdvancedFunctionsHandbookTests
{
    /// <summary>
    /// Plays each step and compares the display with the handbook's. A step with no display
    /// is only keyed. <c>held</c> marks a display that shows while the last key is down.
    /// </summary>
    private static void Check((string Keys, string? Shows)[] steps)
    {
        var machine = new Machine();
        // Like the Swift test, a step that shows something else is recorded and the rest still play.
        var failures = new List<string>();
        for (var number = 0; number < steps.Length; number++)
        {
            var step = steps[number];
            if (step.Shows is not { } shows)
            {
                machine.Press(step.Keys);
                continue;
            }
            var held = shows.StartsWith("held ", StringComparison.Ordinal);
            string shown;
            if (held)
            {
                // Everything before the shifted key that is held is pressed and left to finish.
                var keys = step.Keys.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (keys.Length > 2) machine.Press(string.Join(" ", keys[..^2]));
                shown = machine.Hold(string.Join(" ", keys.TakeLast(2)));
            }
            else
            {
                shown = machine.Press(step.Keys);
            }
            // The handbook's spacing inside a display is not the LCD's, so runs of blanks count as one.
            var tidy = string.Join(" ", shown.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            var expected = held ? shows[5..] : shows;
            if (tidy != expected) failures.Add($"step {number + 1}, {step.Keys}: expected \"{expected}\", actual \"{tidy}\"");
        }
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    /// <summary>The same keys with no display checked, for an example that only sets up the next.</summary>
    private static (string Keys, string? Shows)[] KeysOnly((string Keys, string? Shows)[] steps) =>
        steps.Select(step => (step.Keys, (string?)null)).ToArray();

    /// <summary>
    /// Pages 11 to 15: a fourth-degree polynomial solved for the day the sun returns, then
    /// searched for further roots, which finds a local minimum and a negative root.
    /// </summary>
    [Fact]
    public void SolvingAPolynomial()
    {
        Check(
        [
            ("g R/S f SST sqrt RCL 4 * RCL 3 + * RCL 2 + * RCL 1 + * RCL 0 + g GSB g R/S", null),
            ("4.2725 EEX 8 CHS", "4.2725 -08"),
            ("STO 4", "4.2725 -08"),
            ("1.9931 CHS EEX 5 CHS STO 3", "-1.9931 -05"),
            ("1.0229 EEX 3 CHS", "1.0229 -03"),
            ("STO 2", "0.0010"),
            ("3.7680 EEX 1 CHS", "3.7680 -01"),
            ("STO 1", "0.3768"),
            ("2.8806 CHS STO 0", "-2.8806"),
            ("1 ENTER", "1.0000"),
            ("32", "32"),
            ("f / sqrt", "7.5137"),
            ("Rdn", "7.5137"),
            ("Rdn", "0.0000"),
            ("g Rdn g Rdn", "7.5137"),
            ("f STO", "0.5137"),
            ("24 *", "12.3293"),
            ("f 2", "12.1945"),
            ("1000 ENTER 1100", "1,100"),
            ("f / sqrt", "Error 8"),
            ("bsp", "278.4497"),
            ("Rdn", "276.7942"),
            ("Rdn", "7.8948"),
            ("g Rdn g Rdn", "278.4497"),
            ("f / sqrt", "Error 8"),
            ("bsp", "278.4398"),
            ("Rdn", "278.4497"),
            ("Rdn", "7.8948"),
            ("1000 CHS ENTER", "-1,000.0000"),
            ("1100 CHS", "-1,100"),
            ("f / sqrt", "-108.9441"),
            ("Rdn", "-108.9441"),
            ("Rdn", "1.6000 -08"),
        ]);
    }

    /// <summary>
    /// Pages 17 to 19: the angle at which a broadcasting tower's field is most negative, found
    /// by solving for where the derivative of the intensity is zero.
    /// </summary>
    [Fact]
    public void ExtremeOfAFunctionByItsDerivative()
    {
        Check(TowerByDerivative);
    }

    /// <summary>
    /// The keys and displays of the example on pages 17 to 19. The next example starts from
    /// the program, the constants and the Radians mode this one leaves behind.
    /// </summary>
    private static readonly (string Keys, string? Shows)[] TowerByDerivative =
    [
        ("g R/S f Rdn f SST 0 COS RCL 0 * COS RCL 1 - x<>y SIN / x<>y TAN / CHS x<>y COS RCL 0 * SIN RCL 0 * + RCL 2 * g GSB g R/S", null),
        ("g 8", null),
        ("2 g EEX *", "6.2832"),
        (".6 * STO 0", "3.7699"),
        ("COS STO 1", "-0.8090"),
        ("CHS 1 +", "1.8090"),
        ("1/x STO 2", "0.5528"),
        ("10 f 3", "0.1745"),
        ("60 f 3", "1.0472"),
        ("f / 0", "0.4899"),
        ("Rdn Rdn", "-5.5279 -10"),
        ("g Rdn g Rdn", "0.4899"),
        ("g 3", "28.0680"),
    ];

    /// <summary>
    /// Pages 21 and 22: the same angle found without the derivative, from the slope between
    /// two points a thousandth of a radian either side, with the intensity at the minimum.
    /// </summary>
    [Fact]
    public void ExtremeOfAFunctionByAnApproximateSlope()
    {
        Check([.. KeysOnly(TowerByDerivative), .. TowerByApproximateSlope]);
    }

    /// <summary>The keys and displays of the example on pages 21 and 22, which the next one builds on.</summary>
    private static readonly (string Keys, string? Shows)[] TowerByApproximateSlope =
    [
        ("g R/S", "000-"),
        ("f SST A EEX CHS 3 + ENTER GSB B x<>y EEX CHS 3 - ENTER GSB B - 2 EEX CHS 3 / g GSB", "021- 43 32"),
        ("f SST B COS RCL 0 * COS RCL 1 - x<>y SIN / RCL 2 * g GSB", "034- 43 32"),
        ("g R/S", null),
        ("10 f 3", "0.1745"),
        ("60 f 3", "1.0472"),
        ("f / A", "0.4899"),
        ("Rdn Rdn", "0.0000"),
        ("g Rdn g Rdn", "0.4899"),
        ("ENTER ENTER f B", "-0.2043"),
        ("x<>y", "0.4899"),
        ("g 3", "28.0679"),
    ];

    /// <summary>
    /// Pages 24 and 25: the same angle a third way, by repeated estimation. The intensity less
    /// a guess just beyond its minimum has no root, so SOLVE ends in Error 8 near the extreme,
    /// and the guess is revised from what it leaves in the stack.
    /// </summary>
    [Fact]
    public void ExtremeOfAFunctionByRepeatedEstimation()
    {
        (string Keys, string? Shows)[] before = [.. TowerByDerivative, .. TowerByApproximateSlope];
        Check(
        [
            .. KeysOnly(before),
            ("g R/S", "000-"),
            ("f SST 1 GSB B RCL 9 - g GSB", "005- 43 32"),
            ("g R/S", null),
            ("10 f 3", "0.1745"),
            ("ENTER f B", "-0.1029"),
            ("30 f 3", "0.5236"),
            ("ENTER f B", "-0.2028"),
            ("50 f 3", "0.8727"),
            ("ENTER f B", "0.0405"),
            (".25 CHS STO 9", "-0.2500"),
            (".2 ENTER", "0.2000"),
            (".6", "0.6"),
            ("f / 1", "Error 8"),
            ("bsp STO 4", "0.4849"),
            ("Rdn STO 5", "0.4698"),
            ("Rdn", "0.0457"),
            (".9 *", "0.0411"),
            ("STO + 9", "0.0411"),
            ("RCL 4", "0.4849"),
            ("ENTER ENTER f B", "-0.2043"),
            ("bsp", "0.0000"),
            ("RCL 5", "0.4698"),
            ("f / 1", "Error 8"),
            ("bsp", "0.4898"),
            ("x<>y", "0.4893"),
            ("x<>y", "0.4898"),
            ("ENTER ENTER f B", "-0.2043"),
            ("x<>y", "0.4898"),
            ("g 3", "28.0660"),
            ("g 7", "28.0660"),
        ]);
    }

    /// <summary>
    /// Pages 29 to 33: the annuities and compound amounts program. A to E each store one of
    /// n, i, PV, PMT and FV, or calculate it when followed by R/S. SOLVE finds i.
    /// </summary>
    private static readonly (string Keys, string? Shows)[] AnnuitiesProgram =
    [
        ("g R/S", null),
        ("f Rdn", "000-"),
        ("f SST A", "001-42,21,11"),
        ("STO 1 R/S GSB 1 g ENTER RCL * 0 RCL 5 x<>y - g ENTER RCL + 3 g * GTO 0 / CHS g - 4 GTO 0 g ex RCL 6 g ex / STO 1 g GSB", "023- 43 32"),
        ("f SST B", "024-42,21,12"),
        ("STO 2 R/S .2 ENTER EEX CHS 3 g 5 1", "033-43, 5, 1"),
        ("f / 3", "034-42,10, 3"),
        ("GTO 4 GTO 0 f SST 4 EEX 2 * STO 2 g GSB", "042- 43 32"),
        ("f SST C", "043-42,21,13"),
        ("STO 3 R/S GSB 1 GSB 2 CHS STO 3 g GSB", "050- 43 32"),
        ("f SST D", "051-42,21,14"),
        ("STO 4 R/S 1 STO 4 GSB 1 RCL 3 GSB 2 x<>y / CHS STO 4 g GSB", "063- 43 32"),
        ("f SST E", "064-42,21,15"),
        ("STO 5 R/S GSB 1 RCL + 3 RCL / 7 CHS STO 5 g GSB", "072- 43 32"),
        ("f SST 1 g 4 1", "074-43, 4, 1"),
        ("1 RCL 2 g yx", "077- 43 14"),
        ("f SST 3 STO 8 1 STO 0 + g - 4", "083-43,30, 4"),
        ("GTO 0 STO 6 g 6 0", "086-43, 6, 0"),
        ("STO 0 RCL 1 CHS yx STO 7 1 x<>y - g *", "095- 43 20"),
        ("GTO 0 RCL * 0 RCL 4 RCL / 8", "099-45,10, 8"),
        ("* g 6 1 g GSB RCL + 3", "103-45,40, 3"),
        ("f SST 2 RCL 5 RCL * 7", "106-45,20, 7"),
        ("+ g GSB", "108- 43 32"),
    ];

    /// <summary>
    /// Pages 34 and 35: $155 in a savings account at 5¾% compounded monthly for nine years,
    /// then the rate needed to reach $275 instead, which SOLVE finds.
    /// </summary>
    [Fact]
    public void AnnuitiesSavingsAccount()
    {
        Check([.. AnnuitiesProgram, .. AnnuitiesSavings]);
    }

    /// <summary>
    /// The keys and displays of the savings example, which also sets the display to two
    /// places, User mode and end-of-period payments for the examples after it.
    /// </summary>
    private static readonly (string Keys, string? Shows)[] AnnuitiesSavings =
    [
        ("g R/S", null),
        ("f x<>y", null),
        ("f 7 2", null),
        ("f RCL", null),
        ("g 5 0", null),
        ("9 ENTER 12 * A", "108.00"),
        ("5.75 ENTER 12 / B", "0.48"),
        ("155 CHS C", "-155.00"),
        ("E R/S", "259.74"),
        ("275 E", "275.00"),
        ("B R/S", "0.53"),
        ("12 *", "6.39"),
    ];

    /// <summary>Page 35: the monthly payment that pays off a 30-year, $30,000 mortgage at 13%.</summary>
    [Fact]
    public void AnnuitiesMortgagePayment()
    {
        (string Keys, string? Shows)[] before = [.. AnnuitiesProgram, .. AnnuitiesSavings];
        Check([.. KeysOnly(before), .. AnnuitiesMortgage]);
    }

    /// <summary>The keys and displays of the mortgage example.</summary>
    private static readonly (string Keys, string? Shows)[] AnnuitiesMortgage =
    [
        ("f x<>y", null),
        ("30 ENTER 12 * A", "360.00"),
        ("13 ENTER 12 / B", "1.08"),
        ("30000 C", "30,000.00"),
        ("D R/S", "-331.86"),
    ];

    /// <summary>
    /// Page 36: the balloon payment that pays off a $3,600 loan after 36 payments of $100 at
    /// 10%. The handbook prints the loan as -3600.00, without the comma the display shows.
    /// </summary>
    [Fact]
    public void AnnuitiesBalloonPayment()
    {
        (string Keys, string? Shows)[] before = [.. AnnuitiesProgram, .. AnnuitiesSavings, .. AnnuitiesMortgage];
        Check([.. KeysOnly(before), .. AnnuitiesBalloon]);
    }

    /// <summary>The keys and displays of the balloon payment example.</summary>
    private static readonly (string Keys, string? Shows)[] AnnuitiesBalloon =
    [
        ("f x<>y", null),
        ("36 A", "36.00"),
        ("10 ENTER 12 / B", "0.83"),
        ("3600 CHS C", "-3,600.00"),
        ("100 D", "100.00"),
        ("E R/S", "675.27"),
    ];

    /// <summary>
    /// Pages 36 and 37: a $50,000 loan at 14% over 360 months. The payment, the balance left
    /// after the 24th payment, and the interest accrued between the 12th and the 24th. <c>TAN</c>
    /// after STO or RCL is the index register, I.
    /// </summary>
    [Fact]
    public void AnnuitiesRemainingBalanceAndInterest()
    {
        (string Keys, string? Shows)[] before = [.. AnnuitiesProgram, .. AnnuitiesSavings, .. AnnuitiesMortgage, .. AnnuitiesBalloon];
        Check([.. KeysOnly(before), .. AnnuitiesLoan]);
    }

    /// <summary>The keys and displays of the $50,000 loan example.</summary>
    private static readonly (string Keys, string? Shows)[] AnnuitiesLoan =
    [
        ("f x<>y", null),
        ("360 A", "360.00"),
        ("14 ENTER 12 / B", "1.17"),
        ("50000 CHS C", "-50,000.00"),
        ("D R/S", "592.44"),
        ("24 A", "24.00"),
        ("E R/S", "49,749.56"),
        ("STO TAN", "49,749.56"),
        ("12 A", "12.00"),
        ("E R/S", "49,883.48"),
        ("RCL TAN", "49,749.56"),
        ("-", "133.92"),
        ("RCL 4", "592.44"),
        ("12 *", "7,109.23"),
        ("x<>y -", "6,975.31"),
    ];

    /// <summary>
    /// Pages 38 and 39: a lease with payments at the start of each month. The payment that
    /// yields 13% on a $63,000 computer sold for $10,000 after five years, the payment if it
    /// costs $70,000, and the yield, which SOLVE finds, if the payment is $1,500.
    /// </summary>
    [Fact]
    public void AnnuitiesLeaseWithPaymentsInAdvance()
    {
        (string Keys, string? Shows)[] before = [.. AnnuitiesProgram, .. AnnuitiesSavings, .. AnnuitiesMortgage,
            .. AnnuitiesBalloon, .. AnnuitiesLoan];
        Check(
        [
            .. KeysOnly(before),
            ("f x<>y", null),
            ("g 4 0", null),
            ("5 ENTER 12 * A", "60.00"),
            ("13 ENTER 12 / B", "1.08"),
            ("63000 CHS C", "-63,000.00"),
            ("10000 E", "10,000.00"),
            ("D R/S", "1,300.16"),
            ("70000 CHS C", "-70,000.00"),
            ("D R/S", "1,457.73"),
            ("1500 D", "1,500.00"),
            ("B R/S", "1.18"),
            ("12 *", "14.12"),
            ("f RCL", "14.12"),
        ]);
    }

    /// <summary>
    /// Pages 40 to 42: the discounted cash flow program. The flows are kept in matrix C, an
    /// amount and a count in each row. A gives the net present value at a rate, and B the
    /// internal rate of return, which SOLVE finds.
    /// </summary>
    private static readonly (string Keys, string? Shows)[] CashFlowProgram =
    [
        ("g R/S", null),
        ("f Rdn", "000-"),
        ("f SST A", "001-42,21,11"),
        ("EEX 2 / GSB 2 R/S", "006- 31"),
        ("f SST B", "007-42,21,12"),
        ("1 ENTER EEX CHS 3 f / 2", "013-42,10, 2"),
        ("GTO 1 GTO 0", "015- 22 0"),
        ("f SST 1", "016-42,21, 1"),
        ("EEX 2 * R/S", "020- 31"),
        ("f SST 2", "021-42,21, 2"),
        ("g 5 0", "022-43, 5, 0"),
        ("STO 2 1 STO 4 + g - 4", "027-43,30, 4"),
        ("GTO 0 STO 3 0 STO 5 f CHS 1", "032-42,16, 1"),
        ("f SST 3 g 6 0", "034-43, 6, 0"),
        ("GTO 7 GSB 6 RCL 2 g *", "038- 43 20"),
        ("GTO 4 1 + GSB 6 CHS yx STO 4 1 x<>y - RCL / 2", "049-45,10, 2"),
        ("RCL * 3", "050-45,20, 3"),
        ("GTO 5", "051- 22 5"),
        ("f SST 4 x<>y GSB 6", "054- 32 6"),
        ("f SST 5 * STO + 5", "057-44,40, 5"),
        ("RCL 4 STO * 3", "059-44,20, 3"),
        ("GTO 3", "060- 22 3"),
        ("f SST 6", "061-42,21, 6"),
        ("f RCL RCL C", "062u 45 13"),
        ("f RCL g GSB", "063- 43 32"),
        ("g 4 0", "064-43, 4, 0"),
        ("g GSB", "065- 43 32"),
        ("f SST 7 RCL 5 g GSB", "068- 43 32"),
    ];

    /// <summary>
    /// Pages 43 and 44: a duplex bought for $80,000 and sold after seven years. Its net
    /// present value at 9% is negative, and its rate of return comes to 8.04%.
    /// </summary>
    [Fact]
    public void CashFlowsOfADuplex()
    {
        Check([.. CashFlowProgram, .. CashFlowDuplex]);
    }

    /// <summary>
    /// The keys and displays of the duplex example, which sets the display to two places
    /// and User mode for the example after it.
    /// </summary>
    private static readonly (string Keys, string? Shows)[] CashFlowDuplex =
    [
        ("g R/S", null),
        ("f 7 2", null),
        ("5 f SIN COS", "5.00"),
        ("6 ENTER 2", "2"),
        ("f SIN C", "2.00"),
        ("f CHS 1", "2.00"),
        ("f RCL", "2.00"),
        ("80000 CHS STO C", "-80,000.00"),
        ("1 STO C", "1.00"),
        ("600 CHS STO C", "-600.00"),
        ("1 STO C", "1.00"),
        ("6500 STO C", "6,500.00"),
        ("1 STO C", "1.00"),
        ("8000 STO C", "8,000.00"),
        ("2 STO C", "2.00"),
        ("7500 STO C", "7,500.00"),
        ("2 STO C", "2.00"),
        ("91000 STO C", "91,000.00"),
        ("1 STO C", "1.00"),
        ("9", "9"),
        ("A", "-4,108.06"),
        ("B", "8.04"),
    ];

    /// <summary>
    /// Page 44: $620,000,000 invested for ten years of $100,000,000 and five of $5,000,000.
    /// Its rate of return, by SOLVE, shown to two places and then four.
    /// </summary>
    [Fact]
    public void CashFlowsOfALargeInvestment()
    {
        (string Keys, string? Shows)[] before = [.. CashFlowProgram, .. CashFlowDuplex];
        Check(
        [
            .. KeysOnly(before),
            ("3 ENTER 2", "2"),
            ("f SIN C", "2.00"),
            ("f CHS 1", "2.00"),
            ("620000000 CHS", "-620,000,000"),
            ("STO C", "-620,000,000.0"),
            ("1 STO C", "1.00"),
            ("100000000 STO C", "100,000,000.0"),
            ("10 STO C", "10.00"),
            ("5000000 STO C", "5,000,000.00"),
            ("5 STO C", "5.00"),
            ("B", "10.06"),
            ("f 7 4", "10.0649"),
            ("f RCL", "10.0649"),
        ]);
    }

    /// <summary>
    /// Pages 51 to 54: the integral of x·e^-x from zero to infinity, by subdividing the
    /// interval. SOLVE finds where the integrand underflows, about 228. The integral is then
    /// taken over 0 to 10 in SCI 3 and over 10 to 228 in SCI 0, and Σ+ adds the two
    /// approximations and their uncertainties.
    /// </summary>
    [Fact]
    public void IntegralBySubdividingTheInterval()
    {
        Check(IntegralBySubdividing);
    }

    /// <summary>
    /// The keys and displays of the subdivided integral, which leaves its subroutine in
    /// memory and the display in SCI 3 for the example after it.
    /// </summary>
    private static readonly (string Keys, string? Shows)[] IntegralBySubdividing =
    [
        ("g R/S", null),
        ("f Rdn", "000-"),
        ("f SST 1", "001-42,21, 1"),
        ("CHS", "002- 16"),
        ("ex", "003- 12"),
        ("*", "004- 20"),
        ("g GSB", "005- 43 32"),
        ("g R/S", null),
        ("f 8 3", null),
        ("EEX 3", "1 03"),
        ("ENTER ENTER ENTER", "1.000 03"),
        ("GSB 1", "0.000 00"),
        ("300 ENTER", "3.000 02"),
        ("ENTER ENTER", "3.000 02"),
        ("GSB 1", "0.000 00"),
        ("200 ENTER", "2.000 02"),
        ("ENTER ENTER", "2.000 02"),
        ("GSB 1", "2.768 -85"),
        ("225 ENTER", "2.250 02"),
        ("ENTER ENTER", "2.250 02"),
        ("GSB 1", "4.324 -96"),
        ("Rdn", "2.250 02"),
        ("f / 1", "2.280 02"),
        ("7 f SIN COS", "7.000 00"),
        ("f GSB", "0.000 00"),
        ("0 ENTER", "0.000 00"),
        ("10", "10"),
        ("f * 1", "9.995 -01"),
        ("S+", "1.000 00"),
        ("x<>y", "1.841 -04"),
        ("Rdn Rdn", "1.000 01"),
        ("228", "228"),
        ("f 8 0", "2. 02"),
        ("f * 1", "5. -04"),
        ("f 8 3", "5.328 -04"),
        ("x<>y", "7.568 -05"),
        ("x<>y", "5.328 -04"),
        ("S+", "2.000 00"),
        ("RCL S+", "1.000 00"),
        ("x<>y", "2.598 -04"),
    ];

    /// <summary>
    /// Pages 54 and 55: the same integral after substituting e^-x = u³, which makes it the
    /// integral of 9u²·ln u from 1 to 0. The new subroutine goes in ahead of the old one.
    /// </summary>
    [Fact]
    public void IntegralByTransformingTheVariable()
    {
        Check(
        [
            .. KeysOnly(IntegralBySubdividing),
            ("g R/S", "000-"),
            ("f SST 3", "001-42,21, 3"),
            ("g ex", "002- 43 12"),
            ("x<>y", "003- 34"),
            ("g sqrt", "004- 43 11"),
            ("*", "005- 20"),
            ("9", "006- 9"),
            ("*", "007- 20"),
            ("g GSB", "008- 43 32"),
            ("g R/S", null),
            ("1 ENTER", "1.000 00"),
            ("0", "0"),
            ("f * 3", "1.000 00"),
            ("x<>y", "3.020 -04"),
        ]);
    }

    /// <summary>
    /// Pages 60 to 64: the Normal distribution and error function program, which integrates
    /// two different functions, and both examples that use it.
    /// </summary>
    [Fact]
    public void NormalDistributionByIntegration()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST sqrt", "001-42,21,11"),
            ("STO 2", "002- 44 2"),
            ("CHS", "003- 16"),
            ("GTO 2", "004- 22 2"),
            ("f SST ex", "005-42,21,12"),
            ("STO 2", "006- 44 2"),
            ("f SST 2", "007-42,21, 2"),
            ("2", "008- 2"),
            ("sqrt", "009- 11"),
            ("/", "010- 10"),
            ("GSB 10x", "011- 32 13"),
            ("2", "012- 2"),
            ("/", "013- 10"),
            ("RCL 2", "014- 45 2"),
            ("STO 0", "015- 44 0"),
            ("Rdn", "016- 33"),
            ("g GSB", "017- 43 32"),
            ("f SST 10x", "018-42,21,13"),
            ("1", "019- 1"),
            ("GSB 4", "020- 32 4"),
            ("g 61", "021-43, 6, 1"),
            ("GTO 5", "022- 22 5"),
            ("1", "023- 1"),
            ("-", "024- 30"),
            ("f SST 5", "025-42,21, 5"),
            ("CHS", "026- 16"),
            ("g GSB", "027- 43 32"),
            ("f SST 1/x", "028-42,21,15"),
            ("0", "029- 0"),
            ("f SST 4", "030-42,21, 4"),
            ("g 51", "031-43, 5, 1"),
            ("STO 1", "032- 44 1"),
            ("x<>y", "033- 34"),
            ("STO 0", "034- 44 0"),
            ("g CHS", "035- 43 16"),
            ("1", "036- 1"),
            (".", "037- 48"),
            ("6", "038- 6"),
            ("g - 8", "039-43,30, 8"),
            ("GTO 6", "040- 22 6"),
            ("0", "041- 0"),
            ("RCL 0", "042- 45 0"),
            ("f * 0", "043-42,20, 0"),
            ("2", "044- 2"),
            ("*", "045- 20"),
            ("f SST 3", "046-42,21, 3"),
            ("g EEX", "047- 43 26"),
            ("sqrt", "048- 11"),
            ("/", "049- 10"),
            ("g GSB", "050- 43 32"),
            ("f SST 6", "051-42,21, 6"),
            ("g 41", "052-43, 4, 1"),
            ("0", "053- 0"),
            ("RCL 0", "054- 45 0"),
            ("g sqrt", "055- 43 11"),
            ("CHS", "056- 16"),
            ("ex", "057- 12"),
            ("f * 1", "058-42,20, 1"),
            ("GSB 3", "059- 32 3"),
            ("RCL 0", "060- 45 0"),
            ("ENTER", "061- 36"),
            ("g CHS", "062- 43 16"),
            ("/", "063- 10"),
            ("*", "064- 20"),
            ("RCL 1", "065- 45 1"),
            ("g ENTER", "066- 43 36"),
            ("-", "067- 30"),
            ("+", "068- 40"),
            ("CHS", "069- 16"),
            ("g GSB", "070- 43 32"),
            ("f SST 0", "071-42,21, 0"),
            ("g sqrt", "072- 43 11"),
            ("CHS", "073- 16"),
            ("ex", "074- 12"),
            ("g GSB", "075- 43 32"),
            ("f SST 1", "076-42,21, 1"),
            ("g *", "077- 43 20"),
            ("g GSB", "078- 43 32"),
            ("g ex", "079- 43 12"),
            ("CHS", "080- 16"),
            ("sqrt", "081- 11"),
            ("1/x", "082- 15"),
            ("g GSB", "083- 43 32"),
            ("g R/S f 83", null),
            ("20 f ex", "2.754 -89"),
            ("1.234 f sqrt", "8.914 -01"),
            (".5 f 1/x", "5.205 -01"),
            ("2 ENTER", "2.000 00"),
            ("2.151 -", "-1.510 -01"),
            ("1.085 /", "-1.392 -01"),
            ("f sqrt", "4.447 -01"),
            ("STO 3", "4.447 -01"),
            ("3 ENTER", "3.000 00"),
            ("2.151 -", "8.490 -01"),
            ("1.085 /", "7.825 -01"),
            ("f sqrt", "7.830 -01"),
            ("RCL 3", "4.447 -01"),
            ("-", "3.384 -01"),
            ("f 74", "0.3384"),
        ]);
    }

    /// <summary>
    /// Pages 66 to 68: a program for ln Γ(z) by a continued fraction, with seven constants
    /// in R0 to R6. It gives ln Γ(4.2), which agrees with the logarithm of 3.2! to all ten
    /// digits, and then, with no change, both parts of ln Γ(1 + 5i) in Complex mode.
    /// </summary>
    [Fact]
    public void LogGammaOfRealAndComplexArguments()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST A", "001-42,21,11"),
            ("6", "002- 6"),
            ("STO TAN", "003- 44 25"),
            ("x<>y ENTER ENTER ENTER", "007- 36"),
            ("RCL 6", "008- 45 6"),
            ("f SST 1", "009-42,21, 1"),
            ("+", "010- 40"),
            ("RCL COS", "011- 45 24"),
            ("x<>y /", "013- 10"),
            ("f 5 TAN", "014-42, 5,25"),
            ("GTO 1", "015- 22 1"),
            ("RCL 0 + x<>y -", "019- 30"),
            ("g ENTER", "020- 43 36"),
            ("g ex", "021- 43 12"),
            ("g ENTER", "022- 43 36"),
            (".", "023- 48"),
            ("5 - * +", "027- 40"),
            ("g GSB", "028- 43 32"),
            ("g R/S", null),
            ("2 g EEX *", "6.2832"),
            ("g ex 2 /", "0.9189"),
            ("STO 0", "0.9189"),
            ("12 1/x STO 1", "0.0833"),
            ("30 1/x STO 2", "0.0333"),
            ("53 ENTER 210 /", "0.2524"),
            ("STO 3", "0.2524"),
            ("195 ENTER 371 /", "0.5256"),
            ("STO 4", "0.5256"),
            ("1.011523068 STO 5", "1.0115"),
            ("1.517473649 STO 6", "1.5175"),
            ("4.2 f A", "2.0486"),
            ("f 7 9", "2.048555637"),
            ("3.2 f 0", "7.756689536"),
            ("g ex", "2.048555637"),
            ("1 ENTER", "1.000000000"),
            ("5 f TAN", "1.000000000"),
            ("f A", "-6.130324145"),
            ("f -", "3.815898575"),
            ("f 7 4", "3.8159"),
        ]);
    }

    /// <summary>
    /// Pages 78 to 80: the program for the nth roots of a complex number, used for three of
    /// the hundredth roots of 1.
    /// </summary>
    [Fact]
    public void RootsOfAComplexNumber()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST sqrt", "001-42,21,11"),
            ("x<>y", "002- 34"),
            ("1/x", "003- 15"),
            ("g ENTER", "004- 43 36"),
            ("Rdn", "005- 33"),
            ("g 48", "006-43, 4, 8"),
            ("yx", "007- 14"),
            ("STO 2", "008- 44 2"),
            ("f -", "009- 42 30"),
            ("STO 3", "010- 44 3"),
            ("3", "011- 3"),
            ("6", "012- 6"),
            ("0", "013- 0"),
            ("g Rdn", "014- 43 33"),
            ("/", "015- 10"),
            ("STO 4", "016- 44 4"),
            ("0", "017- 0"),
            ("STO TAN", "018- 44 25"),
            ("f SST 0", "019-42,21, 0"),
            ("RCL 4", "020- 45 4"),
            ("RCL * TAN", "021-45,20,25"),
            ("f -", "022- 42 30"),
            ("g bsp", "023- 43 35"),
            ("1", "024- 1"),
            ("g 7", "025- 43 7"),
            ("f 1", "026- 42 1"),
            ("RCL 2", "027- 45 2"),
            ("RCL 3", "028- 45 3"),
            ("f TAN", "029- 42 25"),
            ("*", "030- 20"),
            ("RCL TAN", "031- 45 25"),
            ("x<>y", "032- 34"),
            ("1", "033- 1"),
            ("STO + TAN", "034-44,40,25"),
            ("Rdn", "035- 33"),
            ("R/S", "036- 31"),
            ("GTO 0", "037- 22 0"),
            ("g R/S", null),
            ("100 ENTER 1", "1"),
            ("f sqrt", "1.0000"),
            ("f COS", "held 0.0000"),
            ("R/S", "0.9980"),
            ("f COS", "held 0.0628"),
            ("50 STO TAN", "50.0000"),
            ("R/S", "-1.0000"),
            ("f COS", "held 0.0000"),
        ]);
    }

    /// <summary>
    /// Pages 81 to 85: the complex roots of z + 9 + 8e^-z = 0 by Newton's iteration. A gives
    /// the first guess A(n), B one step of the iteration, and C the residual. The handbook
    /// keys the root for n = 0 and tabulates the guesses and roots for n = 1 to 5, which
    /// are taken here after four steps each. Its table rounds the residuals to one digit,
    /// so only the first is compared.
    /// </summary>
    [Fact]
    public void ComplexRootsOfAnEquation()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST A", "001-42,21,11"),
            ("g 5 8", "002-43, 5, 8"),
            ("ENTER + . 5 +", "007- 40"),
            ("g EEX", "008- 43 26"),
            ("* ENTER STO 1", "011- 44 1"),
            ("8 / g ex", "014- 43 12"),
            ("CHS STO 0 x<>y", "017- 34"),
            ("f TAN", "018- 42 25"),
            ("g GSB", "019- 43 32"),
            ("f SST B", "020-42,21,12"),
            ("ENTER ENTER RCL 1", "023- 45 1"),
            ("f -", "024- 42 30"),
            ("x<>y 9 + /", "028- 10"),
            ("g ENTER x<>y g ex", "031- 43 12"),
            ("* x<>y RCL 1 f -", "035- 42 30"),
            ("RCL + 0", "036-45,40, 0"),
            ("- g ENTER", "038- 43 36"),
            ("Rdn", "039- 33"),
            ("+ x<>y 1 0 + / +", "046- 40"),
            ("g GSB", "047- 43 32"),
            ("f SST C", "048-42,21,13"),
            ("ENTER ex 9 g ENTER", "052- 43 36"),
            ("+ 8 x<>y / +", "057- 40"),
            ("g CHS", "058- 43 16"),
            ("g GSB", "059- 43 32"),
            ("g R/S", null),
            ("f RCL", null),
            ("0 A", "1.6279"),
            ("B", "-0.1487"),
            ("B", "-0.1497"),
            ("B", "-0.1497"),
            ("f COS", "held 2.8319"),
            ("C", "1.0000 -10"),
            ("x<>y", "-0.1497"),
            ("1 A", "0.0184"),
            ("f COS", "held 7.8540"),
            ("B B B B", "-0.4198"),
            ("f COS", "held 8.6361"),
            ("2 A", "-0.5694"),
            ("f COS", "held 14.1372"),
            ("B B B B", "-0.7430"),
            ("f COS", "held 14.6504"),
            ("3 A", "-0.9371"),
            ("f COS", "held 20.4204"),
            ("B B B B", "-1.0236"),
            ("f COS", "held 20.7868"),
            ("4 A", "-1.2054"),
            ("f COS", "held 26.7035"),
            ("B B B B", "-1.2553"),
            ("f COS", "held 26.9830"),
            ("5 A", "-1.4167"),
            ("f COS", "held 32.9867"),
            ("B B B B", "-1.4486"),
            ("f COS", "held 33.2103"),
            ("f RCL", null),
        ]);
    }

    /// <summary>
    /// Pages 85 to 89: a program for the integral of a complex function along a straight
    /// line, which runs ∫ twice, once for each part. The example integrates
    /// e^(iz) / (z + 1/z) from 1 to 1 + 6i in SCI 2, giving both integrals and both
    /// uncertainties.
    /// </summary>
    [Fact]
    public void ContourIntegral()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST A", "001-42,21,11"),
            ("x<>y - STO 4", "004- 44 4"),
            ("f -", "005- 42 30"),
            ("STO 5 g ENTER", "007- 43 36"),
            ("STO 6 f - STO 7", "010- 44 7"),
            ("0 ENTER 1", "013- 1"),
            ("f * 0", "014-42,20, 0"),
            ("STO 2 Rdn STO 3 Rdn", "018- 33"),
            ("f * 1", "019-42,20, 1"),
            ("RCL 2 f TAN", "021- 42 25"),
            ("x<>y RCL 3 f TAN x<>y", "025- 34"),
            ("g GSB", "026- 43 32"),
            ("f SST 0", "027-42,21, 0"),
            ("GSB 1", "028- 32 1"),
            ("f -", "029- 42 30"),
            ("g GSB", "030- 43 32"),
            ("f SST 1", "031-42,21, 1"),
            ("RCL 4 RCL 5 f TAN", "034- 42 25"),
            ("* RCL 6 RCL 7 f TAN", "038- 42 25"),
            ("+", "039- 40"),
            ("GSB B", "040- 32 12"),
            ("RCL 4 RCL 5 f TAN *", "044- 20"),
            ("g GSB", "045- 43 32"),
            ("f SST B", "046-42,21,12"),
            ("1/x", "047- 15"),
            ("g ENTER + g ENTER", "050- 43 36"),
            ("1 f -", "052- 42 30"),
            ("* ex x<>y /", "056- 10"),
            ("g GSB", "057- 43 32"),
            ("g R/S", null),
            ("f 8 2", null),
            ("1 ENTER", "1.00 00"),
            ("1 ENTER 6", "6"),
            ("f TAN", "1.00 00"),
            ("f A", "-3.24 -01"),
            ("f COS", "held 3.82 -01"),
            ("x<>y", "7.87 -04"),
            ("f COS", "held 1.23 -03"),
            ("f 7 4", "0.0008"),
        ]);
    }

    /// <summary>
    /// Pages 89 to 94: a program that follows a streamline of a complex potential. For each
    /// evenly spaced x it has SOLVE find the y that keeps Im(P(z)) constant, and it stores
    /// the points in matrix A. The example is P(z) = 1/z + z through -2 + 0.1i, nine points
    /// half a unit apart; the handbook tabulates matrix A, which is read back here.
    /// </summary>
    [Fact]
    public void StreamlineOfAComplexPotential()
    {
        Check(Streamline);
    }

    /// <summary>The keys and displays of the streamline example, kept for the example after it.</summary>
    private static readonly (string Keys, string? Shows)[] Streamline =
    [
        ("g R/S", null),
        ("f Rdn", "000-"),
        ("f SST A", "001-42,21,11"),
        ("Rdn STO 4 Rdn 2", "005- 2"),
        ("f SIN A", "006-42,23,11"),
        ("g bsp", "007- 43 35"),
        ("STO CHS A", "008-44,16,11"),
        ("STO TAN", "009- 44 25"),
        ("f CHS 1", "010-42,16, 1"),
        ("g Rdn", "011- 43 33"),
        ("STO 2", "012- 44 2"),
        ("f RCL STO A", "013u 44 11"),
        ("f RCL f -", "014- 42 30"),
        ("STO 3", "015- 44 3"),
        ("f RCL STO A", "016u 44 11"),
        ("f RCL GTO 1", "017- 22 1"),
        ("f SST 0", "018-42,21, 0"),
        ("RCL CHS A", "019-45,16,11"),
        ("g GSB", "020- 43 32"),
        ("f SST 1", "021-42,21, 1"),
        ("f -", "022- 42 30"),
        ("GSB B", "023- 32 12"),
        ("STO 5", "024- 44 5"),
        ("f SST 2", "025-42,21, 2"),
        ("1 STO + TAN", "027-44,40,25"),
        ("RCL 4 RCL TAN", "029- 45 25"),
        ("* RCL 2 + STO 6 RCL 3 ENTER", "035- 36"),
        ("f / 3", "036-42,10, 3"),
        ("GTO 4", "037- 22 4"),
        ("1 STO - TAN", "039-44,30,25"),
        ("4 STO / 4", "041-44,10, 4"),
        ("STO * TAN", "042-44,20,25"),
        ("GTO 2", "043- 22 2"),
        ("f SST 4", "044-42,21, 4"),
        ("RCL 6 f R/S", "046- 42 31"),
        ("f RCL STO A", "047u 44 11"),
        ("f RCL Rdn", "048- 33"),
        ("f R/S", "049- 42 31"),
        ("STO 3", "050- 44 3"),
        ("f RCL STO A", "051u 44 11"),
        ("f RCL GTO 2", "052- 22 2"),
        ("GTO 0", "053- 22 0"),
        ("f SST 3", "054-42,21, 3"),
        ("RCL 6 x<>y f TAN", "057- 42 25"),
        ("GSB B", "058- 32 12"),
        ("RCL 5 -", "060- 30"),
        ("g GSB", "061- 43 32"),
        ("f SST B", "062-42,21,12"),
        ("ENTER 1/x +", "065- 40"),
        ("f -", "066- 42 30"),
        ("g GSB", "067- 43 32"),
        ("g R/S", null),
        ("9 ENTER", "9.0000"),
        (".5 ENTER", "0.5000"),
        ("2 CHS ENTER", "-2.0000"),
        (".1 f TAN", "-2.0000"),
        ("f A", "A 9 2"),
        ("g 5 8", "A 9 2"),
        ("f CHS 1", null),
        ("f RCL", null),
        ("RCL A", "-2.0000"),
        ("RCL A", "0.1000"),
        ("RCL A", "-1.5000"),
        ("RCL A", "0.1343"),
        ("RCL A", "-1.0000"),
        ("RCL A", "0.4484"),
        ("RCL A", "-0.5000"),
        ("RCL A", "0.9161"),
        ("RCL A", "0.0000"),
        ("RCL A", "1.0382"),
        ("RCL A", "0.5000"),
        ("RCL A", "0.9161"),
        ("RCL A", "1.0000"),
        ("RCL A", "0.4484"),
        ("RCL A", "1.5000"),
        ("RCL A", "0.1343"),
        ("RCL A", "2.0000"),
        ("RCL A", "0.1000"),
        ("f RCL", null),
    ];

    /// <summary>
    /// Page 95: the equipotential line of the same potential from 2 + i, going left. The
    /// handbook gives no keystrokes, only the six points left in matrix A. No y exists for
    /// x below about 1.86, so SOLVE fails and the program cuts its step by four each time.
    /// </summary>
    [Fact]
    public void EquipotentialLineOfAComplexPotential()
    {
        Check(
        [
            .. KeysOnly(Streamline),
            ("GTO CHS 066", null),
            ("g R/S", "066- 42 30"),
            ("bsp", "065- 40"),
            ("g R/S", null),
            ("6 ENTER", null),
            (".5 CHS ENTER", null),
            ("2 ENTER", null),
            ("1 f TAN", null),
            ("f A", "A 6 2"),
            ("g 5 8", "A 6 2"),
            ("f CHS 1", null),
            ("f RCL", null),
            ("RCL A", "2.0000"),
            ("RCL A", "1.0000"),
            ("RCL A", "1.8750"),
            ("RCL A", "0.2362"),
            ("RCL A", "1.8672"),
            ("RCL A", "0.1342"),
            ("RCL A", "1.8652"),
            ("RCL A", "0.0941"),
            ("RCL A", "1.8647"),
            ("RCL A", "0.0811"),
            ("RCL A", "1.8646"),
            ("RCL A", "0.0775"),
            ("f RCL", null),
        ]);
    }

    /// <summary>
    /// Page 119: a program that makes the matrix named in the Index register an identity
    /// matrix. The handbook lists the program without an example, so it is run here on a
    /// three by three matrix B, whose elements are then read back.
    /// </summary>
    [Fact]
    public void IdentityMatrix()
    {
        Check(
        [
            .. IdentityMatrixSteps,
            ("f CHS 1", null),
            ("f RCL", null),
            ("RCL B", "1.0000"),
            ("RCL B", "0.0000"),
            ("RCL B", "0.0000"),
            ("RCL B", "0.0000"),
            ("RCL B", "1.0000"),
            ("RCL B", "0.0000"),
            ("RCL B", "0.0000"),
            ("RCL B", "0.0000"),
            ("RCL B", "1.0000"),
            ("f RCL", null),
        ]);
    }

    /// <summary>
    /// The identity matrix program and its run on matrix B, which the next example uses as
    /// its right-hand side.
    /// </summary>
    private static readonly (string Keys, string? Shows)[] IdentityMatrixSteps =
    [
        ("g R/S", null),
        ("f Rdn", "000-"),
        ("f SST 8", "001-42,21, 8"),
        ("f CHS 1", "002-42,16, 1"),
        ("f SST 9", "003-42,21, 9"),
        ("RCL 0", "004- 45 0"),
        ("RCL 1", "005- 45 1"),
        ("g - 6", "006-43,30, 6"),
        ("g bsp", "007- 43 35"),
        ("g - 5", "008-43,30, 5"),
        ("EEX", "009- 26"),
        ("f RCL STO COS", "010u 44 24"),
        ("f RCL GTO 9", "011- 22 9"),
        ("g GSB", "012- 43 32"),
        ("g R/S", null),
        ("3 ENTER f SIN B", null),
        ("RCL CHS B", "b 3 3"),
        ("STO TAN", "b 3 3"),
        ("GSB 8", null),
    ];

    /// <summary>
    /// Pages 119 to 121: one step of residual correction. The program solves AX = B, works
    /// out the residual with MATRIX 6 and corrects the solution. With B an identity matrix
    /// it inverts A: matrix C holds the uncorrected inverse, right to seven digits, and B
    /// the corrected one, right to ten. The handbook prints ten digits of each element. The
    /// display in FIX 9 shows nine places, which rounds one element of each matrix.
    /// </summary>
    [Fact]
    public void OneStepResidualCorrection()
    {
        Check(
        [
            .. KeysOnly(IdentityMatrixSteps),
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST A", "001-42,21,11"),
            ("RCL CHS A", "002-45,16,11"),
            ("STO CHS D", "003-44,16,14"),
            ("RCL CHS B", "004-45,16,12"),
            ("RCL CHS D", "005-45,16,14"),
            ("f EEX C", "006-42,26,13"),
            ("/", "007- 10"),
            ("f EEX B", "008-42,26,12"),
            ("f CHS 6", "009-42,16, 6"),
            ("RCL CHS D", "010-45,16,14"),
            ("/", "011- 10"),
            ("RCL CHS C", "012-45,16,13"),
            ("+", "013- 40"),
            ("g GSB", "014- 43 32"),
            ("g R/S", null),
            ("3 ENTER f SIN A", null),
            ("f CHS 1", null),
            ("f RCL", null),
            ("33 STO A", null),
            ("16 STO A", null),
            ("72 STO A", null),
            ("24 CHS STO A", null),
            ("10 CHS STO A", null),
            ("57 CHS STO A", null),
            ("8 CHS STO A", null),
            ("4 CHS STO A", null),
            ("17 CHS STO A", null),
            ("f RCL", null),
            ("GSB A", "b 3 3"),
            ("f 7 9", null),
            ("f CHS 1", null),
            ("f RCL", null),
            ("RCL C", "-9.666666881"),
            ("RCL C", "-2.666666726"),
            ("RCL C", "-32.00000071"),
            ("RCL C", "8.000000167"),
            ("RCL C", "2.500000046"),
            ("RCL C", "25.50000055"),
            ("RCL C", "2.666666728"),
            ("RCL C", "0.666666684"),
            ("RCL C", "9.000000203"),
            ("f RCL", null),
            ("f CHS 1", null),
            ("f RCL", null),
            ("RCL B", "-9.666666667"),
            ("RCL B", "-2.666666667"),
            ("RCL B", "-32.00000000"),
            ("RCL B", "8.000000000"),
            ("RCL B", "2.500000000"),
            ("RCL B", "25.50000000"),
            ("RCL B", "2.666666667"),
            ("RCL B", "0.666666667"),
            ("RCL B", "9.000000000"),
            ("f RCL", null),
        ]);
    }

    /// <summary>
    /// Pages 122 to 127: Newton's method for two nonlinear equations, the limits of an
    /// unbiased test of a variance. Each pass fills the vector f and the matrix F, one of
    /// whose entries needs ∫, solves F d = f by matrix division, and shows the lengths of
    /// f and d from MATRIX 8. The handbook keys the first pass, with n = 11 and a = 0.05 in
    /// SCI 4, and tabulates three more. Its table gives those lengths to four digits, which
    /// the five shown here round to.
    /// </summary>
    [Fact]
    public void SystemOfNonlinearEquations()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST A", "001-42,21,11"),
            ("2 ENTER f SIN C", "004-42,23,13"),
            ("1 f SIN B", "006-42,23,12"),
            ("GSB B", "007- 32 12"),
            ("RCL CHS A RCL CHS B RCL CHS C", "010-45,16,13"),
            ("f EEX D", "011-42,26,14"),
            ("/ f EEX A", "013-42,26,11"),
            ("- g ENTER", "015- 43 36"),
            ("f CHS 8", "016-42,16, 8"),
            ("RCL CHS B f CHS 8", "018-42,16, 8"),
            ("g GSB", "019- 43 32"),
            ("f SST B", "020-42,21,12"),
            ("f CHS 1", "021-42,16, 1"),
            ("f RCL RCL A", "022u 45 11"),
            ("f RCL STO 4", "023- 44 4"),
            ("f RCL RCL A", "024u 45 11"),
            ("f RCL STO 5 STO 5 -", "027- 30"),
            ("RCL 5 RCL / 4", "029-45,10, 4"),
            ("g ex RCL 2 1 - * +", "035- 40"),
            ("STO B", "036- 44 12"),
            ("1 RCL 2 1 - RCL / 4 -", "042- 30"),
            ("f RCL STO C", "043u 44 13"),
            ("f RCL RCL 2 1 - RCL / 5", "047-45,10, 5"),
            ("1 -", "049- 30"),
            ("f RCL STO C", "050u 44 13"),
            ("f RCL RCL 4 RCL 5 f * C", "053-42,20,13"),
            ("RCL 3 1 - 2 *", "058- 20"),
            ("RCL 2 3 - 2 / f 0", "064- 42 0"),
            ("* + STO B", "067- 44 12"),
            ("RCL 4 GSB C CHS", "070- 16"),
            ("f RCL STO C", "071u 44 13"),
            ("f RCL RCL 5 GSB C", "073- 32 13"),
            ("f RCL STO C", "074u 44 13"),
            ("f RCL g GSB", "075- 43 32"),
            ("g GSB", "076- 43 32"),
            ("f SST C", "077-42,21,13"),
            ("2 / CHS ex g ENTER CHS", "083- 16"),
            ("RCL 2 3 - 2 / yx *", "090- 20"),
            ("g GSB", "091- 43 32"),
            ("g R/S", null),
            ("5 f SIN COS", "5.0000"),
            ("11 STO 2", "11.0000"),
            (".05 STO 3", "0.0500"),
            ("2 ENTER 1", "1"),
            ("f SIN A", "1.0000"),
            ("f RCL", "1.0000"),
            ("f CHS 1", "1.0000"),
            ("3.25 STO A", "3.2500"),
            ("20.5 STO A", "20.5000"),
            ("f 8 4", "2.0500 01"),
            ("A", "1.1677 00"),
            ("Rdn", "1.0980 00"),
            ("RCL A", "3.5519 00"),
            ("RCL A", "2.1556 01"),
            ("A", "1.1047 -01"),
            ("Rdn", "1.7397 -01"),
            ("RCL A", "3.5169 00"),
            ("RCL A", "2.1726 01"),
            ("A", "1.9184 -03"),
            ("Rdn", "2.8526 -03"),
            ("RCL A", "3.5162 00"),
            ("RCL A", "2.1729 01"),
            ("A", "6.0208 -07"),
            ("Rdn", "9.5424 -07"),
            ("RCL A", "3.5162 00"),
            ("RCL A", "2.1729 01"),
            ("f 7 4", null),
            ("f RCL", null),
        ]);
    }

    /// <summary>
    /// Pages 128 to 131: four complex equations, the loop currents of a filter network, by
    /// the method for systems too large to solve directly. The four by four complex matrix
    /// goes into A as four by eight, is transformed with Py,x and MATRIX 2 and inverted,
    /// and the inverse is cut back to make room for the right-hand side. The currents then
    /// come out of C in polar form, and the output voltage is 5.3494 at -2.4212 degrees.
    /// The handbook keys only the first and last elements of A. The rest follow from its
    /// circuit matrix and are keyed here the same way.
    /// </summary>
    [Fact]
    public void LargeSystemOfComplexEquations()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", null),
            ("g R/S", null),
            ("0 f SIN COS", "0.0000"),
            ("f CHS 0", "0.0000"),
            ("4 ENTER 8", "8"),
            ("f SIN A", "8.0000"),
            ("f CHS 1", "8.0000"),
            ("f RCL", "8.0000"),
            ("100 STO A", "100.0000"),
            ("150 ENTER", "150.0000"),
            ("800 ENTER 3 /", "266.6667"),
            ("- STO A", "-116.6667"),
            ("0 STO A", "0.0000"),
            ("800 ENTER 3 /", "266.6667"),
            ("STO A", "266.6667"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("800 ENTER 3 /", "266.6667"),
            ("STO A", "266.6667"),
            ("EEX 6 STO A", "1,000,000.000"),
            ("150 ENTER", "150.0000"),
            ("800 ENTER 3 /", "266.6667"),
            ("- STO A", "-116.6667"),
            ("1 CHS EEX 6 STO A", "-1,000,000.000"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("1 CHS EEX 6 STO A", "-1,000,000.000"),
            ("0 STO A", "0.0000"),
            ("EEX 6 STO A", "1,000,000.000"),
            ("150 ENTER", "150.0000"),
            ("8 ENTER 3 /", "2.6667"),
            ("- STO A", "147.3333"),
            ("0 STO A", "0.0000"),
            ("150 CHS STO A", "-150.0000"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("0 STO A", "0.0000"),
            ("150 CHS STO A", "-150.0000"),
            ("EEX 5 STO A", "100,000.0000"),
            ("150 ENTER", "150.0000"),
            ("8 ENTER 3 /", "2.6667"),
            ("- STO A", "147.3333"),
            ("RCL CHS A", "A 4 8"),
            ("f +", "A 8 4"),
            ("f CHS 2", "A 8 8"),
            ("STO EEX", "A 8 8"),
            ("f 1/x", "A 8 8"),
            ("4 ENTER 8", "8"),
            ("f SIN A", "8.0000"),
            ("4 ENTER 2", "2"),
            ("f SIN B", "2.0000"),
            ("f CHS 1", "2.0000"),
            ("10 STO B", "10.0000"),
            ("RCL CHS A", "A 4 8"),
            ("RCL CHS B", "b 4 2"),
            ("f +", "b 8 1"),
            ("f CHS 2", "b 8 2"),
            ("f EEX C", "b 8 2"),
            ("*", "C 4 2"),
            ("f CHS 4", "C 2 4"),
            ("f CHS 2", "C 2 8"),
            ("1 ENTER 8", "8"),
            ("f SIN C", "8.0000"),
            ("RCL EEX", "C 1 8"),
            ("f CHS 4", "C 8 1"),
            ("g +", "C 4 2"),
            ("f CHS 1", "C 4 2"),
            ("f 8 4", "C 4 2"),
            ("RCL C", "1.9950 -04"),
            ("RCL C", "4.0964 -03"),
            ("x<>y g 1", "4.1013 -03"),
            ("x<>y", "8.7212 01"),
            ("RCL C", "-1.4489 -03"),
            ("RCL C", "-3.5633 -02"),
            ("x<>y g 1", "3.5662 -02"),
            ("x<>y", "-9.2328 01"),
            ("RCL C", "-1.4541 -03"),
            ("RCL C", "-3.5633 -02"),
            ("x<>y g 1", "3.5662 -02"),
            ("x<>y", "-9.2337 01"),
            ("RCL C", "5.3446 -05"),
            ("RCL C", "-2.2599 -06"),
            ("x<>y g 1", "5.3494 -05"),
            ("x<>y", "-2.4212 00"),
            ("x<>y EEX 5 *", "5.3494 00"),
            ("f 7 4", "5.3494"),
            ("f RCL", "5.3494"),
        ]);
    }

    /// <summary>
    /// Pages 131 to 140: least squares by the normal equations. The program fits a linear
    /// model to the data in A and B, leaving the residual and regression sums of squares
    /// and an estimate of the variance on the stack, the parameters in D and their
    /// covariances in C. The example fits the yearly change in consumer prices to the
    /// change in producer prices and the unemployment rate, then drops a variable at a time
    /// by transposing A, redimensioning it and transposing it back. The handbook keys only
    /// the first and last of the data. The rest are from its table, keyed the same way,
    /// and step 1 of its instructions, 1 DIM (i), is keyed before its example.
    /// </summary>
    [Fact]
    public void LeastSquaresByNormalEquations()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST A", "001-42,21,11"),
            ("RCL CHS B", "002-45,16,12"),
            ("f CHS 8", "003-42,16, 8"),
            ("g sqrt", "004- 43 11"),
            ("RCL CHS A", "005-45,16,11"),
            ("ENTER", "006- 36"),
            ("f EEX C", "007-42,26,13"),
            ("f CHS 5", "008-42,16, 5"),
            ("g ENTER", "009- 43 36"),
            ("RCL CHS B", "010-45,16,12"),
            ("f EEX D", "011-42,26,14"),
            ("f CHS 5", "012-42,16, 5"),
            ("x<>y", "013- 34"),
            ("/", "014- 10"),
            ("RCL CHS A", "015-45,16,11"),
            ("x<>y", "016- 34"),
            ("f EEX B", "017-42,26,12"),
            ("f CHS 6", "018-42,16, 6"),
            ("f CHS 8", "019-42,16, 8"),
            ("g sqrt", "020- 43 11"),
            ("RCL f SIN A", "021-45,23,11"),
            ("-", "022- 30"),
            ("/", "023- 10"),
            ("ENTER", "024- 36"),
            ("ENTER", "025- 36"),
            ("RCL CHS C", "026-45,16,13"),
            ("f EEX C", "027-42,26,13"),
            ("/", "028- 10"),
            ("g Rdn", "029- 43 33"),
            ("RCL CHS B", "030-45,16,12"),
            ("f CHS 8", "031-42,16, 8"),
            ("g sqrt", "032- 43 11"),
            ("-", "033- 30"),
            ("g ENTER", "034- 43 36"),
            ("g GSB", "035- 43 32"),
            ("f SST B", "036-42,21,12"),
            ("RCL CHS A", "037-45,16,11"),
            ("RCL CHS D", "038-45,16,14"),
            ("CHS", "039- 16"),
            ("f EEX B", "040-42,26,12"),
            ("f CHS 6", "041-42,16, 6"),
            ("RCL CHS D", "042-45,16,14"),
            ("CHS", "043- 16"),
            ("g GSB", "044- 43 32"),
            ("g R/S", null),
            ("1 f SIN COS", "1.0000"),
            ("f CHS 0", null),
            ("11 ENTER 3", "3"),
            ("f SIN A", "3.0000"),
            ("11 ENTER 1", "1"),
            ("f SIN B", "1.0000"),
            ("f CHS 1", "1.0000"),
            ("f RCL", "1.0000"),
            ("1 STO A", "1.0000"),
            ("3.9 STO A", "3.9000"),
            ("3.5 STO A", "3.5000"),
            ("1 STO A", "1.0000"),
            ("3.7 STO A", "3.7000"),
            ("4.9 STO A", "4.9000"),
            ("1 STO A", "1.0000"),
            ("3.3 STO A", "3.3000"),
            ("5.9 STO A", "5.9000"),
            ("1 STO A", "1.0000"),
            ("4.5 STO A", "4.5000"),
            ("5.6 STO A", "5.6000"),
            ("1 STO A", "1.0000"),
            ("13.1 STO A", "13.1000"),
            ("4.9 STO A", "4.9000"),
            ("1 STO A", "1.0000"),
            ("18.9 STO A", "18.9000"),
            ("5.6 STO A", "5.6000"),
            ("1 STO A", "1.0000"),
            ("9.2 STO A", "9.2000"),
            ("8.5 STO A", "8.5000"),
            ("1 STO A", "1.0000"),
            ("4.6 STO A", "4.6000"),
            ("7.7 STO A", "7.7000"),
            ("1 STO A", "1.0000"),
            ("6.1 STO A", "6.1000"),
            ("7 STO A", "7.0000"),
            ("1 STO A", "1.0000"),
            ("7.8 STO A", "7.8000"),
            ("6 STO A", "6.0000"),
            ("1 STO A", "1.0000"),
            ("19.3 STO A", "19.3000"),
            ("5.8 STO A", "5.8000"),
            ("5.4 STO B", "5.4000"),
            ("5.9 STO B", "5.9000"),
            ("4.3 STO B", "4.3000"),
            ("3.3 STO B", "3.3000"),
            ("6.2 STO B", "6.2000"),
            ("11 STO B", "11.0000"),
            ("9.1 STO B", "9.1000"),
            ("5.8 STO B", "5.8000"),
            ("6.5 STO B", "6.5000"),
            ("7.6 STO B", "7.6000"),
            ("11.5 STO B", "11.5000"),
            ("A f 7 9", "13.51217504"),
            ("Rdn", "587.9878252"),
            ("Rdn Rdn", "1.689021880"),
            ("RCL D", "1.245864326"),
            ("RCL D", "0.379758235"),
            ("RCL D", "0.413552218"),
            ("B", "d 3 1"),
            ("RCL CHS A", "A 11 3"),
            ("f CHS 4", "A 3 11"),
            ("2 ENTER 11", "11"),
            ("f SIN A", "11.00000000"),
            ("RCL CHS A", "A 2 11"),
            ("f CHS 4", "A 11 2"),
            ("A", "16.78680552"),
            ("Rdn", "584.7131947"),
            ("Rdn Rdn", "1.865200613"),
            ("RCL D", "3.701730745"),
            ("RCL D", "0.380094935"),
            ("B", "d 2 1"),
            ("RCL CHS A", "A 11 2"),
            ("f CHS 4", "A 2 11"),
            ("1 ENTER 11", "11"),
            ("f SIN A", "11.00000000"),
            ("RCL CHS A", "A 1 11"),
            ("f CHS 4", "A 11 1"),
            ("A", "68.08545454"),
            ("Rdn", "533.4145457"),
            ("Rdn Rdn", "6.808545454"),
            ("RCL D", "6.963636364"),
            ("f RCL", "6.963636364"),
            ("f 7 4", "6.9636"),
        ]);
    }

    /// <summary>
    /// Pages 140 to 148: least squares a row at a time, by orthogonal factorization. Each
    /// row of data goes into the last row of A, and the program rotates it into the
    /// triangle above, working the rotation in Complex mode, so any number of rows fits in
    /// a five by four matrix. The example refits the consumer price data, getting the
    /// parameters of the last example to within 3 in the ninth digit, then adds the row
    /// for 1968. The handbook keys the first and last of the eleven rows. The rest are
    /// from its table, keyed the same way.
    /// </summary>
    [Fact]
    public void LeastSquaresBySuccessiveRows()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST A", "001-42,21,11"),
            ("STO 2", "002- 44 2"),
            ("1", "003- 1"),
            ("STO 1", "004- 44 1"),
            ("f SST 4", "005-42,21, 4"),
            ("RCL f SIN A", "006-45,23,11"),
            ("x<>y", "007- 34"),
            ("STO 0", "008- 44 0"),
            ("f SST 5", "009-42,21, 5"),
            ("RCL 1", "010- 45 1"),
            ("R/S", "011- 31"),
            ("RCL 2", "012- 45 2"),
            ("*", "013- 20"),
            ("f RCL STO A", "014u 44 11"),
            ("f RCL", null),
            ("GTO 5", "015- 22 5"),
            ("GTO 4", "016- 22 4"),
            ("f SST B", "017-42,21,12"),
            ("RCL f SIN A", "018-45,23,11"),
            ("x<>y", "019- 34"),
            ("STO 2", "020- 44 2"),
            ("f CHS 1", "021-42,16, 1"),
            ("f SST 1", "022-42,21, 1"),
            ("g 5 0", "023-43, 5, 0"),
            ("RCL 2", "024- 45 2"),
            ("RCL 0", "025- 45 0"),
            ("RCL g A", "026-45,43,11"),
            ("RCL A", "027- 45 11"),
            ("g - 2", "028-43,30, 2"),
            ("g 4 0", "029-43, 4, 0"),
            ("g CHS", "030- 43 16"),
            ("g 1", "031- 43 1"),
            ("g bsp", "032- 43 35"),
            ("1", "033- 1"),
            ("f 1", "034- 42 1"),
            ("g 6 0", "035-43, 6, 0"),
            ("CHS", "036- 16"),
            ("f TAN", "037- 42 25"),
            ("Rdn", "038- 33"),
            ("f SST 2", "039-42,21, 2"),
            ("g Rdn", "040- 43 33"),
            ("RCL A", "041- 45 11"),
            ("RCL 2", "042- 45 2"),
            ("RCL 1", "043- 45 1"),
            ("RCL g A", "044-45,43,11"),
            ("f TAN", "045- 42 25"),
            ("*", "046- 20"),
            ("RCL 2", "047- 45 2"),
            ("RCL 1", "048- 45 1"),
            ("STO g A", "049-44,43,11"),
            ("f -", "050- 42 30"),
            ("f RCL STO A", "051u 44 11"),
            ("f RCL", null),
            ("RCL 1", "052- 45 1"),
            ("RCL 0", "053- 45 0"),
            ("g /", "054- 43 10"),
            ("GTO 2", "055- 22 2"),
            ("g 5 8", "056-43, 5, 8"),
            ("STO 1", "057- 44 1"),
            ("RCL 2", "058- 45 2"),
            ("g /", "059- 43 10"),
            ("g GSB", "060- 43 32"),
            ("GTO 1", "061- 22 1"),
            ("f SST C", "062-42,21,13"),
            ("RCL f SIN A", "063-45,23,11"),
            ("ENTER", "064- 36"),
            ("f SIN A", "065-42,23,11"),
            ("STO 0", "066- 44 0"),
            ("STO 1", "067- 44 1"),
            ("1", "068- 1"),
            ("f SIN C", "069-42,23,13"),
            ("0", "070- 0"),
            ("STO CHS C", "071-44,16,13"),
            ("EEX", "072- 26"),
            ("9", "073- 9"),
            ("9", "074- 9"),
            ("CHS", "075- 16"),
            ("RCL A", "076- 45 11"),
            ("g *", "077- 43 20"),
            ("Rdn", "078- 33"),
            ("CHS", "079- 16"),
            ("RCL 0", "080- 45 0"),
            ("1", "081- 1"),
            ("STO g C", "082-44,43,13"),
            ("RCL CHS C", "083-45,16,13"),
            ("RCL CHS A", "084-45,16,11"),
            ("f EEX C", "085-42,26,13"),
            ("/", "086- 10"),
            ("RCL 0", "087- 45 0"),
            ("1", "088- 1"),
            ("+", "089- 40"),
            ("RCL 0", "090- 45 0"),
            ("f SIN A", "091-42,23,11"),
            ("1", "092- 1"),
            ("-", "093- 30"),
            ("1", "094- 1"),
            ("f SIN C", "095-42,23,13"),
            ("RCL A", "096- 45 11"),
            ("f CHS 1", "097-42,16, 1"),
            ("g GSB", "098- 43 32"),
            ("g R/S", null),
            ("2 f SIN COS", "2.0000"),
            ("f RCL", "2.0000"),
            ("f CHS 0", "2.0000"),
            ("5 ENTER 4", "4"),
            ("f SIN A", "4.0000"),
            ("0 STO CHS A", "0.0000"),
            ("1 A", "1.0000"),
            ("1 R/S", "2.0000"),
            ("3.9 R/S", "3.0000"),
            ("3.5 R/S", "4.0000"),
            ("5.4 R/S", "1.0000"),
            ("B", "5.0000"),
            ("1 A", "1.0000"),
            ("1 R/S", "2.0000"),
            ("3.7 R/S", "3.0000"),
            ("4.9 R/S", "4.0000"),
            ("5.9 R/S", "1.0000"),
            ("B", "5.0000"),
            ("1 A", "1.0000"),
            ("1 R/S", "2.0000"),
            ("3.3 R/S", "3.0000"),
            ("5.9 R/S", "4.0000"),
            ("4.3 R/S", "1.0000"),
            ("B", "5.0000"),
            ("1 A", "1.0000"),
            ("1 R/S", "2.0000"),
            ("4.5 R/S", "3.0000"),
            ("5.6 R/S", "4.0000"),
            ("3.3 R/S", "1.0000"),
            ("B", "5.0000"),
            ("1 A", "1.0000"),
            ("1 R/S", "2.0000"),
            ("13.1 R/S", "3.0000"),
            ("4.9 R/S", "4.0000"),
            ("6.2 R/S", "1.0000"),
            ("B", "5.0000"),
            ("1 A", "1.0000"),
            ("1 R/S", "2.0000"),
            ("18.9 R/S", "3.0000"),
            ("5.6 R/S", "4.0000"),
            ("11 R/S", "1.0000"),
            ("B", "5.0000"),
            ("1 A", "1.0000"),
            ("1 R/S", "2.0000"),
            ("9.2 R/S", "3.0000"),
            ("8.5 R/S", "4.0000"),
            ("9.1 R/S", "1.0000"),
            ("B", "5.0000"),
            ("1 A", "1.0000"),
            ("1 R/S", "2.0000"),
            ("4.6 R/S", "3.0000"),
            ("7.7 R/S", "4.0000"),
            ("5.8 R/S", "1.0000"),
            ("B", "5.0000"),
            ("1 A", "1.0000"),
            ("1 R/S", "2.0000"),
            ("6.1 R/S", "3.0000"),
            ("7 R/S", "4.0000"),
            ("6.5 R/S", "1.0000"),
            ("B", "5.0000"),
            ("1 A", "1.0000"),
            ("1 R/S", "2.0000"),
            ("7.8 R/S", "3.0000"),
            ("6 R/S", "4.0000"),
            ("7.6 R/S", "1.0000"),
            ("B", "5.0000"),
            ("1 A", "1.0000"),
            ("1 R/S", "2.0000"),
            ("19.3 R/S", "3.0000"),
            ("5.8 R/S", "4.0000"),
            ("11.5 R/S", "1.0000"),
            ("B", "5.0000"),
            ("C", "3.6759"),
            ("f 7 9", "3.675891055"),
            ("g sqrt", "13.51217505"),
            ("RCL C", "1.245864306"),
            ("RCL C", "0.379758235"),
            ("RCL C", "0.413552221"),
            ("1 A", "1.000000000"),
            ("1 R/S", "2.000000000"),
            ("2.5 R/S", "3.000000000"),
            ("3.6 R/S", "4.000000000"),
            ("4.2 R/S", "1.000000000"),
            ("B", "5.000000000"),
            ("C", "3.700256908"),
            ("g sqrt", "13.69190119"),
            ("RCL C", "1.581596327"),
            ("RCL C", "0.373826487"),
            ("RCL C", "0.370971848"),
            ("f 7 4", "0.3710"),
            ("f RCL", "0.3710"),
        ]);
    }

    /// <summary>
    /// Pages 148 to 155: the eigenvalues of a symmetric matrix. Each pass builds a skew
    /// matrix from the off-diagonal elements, turns it into an orthogonal Q by a matrix
    /// division, and replaces A by its transform, then stops to show how far A is from
    /// diagonal. The example is the three by three matrix of a quadratic surface. After
    /// six passes the diagonal holds the eigenvalues, and what is left off it is down
    /// near 1E-9, which is rounding error and so agrees only if every step rounds alike.
    /// </summary>
    [Fact]
    public void EigenvaluesOfASymmetricMatrix()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST A", "001-42,21,11"),
            ("RCL CHS A", "002-45,16,11"),
            ("STO CHS B", "003-44,16,12"),
            ("STO CHS C", "004-44,16,13"),
            ("f CHS 4", "005-42,16, 4"),
            ("RCL CHS B", "006-45,16,12"),
            ("STO EEX", "007- 44 26"),
            ("+", "008- 40"),
            ("2", "009- 2"),
            ("/", "010- 10"),
            ("STO CHS A", "011-44,16,11"),
            ("f CHS 8", "012-42,16, 8"),
            ("STO 2", "013- 44 2"),
            ("g bsp", "014- 43 35"),
            ("STO 3", "015- 44 3"),
            ("STO CHS C", "016-44,16,13"),
            ("f CHS 1", "017-42,16, 1"),
            ("f SST 0", "018-42,21, 0"),
            ("RCL 0", "019- 45 0"),
            ("RCL 1", "020- 45 1"),
            ("g - 5", "021-43,30, 5"),
            ("GTO 3", "022- 22 3"),
            ("g - 7", "023-43,30, 7"),
            ("GTO 1", "024- 22 1"),
            ("x<>y", "025- 34"),
            ("RCL g B", "026-45,43,12"),
            ("CHS", "027- 16"),
            ("f RCL STO B", "028u 44 12"),
            ("f RCL", null),
            ("GTO 0", "029- 22 0"),
            ("f SST 1", "030-42,21, 1"),
            ("RCL g A", "031-45,43,11"),
            ("g CHS", "032- 43 16"),
            ("STO + 3", "033-44,40, 3"),
            ("g ENTER", "034- 43 36"),
            ("ENTER", "035- 36"),
            ("+", "036- 40"),
            ("RCL 0", "037- 45 0"),
            ("ENTER", "038- 36"),
            ("RCL g A", "039-45,43,11"),
            ("RCL 1", "040- 45 1"),
            ("ENTER", "041- 36"),
            ("RCL g A", "042-45,43,11"),
            ("-", "043- 30"),
            ("g - 3", "044-43,30, 3"),
            ("GTO 2", "045- 22 2"),
            ("CHS", "046- 16"),
            ("x<>y", "047- 34"),
            ("CHS", "048- 16"),
            ("x<>y", "049- 34"),
            ("f SST 2", "050-42,21, 2"),
            ("g 1", "051- 43 1"),
            ("g bsp", "052- 43 35"),
            ("4", "053- 4"),
            ("/", "054- 10"),
            ("TAN", "055- 25"),
            ("f RCL STO B", "056u 44 12"),
            ("f RCL", null),
            ("GTO 0", "057- 22 0"),
            ("f SST 3", "058-42,21, 3"),
            ("1", "059- 1"),
            ("STO C", "060- 44 13"),
            ("f RCL STO B", "061u 44 12"),
            ("f RCL", null),
            ("GTO 0", "062- 22 0"),
            ("RCL 3", "063- 45 3"),
            ("RCL / 2", "064-45,10, 2"),
            ("R/S", "065- 31"),
            ("2", "066- 2"),
            ("RCL CHS B", "067-45,16,12"),
            ("/", "068- 10"),
            ("RCL CHS C", "069-45,16,13"),
            ("-", "070- 30"),
            ("RCL CHS A", "071-45,16,11"),
            ("f EEX C", "072-42,26,13"),
            ("f CHS 5", "073-42,16, 5"),
            ("RCL CHS B", "074-45,16,12"),
            ("f EEX A", "075-42,26,11"),
            ("*", "076- 20"),
            ("GTO A", "077- 22 11"),
            ("g R/S", null),
            ("4 f SIN COS", "4.0000"),
            ("f RCL", "4.0000"),
            ("3 ENTER f SIN A", "3.0000"),
            ("f CHS 1", "3.0000"),
            ("0 STO A", "0.0000"),
            ("1 STO A", "1.0000"),
            ("2 STO A", "2.0000"),
            ("1 STO A", "1.0000"),
            ("2 STO A", "2.0000"),
            ("3 STO A", "3.0000"),
            ("2 STO A", "2.0000"),
            ("3 STO A", "3.0000"),
            ("4 STO A", "4.0000"),
            ("A", "0.8660"),
            ("R/S", "0.2304"),
            ("R/S", "0.1039"),
            ("R/S", "0.0060"),
            ("R/S", "3.0463 -05"),
            ("R/S", "5.8257 -10"),
            ("RCL A", "-0.8730"),
            ("RCL A", "-9.0006 -10"),
            ("RCL A", "-2.0637 -09"),
            ("RCL A", "-9.0006 -10"),
            ("RCL A", "9.3429 -11"),
            ("RCL A", "1.0725 -09"),
            ("RCL A", "-2.0637 -09"),
            ("RCL A", "1.0725 -09"),
            ("RCL A", "6.8730"),
            ("f RCL", "6.8730"),
        ]);
    }

    /// <summary>
    /// Pages 155 to 159: an eigenvector by inverse iteration. The program divides a
    /// vector of random numbers by A less the eigenvalue, scales the result by its row
    /// norm and repeats, stopping each time to show how far the vector moved. The example
    /// finds the three eigenvectors of the last example's matrix. The handbook warns that
    /// the norms depend on the random number seed. Its own are those of a calculator
    /// just reset, as this one is.
    /// </summary>
    [Fact]
    public void EigenvectorsOfASymmetricMatrix()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST C", "001-42,21,13"),
            ("STO 2", "002- 44 2"),
            ("RCL CHS A", "003-45,16,11"),
            ("STO CHS B", "004-44,16,12"),
            ("RCL f SIN A", "005-45,23,11"),
            ("STO 0", "006- 44 0"),
            ("f SST 4", "007-42,21, 4"),
            ("RCL 0", "008- 45 0"),
            ("STO 1", "009- 44 1"),
            ("RCL B", "010- 45 12"),
            ("RCL - 2", "011-45,30, 2"),
            ("STO B", "012- 44 12"),
            ("f 5 0", "013-42, 5, 0"),
            ("GTO 4", "014- 22 4"),
            ("RCL f SIN A", "015-45,23,11"),
            ("1", "016- 1"),
            ("f SIN C", "017-42,23,13"),
            ("f CHS 1", "018-42,16, 1"),
            ("f SST 5", "019-42,21, 5"),
            ("f ENTER", "020- 42 36"),
            ("f RCL STO C", "021u 44 13"),
            ("f RCL", null),
            ("GTO 5", "022- 22 5"),
            ("f SST 6", "023-42,21, 6"),
            ("RCL CHS C", "024-45,16,13"),
            ("STO CHS D", "025-44,16,14"),
            ("STO EEX", "026- 44 26"),
            ("RCL CHS B", "027-45,16,12"),
            ("/", "028- 10"),
            ("ENTER", "029- 36"),
            ("f CHS 7", "030-42,16, 7"),
            ("/", "031- 10"),
            ("f CHS 1", "032-42,16, 1"),
            ("f SST 7", "033-42,21, 7"),
            ("f RCL RCL C", "034u 45 13"),
            ("f RCL", null),
            ("ENTER", "035- 36"),
            ("g CHS", "036- 43 16"),
            ("1", "037- 1"),
            ("g - 6", "038-43,30, 6"),
            ("GTO 7", "039- 22 7"),
            ("RCL CHS C", "040-45,16,13"),
            ("g ENTER", "041- 43 36"),
            ("/", "042- 10"),
            ("RCL CHS D", "043-45,16,14"),
            ("STO EEX", "044- 44 26"),
            ("-", "045- 30"),
            ("f CHS 7", "046-42,16, 7"),
            ("f CHS 1", "047-42,16, 1"),
            ("R/S", "048- 31"),
            ("GTO 6", "049- 22 6"),
            ("g R/S", null),
            ("2 f SIN COS", "2.0000"),
            ("f RCL", "2.0000"),
            ("3 ENTER f SIN A", "3.0000"),
            ("f CHS 1", "3.0000"),
            ("0 STO A", "0.0000"),
            ("1 STO A", "1.0000"),
            ("2 STO A", "2.0000"),
            ("1 STO A", "1.0000"),
            ("2 STO A", "2.0000"),
            ("3 STO A", "3.0000"),
            ("2 STO A", "2.0000"),
            ("3 STO A", "3.0000"),
            ("4 STO A", "4.0000"),
            (".8730 CHS", "-0.8730"),
            ("C", "0.8982"),
            ("R/S", "0.0001"),
            ("R/S", "2.4000 -09"),
            ("R/S", "1.0000 -10"),
            ("R/S", "0.0000"),
            ("RCL C", "1.0000"),
            ("RCL C", "0.2254"),
            ("RCL C", "-0.5492"),
            ("0 C", "0.8485"),
            ("R/S", "0.0000"),
            ("RCL C", "-0.5000"),
            ("RCL C", "1.0000"),
            ("RCL C", "-0.5000"),
            ("6.8730 C", "0.7371"),
            ("R/S", "1.9372 -06"),
            ("R/S", "1.0000 -10"),
            ("R/S", "0.0000"),
            ("RCL C", "0.3923"),
            ("RCL C", "0.6961"),
            ("RCL C", "1.0000"),
            ("f RCL", "1.0000"),
        ]);
    }

    /// <summary>
    /// Page 159: the sixteen lines that store the eigenvalues in E, keyed after the last
    /// two programs as lines 127 to 142, then the handbook's steps for using the three
    /// together. It shows no displays for those steps. The eigenvalues and the first
    /// eigenvector are the ones its two examples give.
    /// </summary>
    [Fact]
    public void EigenvaluesStoredForTheEigenvectorProgram()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST A", "001-42,21,11"),
            ("RCL CHS A", "002-45,16,11"),
            ("STO CHS B", "003-44,16,12"),
            ("STO CHS C", "004-44,16,13"),
            ("f CHS 4", "005-42,16, 4"),
            ("RCL CHS B", "006-45,16,12"),
            ("STO EEX", "007- 44 26"),
            ("+", "008- 40"),
            ("2", "009- 2"),
            ("/", "010- 10"),
            ("STO CHS A", "011-44,16,11"),
            ("f CHS 8", "012-42,16, 8"),
            ("STO 2", "013- 44 2"),
            ("g bsp", "014- 43 35"),
            ("STO 3", "015- 44 3"),
            ("STO CHS C", "016-44,16,13"),
            ("f CHS 1", "017-42,16, 1"),
            ("f SST 0", "018-42,21, 0"),
            ("RCL 0", "019- 45 0"),
            ("RCL 1", "020- 45 1"),
            ("g - 5", "021-43,30, 5"),
            ("GTO 3", "022- 22 3"),
            ("g - 7", "023-43,30, 7"),
            ("GTO 1", "024- 22 1"),
            ("x<>y", "025- 34"),
            ("RCL g B", "026-45,43,12"),
            ("CHS", "027- 16"),
            ("f RCL STO B", "028u 44 12"),
            ("f RCL", null),
            ("GTO 0", "029- 22 0"),
            ("f SST 1", "030-42,21, 1"),
            ("RCL g A", "031-45,43,11"),
            ("g CHS", "032- 43 16"),
            ("STO + 3", "033-44,40, 3"),
            ("g ENTER", "034- 43 36"),
            ("ENTER", "035- 36"),
            ("+", "036- 40"),
            ("RCL 0", "037- 45 0"),
            ("ENTER", "038- 36"),
            ("RCL g A", "039-45,43,11"),
            ("RCL 1", "040- 45 1"),
            ("ENTER", "041- 36"),
            ("RCL g A", "042-45,43,11"),
            ("-", "043- 30"),
            ("g - 3", "044-43,30, 3"),
            ("GTO 2", "045- 22 2"),
            ("CHS", "046- 16"),
            ("x<>y", "047- 34"),
            ("CHS", "048- 16"),
            ("x<>y", "049- 34"),
            ("f SST 2", "050-42,21, 2"),
            ("g 1", "051- 43 1"),
            ("g bsp", "052- 43 35"),
            ("4", "053- 4"),
            ("/", "054- 10"),
            ("TAN", "055- 25"),
            ("f RCL STO B", "056u 44 12"),
            ("f RCL", null),
            ("GTO 0", "057- 22 0"),
            ("f SST 3", "058-42,21, 3"),
            ("1", "059- 1"),
            ("STO C", "060- 44 13"),
            ("f RCL STO B", "061u 44 12"),
            ("f RCL", null),
            ("GTO 0", "062- 22 0"),
            ("RCL 3", "063- 45 3"),
            ("RCL / 2", "064-45,10, 2"),
            ("R/S", "065- 31"),
            ("2", "066- 2"),
            ("RCL CHS B", "067-45,16,12"),
            ("/", "068- 10"),
            ("RCL CHS C", "069-45,16,13"),
            ("-", "070- 30"),
            ("RCL CHS A", "071-45,16,11"),
            ("f EEX C", "072-42,26,13"),
            ("f CHS 5", "073-42,16, 5"),
            ("RCL CHS B", "074-45,16,12"),
            ("f EEX A", "075-42,26,11"),
            ("*", "076- 20"),
            ("GTO A", "077- 22 11"),
            ("f SST C", "078-42,21,13"),
            ("STO 2", "079- 44 2"),
            ("RCL CHS A", "080-45,16,11"),
            ("STO CHS B", "081-44,16,12"),
            ("RCL f SIN A", "082-45,23,11"),
            ("STO 0", "083- 44 0"),
            ("f SST 4", "084-42,21, 4"),
            ("RCL 0", "085- 45 0"),
            ("STO 1", "086- 44 1"),
            ("RCL B", "087- 45 12"),
            ("RCL - 2", "088-45,30, 2"),
            ("STO B", "089- 44 12"),
            ("f 5 0", "090-42, 5, 0"),
            ("GTO 4", "091- 22 4"),
            ("RCL f SIN A", "092-45,23,11"),
            ("1", "093- 1"),
            ("f SIN C", "094-42,23,13"),
            ("f CHS 1", "095-42,16, 1"),
            ("f SST 5", "096-42,21, 5"),
            ("f ENTER", "097- 42 36"),
            ("f RCL STO C", "098u 44 13"),
            ("f RCL", null),
            ("GTO 5", "099- 22 5"),
            ("f SST 6", "100-42,21, 6"),
            ("RCL CHS C", "101-45,16,13"),
            ("STO CHS D", "102-44,16,14"),
            ("STO EEX", "103- 44 26"),
            ("RCL CHS B", "104-45,16,12"),
            ("/", "105- 10"),
            ("ENTER", "106- 36"),
            ("f CHS 7", "107-42,16, 7"),
            ("/", "108- 10"),
            ("f CHS 1", "109-42,16, 1"),
            ("f SST 7", "110-42,21, 7"),
            ("f RCL RCL C", "111u 45 13"),
            ("f RCL", null),
            ("ENTER", "112- 36"),
            ("g CHS", "113- 43 16"),
            ("1", "114- 1"),
            ("g - 6", "115-43,30, 6"),
            ("GTO 7", "116- 22 7"),
            ("RCL CHS C", "117-45,16,13"),
            ("g ENTER", "118- 43 36"),
            ("/", "119- 10"),
            ("RCL CHS D", "120-45,16,14"),
            ("STO EEX", "121- 44 26"),
            ("-", "122- 30"),
            ("f CHS 7", "123-42,16, 7"),
            ("f CHS 1", "124-42,16, 1"),
            ("R/S", "125- 31"),
            ("GTO 6", "126- 22 6"),
            ("f SST E", "127-42,21,15"),
            ("RCL f SIN A", "128-45,23,11"),
            ("STO 0", "129- 44 0"),
            ("1", "130- 1"),
            ("f SIN E", "131-42,23,15"),
            ("f SST 8", "132-42,21, 8"),
            ("RCL 0", "133- 45 0"),
            ("ENTER", "134- 36"),
            ("RCL g A", "135-45,43,11"),
            ("RCL 0", "136- 45 0"),
            ("1", "137- 1"),
            ("STO g E", "138-44,43,15"),
            ("f 5 0", "139-42, 5, 0"),
            ("GTO 8", "140- 22 8"),
            ("f CHS 1", "141-42,16, 1"),
            ("g GSB", "142- 43 32"),
            ("g R/S", null),
            ("4 f SIN COS", "4.0000"),
            ("f RCL", "4.0000"),
            ("3 ENTER f SIN A", "3.0000"),
            ("f CHS 1", "3.0000"),
            ("0 STO A", "0.0000"),
            ("1 STO A", "1.0000"),
            ("2 STO A", "2.0000"),
            ("1 STO A", "1.0000"),
            ("2 STO A", "2.0000"),
            ("3 STO A", "3.0000"),
            ("2 STO A", "2.0000"),
            ("3 STO A", "3.0000"),
            ("4 STO A", "4.0000"),
            ("A", "0.8660"),
            ("R/S", "0.2304"),
            ("R/S", "0.1039"),
            ("R/S", "0.0060"),
            ("R/S", "3.0463 -05"),
            ("R/S", "5.8257 -10"),
            ("E", null),
            ("RCL E", "-0.8730"),
            ("RCL E", "9.3429 -11"),
            ("RCL E", "6.8730"),
            ("0 STO A", "0.0000"),
            ("1 STO A", "1.0000"),
            ("2 STO A", "2.0000"),
            ("1 STO A", "1.0000"),
            ("2 STO A", "2.0000"),
            ("3 STO A", "3.0000"),
            ("2 STO A", "2.0000"),
            ("3 STO A", "3.0000"),
            ("4 STO A", "4.0000"),
            ("RCL E C", null),
            ("R/S", null),
            ("R/S", null),
            ("R/S", null),
            ("R/S", null),
            ("RCL C", "1.0000"),
            ("RCL C", "0.2254"),
            ("RCL C", "-0.5492"),
            ("f RCL", null),
        ]);
    }

    /// <summary>
    /// Pages 160 to 171: optimization by steepest descent. The 119-line program searches
    /// along the gradient for a change in the slope's sign, halves the interval around it
    /// and repeats, calling a subroutine E for the function and its gradient. The example
    /// finds the box of largest volume whose length and girth add up to 100. The slopes,
    /// iteration numbers and gradient norms it lists appear only in pauses, so this
    /// checks the displays the program stops on. The next test checks the paused ones.
    /// </summary>
    [Fact]
    public void OptimizationBySteepestDescent()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST 8", "001-42,21, 8"),
            ("RCL CHS C", "002-45,16,13"),
            ("STO CHS E", "003-44,16,15"),
            ("RCL CHS A", "004-45,16,11"),
            ("STO CHS C", "005-44,16,13"),
            ("RCL CHS E", "006-45,16,15"),
            ("STO CHS A", "007-44,16,11"),
            ("g GSB", "008- 43 32"),
            ("f SST 7", "009-42,21, 7"),
            ("RCL 4", "010- 45 4"),
            ("RCL / 6", "011-45,10, 6"),
            ("STO 8", "012- 44 8"),
            ("GSB E", "013- 32 15"),
            ("RCL CHS E", "014-45,16,15"),
            ("STO CHS D", "015-44,16,14"),
            ("RCL CHS D", "016-45,16,14"),
            ("g 6 0", "017-43, 6, 0"),
            ("CHS", "018- 16"),
            ("f CHS 8", "019-42,16, 8"),
            ("g *", "020- 43 20"),
            ("g GSB", "021- 43 32"),
            ("1/x", "022- 15"),
            ("RCL * 8", "023-45,20, 8"),
            ("STO . 1", "024- 44 .1"),
            ("0", "025- 0"),
            ("STO . 0", "026- 44 .0"),
            ("RCL 5", "027- 45 5"),
            ("STO 7", "028- 44 7"),
            ("f SST 6", "029-42,21, 6"),
            ("RCL . 1", "030- 45 .1"),
            ("GSB 3", "031- 32 3"),
            ("f R/S", "032- 42 31"),
            ("g 6 0", "033-43, 6, 0"),
            ("CHS", "034- 16"),
            ("g - 4", "035-43,30, 4"),
            ("GTO 5", "036- 22 5"),
            ("GSB 8", "037- 32 8"),
            ("RCL . 1", "038- 45 .1"),
            ("STO . 0", "039- 44 .0"),
            ("RCL 2", "040- 45 2"),
            ("STO * . 1", "041-44,20, .1"),
            ("f 5 7", "042-42, 5, 7"),
            ("GTO 6", "043- 22 6"),
            ("RCL CHS A", "044-45,16,11"),
            ("g CHS", "045- 43 16"),
            ("GTO 6", "046- 22 6"),
            ("f SST 5", "047-42,21, 5"),
            ("RCL 6", "048- 45 6"),
            ("STO 7", "049- 44 7"),
            ("f SST 4", "050-42,21, 4"),
            ("GSB 8", "051- 32 8"),
            ("RCL . 0", "052- 45 .0"),
            ("RCL + . 1", "053-45,40, .1"),
            ("2", "054- 2"),
            ("/", "055- 10"),
            ("STO 8", "056- 44 8"),
            ("GSB 3", "057- 32 3"),
            ("g 6 0", "058-43, 6, 0"),
            ("CHS", "059- 16"),
            ("1", "060- 1"),
            ("1", "061- 1"),
            ("STO TAN", "062- 44 25"),
            ("Rdn", "063- 33"),
            ("g - 1", "064-43,30, 1"),
            ("f 5 TAN", "065-42, 5,25"),
            ("RCL 8", "066- 45 8"),
            ("STO COS", "067- 44 24"),
            ("f 5 7", "068-42, 5, 7"),
            ("GTO 4", "069- 22 4"),
            ("g GSB", "070- 43 32"),
            ("f SST 3", "071-42,21, 3"),
            ("RCL CHS D", "072-45,16,14"),
            ("f EEX C", "073-42,26,13"),
            ("*", "074- 20"),
            ("RCL CHS A", "075-45,16,11"),
            ("+", "076- 40"),
            ("GSB 8", "077- 32 8"),
            ("GSB E", "078- 32 15"),
            ("STO 9", "079- 44 9"),
            ("RCL CHS E", "080-45,16,15"),
            ("RCL CHS D", "081-45,16,14"),
            ("f EEX B", "082-42,26,12"),
            ("f CHS 5", "083-42,16, 5"),
            ("1", "084- 1"),
            ("ENTER", "085- 36"),
            ("RCL g B", "086-45,43,12"),
            ("g GSB", "087- 43 32"),
            ("f SST A", "088-42,21,11"),
            ("0", "089- 0"),
            ("STO 6", "090- 44 6"),
            ("f SST 2", "091-42,21, 2"),
            ("1", "092- 1"),
            ("STO + 6", "093-44,40, 6"),
            ("f 8 3", "094-42, 8, 3"),
            ("GSB 7", "095- 32 7"),
            ("RCL 6", "096- 45 6"),
            ("f 7 0", "097-42, 7, 0"),
            ("f R/S", "098- 42 31"),
            ("f CHS 1", "099-42,16, 1"),
            ("f 8 3", "100-42, 8, 3"),
            ("RCL 9", "101- 45 9"),
            ("R/S", "102- 31"),
            ("RCL 3", "103- 45 3"),
            ("RCL CHS E", "104-45,16,15"),
            ("f CHS 8", "105-42,16, 8"),
            ("g /", "106- 43 10"),
            ("GTO B", "107- 22 12"),
            ("f R/S", "108- 42 31"),
            ("RCL 5", "109- 45 5"),
            ("RCL 6", "110- 45 6"),
            ("g - 8", "111-43,30, 8"),
            ("GTO 2", "112- 22 2"),
            ("RCL CHS C", "113-45,16,13"),
            ("g CHS", "114- 43 16"),
            ("GTO 2", "115- 22 2"),
            ("f SST B", "116-42,21,12"),
            ("g 4 9", "117-43, 4, 9"),
            ("R/S", "118- 31"),
            ("GTO B", "119- 22 12"),
            ("f SST E", "120-42,21,15"),
            ("RCL f SIN A", "121-45,23,11"),
            ("f SIN E", "122-42,23,15"),
            ("f CHS 1", "123-42,16, 1"),
            ("f RCL RCL A", "124u 45 11"),
            ("f RCL", null),
            ("STO . 2", "125- 44 .2"),
            ("STO E", "126- 44 15"),
            ("RCL A", "127- 45 11"),
            ("STO . 3", "128- 44 .3"),
            ("f CHS 1", "129-42,16, 1"),
            ("STO E", "130- 44 15"),
            ("+", "131- 40"),
            ("5", "132- 5"),
            ("0", "133- 0"),
            ("-", "134- 30"),
            ("CHS", "135- 16"),
            ("2", "136- 2"),
            ("*", "137- 20"),
            ("f 4 .2", "138-42, 4, .2"),
            ("STO * . 3", "139-44,20, .3"),
            ("RCL . 2", "140- 45 .2"),
            ("RCL CHS E", "141-45,16,15"),
            ("f EEX E", "142-42,26,15"),
            ("*", "143- 20"),
            ("RCL . 3", "144- 45 .3"),
            ("RCL + . 3", "145-45,40, .3"),
            ("-", "146- 30"),
            ("RCL . 2", "147- 45 .2"),
            ("RCL * . 3", "148-45,20, .3"),
            ("g GSB", "149- 43 32"),
            ("g R/S", null),
            ("13 f SIN COS", "13.0000"),
            ("g 5 0", "13.0000"),
            ("f RCL", "13.0000"),
            ("f CHS 1", "13.0000"),
            ("2 ENTER 1", "1"),
            ("f SIN A", "1.0000"),
            ("15 STO A", "15.0000"),
            ("STO A", "15.0000"),
            ("3 STO 2", "3.0000"),
            ("0.1 STO 3", "0.1000"),
            ("0.05 STO 4", "0.0500"),
            ("4 STO 5", "4.0000"),
            ("A", "Error 1"),
            ("bsp", "A 2 1"),
            ("5 STO 7", "5.000 00"),
            ("8 STO 5", "8.000 00"),
            ("R/S", "9.253 03"),
            ("R/S", "9.259 03"),
            ("R/S", "9.259 03"),
            ("R/S", "7.726 -02"),
            ("bsp", "7.726 -02"),
            ("f 7 4", "0.0773"),
            ("RCL A", "16.6661"),
            ("RCL A", "16.6661"),
            ("f RCL", "16.6661"),
            ("f CHS 0", "16.6661"),
        ]);
    }

    /// <summary>
    /// The same example with R/S keyed in place of the three PSE lines, 032, 098 and 108,
    /// so that the program stops on each value the handbook shows in a pause and every
    /// display it lists for the example is checked.
    /// </summary>
    [Fact]
    public void OptimizationStoppingAtEachPause()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST 8", "001-42,21, 8"),
            ("RCL CHS C", "002-45,16,13"),
            ("STO CHS E", "003-44,16,15"),
            ("RCL CHS A", "004-45,16,11"),
            ("STO CHS C", "005-44,16,13"),
            ("RCL CHS E", "006-45,16,15"),
            ("STO CHS A", "007-44,16,11"),
            ("g GSB", "008- 43 32"),
            ("f SST 7", "009-42,21, 7"),
            ("RCL 4", "010- 45 4"),
            ("RCL / 6", "011-45,10, 6"),
            ("STO 8", "012- 44 8"),
            ("GSB E", "013- 32 15"),
            ("RCL CHS E", "014-45,16,15"),
            ("STO CHS D", "015-44,16,14"),
            ("RCL CHS D", "016-45,16,14"),
            ("g 6 0", "017-43, 6, 0"),
            ("CHS", "018- 16"),
            ("f CHS 8", "019-42,16, 8"),
            ("g *", "020- 43 20"),
            ("g GSB", "021- 43 32"),
            ("1/x", "022- 15"),
            ("RCL * 8", "023-45,20, 8"),
            ("STO . 1", "024- 44 .1"),
            ("0", "025- 0"),
            ("STO . 0", "026- 44 .0"),
            ("RCL 5", "027- 45 5"),
            ("STO 7", "028- 44 7"),
            ("f SST 6", "029-42,21, 6"),
            ("RCL . 1", "030- 45 .1"),
            ("GSB 3", "031- 32 3"),
            ("R/S", "032- 31"),
            ("g 6 0", "033-43, 6, 0"),
            ("CHS", "034- 16"),
            ("g - 4", "035-43,30, 4"),
            ("GTO 5", "036- 22 5"),
            ("GSB 8", "037- 32 8"),
            ("RCL . 1", "038- 45 .1"),
            ("STO . 0", "039- 44 .0"),
            ("RCL 2", "040- 45 2"),
            ("STO * . 1", "041-44,20, .1"),
            ("f 5 7", "042-42, 5, 7"),
            ("GTO 6", "043- 22 6"),
            ("RCL CHS A", "044-45,16,11"),
            ("g CHS", "045- 43 16"),
            ("GTO 6", "046- 22 6"),
            ("f SST 5", "047-42,21, 5"),
            ("RCL 6", "048- 45 6"),
            ("STO 7", "049- 44 7"),
            ("f SST 4", "050-42,21, 4"),
            ("GSB 8", "051- 32 8"),
            ("RCL . 0", "052- 45 .0"),
            ("RCL + . 1", "053-45,40, .1"),
            ("2", "054- 2"),
            ("/", "055- 10"),
            ("STO 8", "056- 44 8"),
            ("GSB 3", "057- 32 3"),
            ("g 6 0", "058-43, 6, 0"),
            ("CHS", "059- 16"),
            ("1", "060- 1"),
            ("1", "061- 1"),
            ("STO TAN", "062- 44 25"),
            ("Rdn", "063- 33"),
            ("g - 1", "064-43,30, 1"),
            ("f 5 TAN", "065-42, 5,25"),
            ("RCL 8", "066- 45 8"),
            ("STO COS", "067- 44 24"),
            ("f 5 7", "068-42, 5, 7"),
            ("GTO 4", "069- 22 4"),
            ("g GSB", "070- 43 32"),
            ("f SST 3", "071-42,21, 3"),
            ("RCL CHS D", "072-45,16,14"),
            ("f EEX C", "073-42,26,13"),
            ("*", "074- 20"),
            ("RCL CHS A", "075-45,16,11"),
            ("+", "076- 40"),
            ("GSB 8", "077- 32 8"),
            ("GSB E", "078- 32 15"),
            ("STO 9", "079- 44 9"),
            ("RCL CHS E", "080-45,16,15"),
            ("RCL CHS D", "081-45,16,14"),
            ("f EEX B", "082-42,26,12"),
            ("f CHS 5", "083-42,16, 5"),
            ("1", "084- 1"),
            ("ENTER", "085- 36"),
            ("RCL g B", "086-45,43,12"),
            ("g GSB", "087- 43 32"),
            ("f SST A", "088-42,21,11"),
            ("0", "089- 0"),
            ("STO 6", "090- 44 6"),
            ("f SST 2", "091-42,21, 2"),
            ("1", "092- 1"),
            ("STO + 6", "093-44,40, 6"),
            ("f 8 3", "094-42, 8, 3"),
            ("GSB 7", "095- 32 7"),
            ("RCL 6", "096- 45 6"),
            ("f 7 0", "097-42, 7, 0"),
            ("R/S", "098- 31"),
            ("f CHS 1", "099-42,16, 1"),
            ("f 8 3", "100-42, 8, 3"),
            ("RCL 9", "101- 45 9"),
            ("R/S", "102- 31"),
            ("RCL 3", "103- 45 3"),
            ("RCL CHS E", "104-45,16,15"),
            ("f CHS 8", "105-42,16, 8"),
            ("g /", "106- 43 10"),
            ("GTO B", "107- 22 12"),
            ("R/S", "108- 31"),
            ("RCL 5", "109- 45 5"),
            ("RCL 6", "110- 45 6"),
            ("g - 8", "111-43,30, 8"),
            ("GTO 2", "112- 22 2"),
            ("RCL CHS C", "113-45,16,13"),
            ("g CHS", "114- 43 16"),
            ("GTO 2", "115- 22 2"),
            ("f SST B", "116-42,21,12"),
            ("g 4 9", "117-43, 4, 9"),
            ("R/S", "118- 31"),
            ("GTO B", "119- 22 12"),
            ("f SST E", "120-42,21,15"),
            ("RCL f SIN A", "121-45,23,11"),
            ("f SIN E", "122-42,23,15"),
            ("f CHS 1", "123-42,16, 1"),
            ("f RCL RCL A", "124u 45 11"),
            ("f RCL", null),
            ("STO . 2", "125- 44 .2"),
            ("STO E", "126- 44 15"),
            ("RCL A", "127- 45 11"),
            ("STO . 3", "128- 44 .3"),
            ("f CHS 1", "129-42,16, 1"),
            ("STO E", "130- 44 15"),
            ("+", "131- 40"),
            ("5", "132- 5"),
            ("0", "133- 0"),
            ("-", "134- 30"),
            ("CHS", "135- 16"),
            ("2", "136- 2"),
            ("*", "137- 20"),
            ("f 4 .2", "138-42, 4, .2"),
            ("STO * . 3", "139-44,20, .3"),
            ("RCL . 2", "140- 45 .2"),
            ("RCL CHS E", "141-45,16,15"),
            ("f EEX E", "142-42,26,15"),
            ("*", "143- 20"),
            ("RCL . 3", "144- 45 .3"),
            ("RCL + . 3", "145-45,40, .3"),
            ("-", "146- 30"),
            ("RCL . 2", "147- 45 .2"),
            ("RCL * . 3", "148-45,20, .3"),
            ("g GSB", "149- 43 32"),
            ("g R/S", null),
            ("13 f SIN COS", "13.0000"),
            ("g 5 0", "13.0000"),
            ("f RCL", "13.0000"),
            ("f CHS 1", "13.0000"),
            ("2 ENTER 1", "1"),
            ("f SIN A", "1.0000"),
            ("15 STO A", "15.0000"),
            ("STO A", "15.0000"),
            ("3 STO 2", "3.0000"),
            ("0.1 STO 3", "0.1000"),
            ("0.05 STO 4", "0.0500"),
            ("4 STO 5", "4.0000"),
            ("A", "4.415 04"),
            ("R/S", "4.243 04"),
            ("R/S", "3.718 04"),
            ("R/S", "2.045 04"),
            ("R/S", "Error 1"),
            ("bsp", "A 2 1"),
            ("5 STO 7", "5.000 00"),
            ("8 STO 5", "8.000 00"),
            ("R/S", "-3.849 04"),
            ("R/S", "1."),
            ("R/S", "9.253 03"),
            ("R/S", "3.480 01"),
            ("R/S", "1.121 03"),
            ("R/S", "9.431 02"),
            ("R/S", "4.126 02"),
            ("R/S", "-1.139 03"),
            ("R/S", "2."),
            ("R/S", "9.259 03"),
            ("R/S", "5.479 -01"),
            ("R/S", "-6.127 -01"),
            ("R/S", "3."),
            ("R/S", "9.259 03"),
            ("R/S", "7.726 -02"),
            ("bsp", "7.726 -02"),
            ("f 7 4", "0.0773"),
            ("RCL A", "16.6661"),
            ("RCL A", "16.6661"),
            ("f RCL", "16.6661"),
            ("f CHS 0", "16.6661"),
        ]);
    }

    // The appendix, "Accuracy of Numerical Calculations". Where it gives a value in the text
    // and not a display, the display expected here is the one that value has, and `f bsp`,
    // held, shows all ten digits.

    /// <summary>Pages 172 to 177: examples 1 to 4, and the cancellation in (1 - cos x) / x squared.</summary>
    [Fact]
    public void AccuracyExamplesOneToFour()
    {
        var roots = string.Join(" ", Enumerable.Repeat("sqrt", 50));
        var squares = string.Join(" ", Enumerable.Repeat("g sqrt", 50));
        Check(
        [
            ($"10 {roots}", "1.0000"),
            ($"{squares}", "1.0000"),
            ($".5 {roots}", "1.0000"),
            ("f bsp", "held 9999999999"),
            ($"{squares}", "0.0000"),
            ($"1 EEX 99 CHS {roots}", "1.0000"),
            ("f bsp", "held 9999999999"),
            ($"9.999999999 EEX 99 {roots}", "1.0000"),
            ("f bsp", "held 1000000000"),
            ("f 72.1125 ENTER 31536000 / STO 01 + 31536000 yx 1 - RCL 0 / .01 *", "376,877.67"),
            ("f 79 g EEX", "3.141592654"),
            ("f 72333.76 ENTER 195.07 + 333.76 +", "862.59"),
            ("333.69 ENTER 195 + 333.72 +", "862.41"),
            ("-", "0.18"),
            ("862.59 f 74 /", "0.0002"),
            ("g 8 f 791.2 EEX 5 CHS STO 1 COS", "1.000000000"),
            ("f bsp", "held 9999999999"),
            ("1 x<>y -", "1.000000-10"),
            ("f bsp", "held 1000000000"),
            ("RCL 1 g sqrt", "1.440000-10"),
            ("f 82", "1.44 -10"),
            ("f 74 /", "0.6944"),
            ("RCL 12 / SIN g ENTER / g sqrt 2 /", "0.5000"),
            ("f bsp", "held 5000000000"),
        ]);
    }

    /// <summary>
    /// Pages 180 to 183: the tangent of angles whole turns apart, example 2 redone with the
    /// program for ln(1 + x), and a complex product whose real part cancels.
    /// </summary>
    [Fact]
    public void CompoundInterestByLogarithm()
    {
        Check(
        [
            ("f 7920 TAN", "0.363970234"),
            ("f bsp", "held 3639702343"),
            ("200 TAN f bsp", "held 3639702343"),
            ("2000 TAN f bsp", "held 3639702343"),
            ("2 EEX 99 TAN f bsp", "held 3639702343"),
            (".1125 ENTER 31536000 / STO 01 +", "1.000000004"),
            ("31536000 yx", "1.134445516"),
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST sqrt", "001-42,21,11"),
            ("ENTER", "002- 36"),
            ("ENTER", "003- 36"),
            ("EEX", "004- 26"),
            ("+", "005- 40"),
            ("g ex", "006- 43 12"),
            ("x<>y", "007- 34"),
            ("g ENTER", "008- 43 36"),
            ("EEX", "009- 26"),
            ("g - 6", "010-43,30, 6"),
            ("-", "011- 30"),
            ("/", "012- 10"),
            ("*", "013- 20"),
            ("g GSB", "014- 43 32"),
            ("g R/S", null),
            ("RCL 0 f sqrt f bsp", "held 3567351591"),
            ("31536000 * ex", "1.119072257"),
            ("1 - RCL 0 / .01 * f 72", "333,783.35"),
            ("f 799.999999998 ENTER 9.999999999 f TAN", null),
            ("9.999999998 ENTER 9.999999997 f TAN *", "0.000000000"),
            ("f COS", "held 199.9999999"),
        ]);
    }

    /// <summary>
    /// Pages 194 to 199: example 7, three programs for the angle in a triangle, and all
    /// twenty-seven results in the handbook's table, its Error 0 entries among them.
    /// </summary>
    [Fact]
    public void AngleInATriangle()
    {
        Check(
        [
            ("g 7 g R/S", null),
            ("f Rdn", "000-"),
            ("f SST sqrt", "001-42,21,11"),
            ("g sqrt", "002- 43 11"),
            ("x<>y", "003- 34"),
            ("g sqrt", "004- 43 11"),
            ("g ENTER", "005- 43 36"),
            ("g Rdn", "006- 43 33"),
            ("*", "007- 20"),
            ("x<>y", "008- 34"),
            ("g ENTER", "009- 43 36"),
            ("g sqrt", "010- 43 11"),
            ("+", "011- 40"),
            ("g Rdn", "012- 43 33"),
            ("-", "013- 30"),
            ("x<>y", "014- 34"),
            ("ENTER", "015- 36"),
            ("+", "016- 40"),
            ("/", "017- 10"),
            ("g COS", "018- 43 24"),
            ("g GSB", "019- 43 32"),
            ("f SST ex", "020-42,21,12"),
            ("STO 1", "021- 44 1"),
            ("ENTER", "022- 36"),
            ("g Rdn", "023- 43 33"),
            ("STO + 1", "024-44,40, 1"),
            ("g Rdn", "025- 43 33"),
            ("STO + 1", "026-44,40, 1"),
            ("2", "027- 2"),
            ("STO / 1", "028-44,10, 1"),
            ("Rdn", "029- 33"),
            ("RCL - 1", "030-45,30, 1"),
            ("x<>y", "031- 34"),
            ("RCL - 1", "032-45,30, 1"),
            ("*", "033- 20"),
            ("sqrt", "034- 11"),
            ("x<>y", "035- 34"),
            ("RCL - 1", "036-45,30, 1"),
            ("RCL * 1", "037-45,20, 1"),
            ("CHS", "038- 16"),
            ("sqrt", "039- 11"),
            ("g 1", "040- 43 1"),
            ("Rdn", "041- 33"),
            ("*", "042- 20"),
            ("g GSB", "043- 43 32"),
            ("f SST 10x", "044-42,21,13"),
            ("STO 0", "045- 44 0"),
            ("Rdn", "046- 33"),
            ("g /", "047- 43 10"),
            ("x<>y", "048- 34"),
            ("STO 1", "049- 44 1"),
            ("STO + 0", "050-44,40, 0"),
            ("x<>y", "051- 34"),
            ("STO + 0", "052-44,40, 0"),
            ("-", "053- 30"),
            ("g Rdn", "054- 43 33"),
            ("STO - 1", "055-44,30, 1"),
            ("g ENTER", "056- 43 36"),
            ("ENTER", "057- 36"),
            ("RCL + 1", "058-45,40, 1"),
            ("sqrt", "059- 11"),
            ("f 40", "060-42, 4, 0"),
            ("sqrt", "061- 11"),
            ("STO * 0", "062-44,20, 0"),
            ("g bsp", "063- 43 35"),
            ("+", "064- 40"),
            ("Rdn", "065- 33"),
            ("+", "066- 40"),
            ("f 41", "067-42, 4, 1"),
            ("g Rdn", "068- 43 33"),
            ("g ENTER", "069- 43 36"),
            ("g /", "070- 43 10"),
            ("GTO .9", "071- 22 .9"),
            ("Rdn", "072- 33"),
            ("g - 2", "073-43,30, 2"),
            ("sqrt", "074- 11"),
            ("x<>y", "075- 34"),
            ("GTO .8", "076- 22 .8"),
            ("f SST .9", "077-42,21, .9"),
            ("g - 2", "078-43,30, 2"),
            ("sqrt", "079- 11"),
            ("g Rdn", "080- 43 33"),
            ("f SST .8", "081-42,21, .8"),
            ("-", "082- 30"),
            ("sqrt", "083- 11"),
            ("RCL 1", "084- 45 1"),
            ("sqrt", "085- 11"),
            ("*", "086- 20"),
            ("RCL 0", "087- 45 0"),
            ("g 1", "088- 43 1"),
            ("g *", "089- 43 20"),
            ("/", "090- 10"),
            ("x<>y", "091- 34"),
            ("ENTER", "092- 36"),
            ("+", "093- 40"),
            ("g GSB", "094- 43 32"),
            ("g R/S", null),
            ("f 79", null),
            ("1 ENTER 1 ENTER 1.00005 EEX 5 CHS f sqrt", "0.000000000"),
            ("f 85", null),
            ("1 ENTER 1 ENTER 1.00005 EEX 5 CHS f ex", "5.73072 -04"),
            ("f 85", null),
            ("1 ENTER 1 ENTER 1.00005 EEX 5 CHS f 10x", "5.72986 -04"),
            ("f 79", null),
            ("9.999999996 ENTER 9.999999994 ENTER 3 EEX 9 CHS f sqrt", "0.000000000"),
            ("9.999999996 ENTER 9.999999994 ENTER 3 EEX 9 CHS f ex", "Error 0"),
            ("bsp", null),
            ("f 85", null),
            ("9.999999996 ENTER 9.999999994 ENTER 3 EEX 9 CHS f 10x", "1.28117 -08"),
            ("f 79", null),
            ("10 ENTER 5.000000001 ENTER 15 f sqrt", "180.0000000"),
            ("f 79", null),
            ("10 ENTER 5.000000001 ENTER 15 f ex", "180.0000000"),
            ("f 79", null),
            ("10 ENTER 5.000000001 ENTER 15 f 10x", "179.9985965"),
            ("0.527864055 ENTER 9.472135941 ENTER 9.999999996 f sqrt", "Error 0"),
            ("bsp", null),
            ("0.527864055 ENTER 9.472135941 ENTER 9.999999996 f ex", "Error 0"),
            ("bsp", null),
            ("f 79", null),
            ("0.527864055 ENTER 9.472135941 ENTER 9.999999996 f 10x", "180.0000000"),
            ("f 79", null),
            ("9.999999996 ENTER 3 EEX 9 CHS ENTER 9.999999994 f sqrt", "48.18968509"),
            ("9.999999996 ENTER 3 EEX 9 CHS ENTER 9.999999994 f ex", "Error 0"),
            ("bsp", null),
            ("f 79", null),
            ("9.999999996 ENTER 3 EEX 9 CHS ENTER 9.999999994 f 10x", "48.18968510"),
            ("f 79", null),
            ("9.999999999 ENTER 9.999999999 ENTER 20 f sqrt", "180.0000000"),
            ("f 79", null),
            ("9.999999999 ENTER 9.999999999 ENTER 20 f ex", "180.0000000"),
            ("9.999999999 ENTER 9.999999999 ENTER 20 f 10x", "Error 0"),
            ("bsp", null),
            ("1.00002 ENTER 1.00002 ENTER 2.00004 f sqrt", "Error 0"),
            ("bsp", null),
            ("f 79", null),
            ("1.00002 ENTER 1.00002 ENTER 2.00004 f ex", "180.0000000"),
            ("f 79", null),
            ("1.00002 ENTER 1.00002 ENTER 2.00004 f 10x", "180.0000000"),
            ("f 79", null),
            ("3.162277662 ENTER 2.3 EEX 9 CHS ENTER 3.162277661 f sqrt", "90.00000000"),
            ("f 79", null),
            ("3.162277662 ENTER 2.3 EEX 9 CHS ENTER 3.162277661 f ex", "70.52877936"),
            ("f 79", null),
            ("3.162277662 ENTER 2.3 EEX 9 CHS ENTER 3.162277661 f 10x", "64.22853822"),
            ("f 79", null),
            ("3.162277662 ENTER 1.5555 EEX 6 CHS ENTER 3.162277661 f sqrt", "90.00000000"),
            ("f 79", null),
            ("3.162277662 ENTER 1.5555 EEX 6 CHS ENTER 3.162277661 f ex", "89.96318706"),
            ("f 79", null),
            ("3.162277662 ENTER 1.5555 EEX 6 CHS ENTER 3.162277661 f 10x", "89.96315156"),
        ]);
    }

    /// <summary>
    /// Pages 205 to 207: example 6 continued, program A for the roots of a quadratic and its
    /// six cases. The handbook gives complex roots as a pair, not which one is left in X.
    /// </summary>
    [Fact]
    public void RootsOfAQuadratic()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST sqrt", "001-42,21,11"),
            ("ENTER", "002- 36"),
            ("g Rdn", "003- 43 33"),
            ("*", "004- 20"),
            ("g ENTER", "005- 43 36"),
            ("x<>y", "006- 34"),
            ("g Rdn", "007- 43 33"),
            ("STO TAN", "008- 44 25"),
            ("g sqrt", "009- 43 11"),
            ("-", "010- 30"),
            ("g - 1", "011-43,30, 1"),
            ("GTO .9", "012- 22 .9"),
            ("CHS", "013- 16"),
            ("sqrt", "014- 11"),
            ("f 4 TAN", "015-42, 4,25"),
            ("g - 2", "016-43,30, 2"),
            ("RCL - TAN", "017-45,30,25"),
            ("g - 3", "018-43,30, 3"),
            ("RCL + TAN", "019-45,40,25"),
            ("g - 0", "020-43,30, 0"),
            ("/", "021- 10"),
            ("g ENTER", "022- 43 36"),
            ("g Rdn", "023- 43 33"),
            ("/", "024- 10"),
            ("g GSB", "025- 43 32"),
            ("f SST .9", "026-42,21, .9"),
            ("sqrt", "027- 11"),
            ("RCL TAN", "028- 45 25"),
            ("g Rdn", "029- 43 33"),
            ("/", "030- 10"),
            ("x<>y", "031- 34"),
            ("g ENTER", "032- 43 36"),
            ("/", "033- 10"),
            ("f TAN", "034- 42 25"),
            ("ENTER", "035- 36"),
            ("f -", "036- 42 30"),
            ("CHS", "037- 16"),
            ("f -", "038- 42 30"),
            ("g GSB", "039- 43 32"),
            ("g R/S f 79", null),
            ("3 ENTER 2 ENTER 1 f sqrt", "3.000000000"),
            ("x<>y", "1.000000000"),
            ("1 ENTER 1 ENTER 1 EEX 13 CHS f sqrt", "2.000000 13"),
            ("x<>y", "0.500000000"),
            ("654321 ENTER 654322 ENTER 654323 f sqrt", "0.999998472"),
            ("f bsp", "held 9999984717"),
            ("x<>y f bsp", "held 9999984717"),
            ("46152709 ENTER 735246 ENTER 11713 f sqrt", "62.77179203"),
            ("x<>y", "62.77179203"),
            ("4 ENTER 0 ENTER 1 f sqrt", "0.000000000"),
            ("f COS", "held -2.000000000"),
            ("x<>y", "0.000000000"),
            ("f COS", "held 2.000000000"),
            ("g 58", null),
            ("12066163 ENTER 987644 ENTER 80841 f sqrt", "12.21711755"),
            ("f COS", "held -0.001377461"),
            ("x<>y", "12.21711755"),
            ("f COS", "held 0.001377461"),
        ]);
    }

    /// <summary>
    /// Pages 208 to 211: program B, which has two labels B and leans on the thirteen digits
    /// the summation keys carry. It prints no table, so the results are the roots the handbook
    /// gives as correct for cases 4 to 6 and the integer roots it says come out exactly.
    /// </summary>
    [Fact]
    public void RootsOfAQuadraticToNineDigits()
    {
        Check(
        [
            ("g R/S", null),
            ("f Rdn", "000-"),
            ("f SST ex", "001-42,21,12"),
            ("STO TAN", "002- 44 25"),
            ("Rdn", "003- 33"),
            ("STO 0", "004- 44 0"),
            ("STO 8", "005- 44 8"),
            ("x<>y", "006- 34"),
            ("STO 1", "007- 44 1"),
            ("STO 9", "008- 44 9"),
            ("f 82", "009-42, 8, 2"),
            ("f SST .8", "010-42,21, .8"),
            ("f GSB", "011- 42 32"),
            ("RCL 8", "012- 45 8"),
            ("STO 7", "013- 44 7"),
            ("RCL / TAN", "014-45,10,25"),
            ("g x<>y", "015- 43 34"),
            ("RCL TAN", "016- 45 25"),
            ("g S+", "017- 43 49"),
            ("RCL 9", "018- 45 9"),
            ("f 47", "019-42, 4, 7"),
            ("x<>y", "020- 34"),
            ("RCL 8", "021- 45 8"),
            ("g S+", "022- 43 49"),
            ("Rdn", "023- 33"),
            ("g S+", "024- 43 49"),
            ("RCL 7", "025- 45 7"),
            ("g CHS", "026- 43 16"),
            ("RCL 9", "027- 45 9"),
            ("g CHS", "028- 43 16"),
            ("g /", "029- 43 10"),
            ("GTO ex", "030- 22 12"),
            ("ENTER", "031- 36"),
            ("g Rdn", "032- 43 33"),
            ("STO 8", "033- 44 8"),
            ("RCL 7", "034- 45 7"),
            ("STO 9", "035- 44 9"),
            ("g CHS", "036- 43 16"),
            ("EEX", "037- 26"),
            ("2", "038- 2"),
            ("0", "039- 0"),
            ("*", "040- 20"),
            ("RCL 1", "041- 45 1"),
            ("g CHS", "042- 43 16"),
            ("g /", "043- 43 10"),
            ("GTO .8", "044- 22 .8"),
            ("f SST ex", "045-42,21,12"),
            ("f 79", "046-42, 7, 9"),
            ("RCL 8", "047- 45 8"),
            ("g sqrt", "048- 43 11"),
            ("STO 7", "049- 44 7"),
            ("RCL TAN", "050- 45 25"),
            ("RCL 9", "051- 45 9"),
            ("g S+", "052- 43 49"),
            ("RCL 7", "053- 45 7"),
            ("g - 2", "054-43,30, 2"),
            ("GTO .7", "055- 22 .7"),
            ("sqrt", "056- 11"),
            ("f 40", "057-42, 4, 0"),
            ("g - 2", "058-43,30, 2"),
            ("RCL - 0", "059-45,30, 0"),
            ("g - 3", "060-43,30, 3"),
            ("RCL + 0", "061-45,40, 0"),
            ("f 41", "062-42, 4, 1"),
            ("g - 0", "063-43,30, 0"),
            ("RCL / 1", "064-45,10, 1"),
            ("RCL 1", "065- 45 1"),
            ("RCL / TAN", "066-45,10,25"),
            ("g GSB", "067- 43 32"),
            ("f SST .7", "068-42,21, .7"),
            ("CHS", "069- 16"),
            ("sqrt", "070- 11"),
            ("RCL / TAN", "071-45,10,25"),
            ("ENTER", "072- 36"),
            ("CHS", "073- 16"),
            ("RCL 0", "074- 45 0"),
            ("RCL TAN", "075- 45 25"),
            ("/", "076- 10"),
            ("x<>y", "077- 34"),
            ("f TAN", "078- 42 25"),
            ("ENTER", "079- 36"),
            ("g Rdn", "080- 43 33"),
            ("f TAN", "081- 42 25"),
            ("g GSB", "082- 43 32"),
            ("g R/S", null),
            ("654321 ENTER 654322 ENTER 654323 f ex", "1.000000000"),
            ("x<>y", "0.999996943"),
            ("f bsp", "held 9999969434"),
            ("1.219332937 EEX 10 ENTER 111111.5 ENTER 1 f ex", "123,458.0000"),
            ("x<>y", "98,765.00000"),
            ("46152709 ENTER 735246 ENTER 11713 f ex", "62.77179203"),
            ("f COS", "held 0.000085375"),
            ("x<>y", "62.77179203"),
            ("g 58", null),
            ("12066163 ENTER 987644 ENTER 80841 f ex", "12.21711755"),
            ("f COS", "held 0.001374514"),
            ("x<>y", "12.21711755"),
        ]);
    }
}
