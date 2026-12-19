# SN-15C for Windows

A Windows recreation of the Hewlett-Packard HP-15C Advanced Programmable Scientific
calculator, written in C# and WPF. It is a port of
[SN-15C for macOS](https://github.com/GigaRip/SN15C).

![The SN-15C showing π](Screenshots/front.png)

SN-15C is an independent reimplementation, written from scratch from the HP-15C Owner's
Handbook. It contains no HP ROM, firmware or other HP code, and it is not a product of, or
affiliated with, Hewlett-Packard.

## What it does

- **Arithmetic.** RPN stack with LSTx, in true decimal arithmetic with a ten-digit mantissa
  and two-digit exponent. FIX, SCI and ENG display, with overflow blinking the display
  until it is cleared.
- **Functions.** Logarithms, powers, trigonometry in degrees, radians and grads,
  hyperbolics, polar and rectangular conversion, hours and degrees conversions,
  percentages, factorial and gamma, permutations and combinations, and random numbers.
- **Statistics.** Accumulation in R2 to R7, mean, standard deviation, linear regression,
  the linear estimate and the correlation coefficient.
- **Complex mode.** The parallel imaginary stack, `I`, `(i)` and `Re≷Im`, and complex
  results from every function the real machine extends to complex numbers.
- **Matrices.** The five matrices A to E, dimensioned from shared memory; element entry by
  R0 and R1 with User mode stepping, or by the stack; addition, subtraction,
  multiplication, inversion and solving linear systems; and the ten MATRIX functions, with
  the complex-matrix transformations.
- **Programming.** Keystroke programs with the 25 labels, GTO and GSB (direct and through
  the Index register), subroutines seven deep, the conditional tests, flags, DSE and ISG
  loops, PSE and User mode. Programs can be edited, single-stepped and back-stepped.
- **SOLVE and ∫.** Root finding and numerical integration of a keyed-in function, from the
  keyboard or in a program.
- **Memory.** The real machine's allocation of 67 registers between data storage,
  programs, matrices, the imaginary stack, SOLVE and ∫, with `DIM (i)` and the MEM display.
- **Continuous memory.** The calculator's state is saved between launches.

## Using it

Click the keys as you would press them. The gold `f` and blue `g` keys select the gold
legend above a key and the blue legend on its front face. Keys can be held down, and
holding matters as it does on the real machine: MEM, the mantissa display (CLEAR PREFIX)
and the imaginary part shown by `(i)` stay up for as long as the key is held.

- **Move it** by dragging anywhere on the case.
- **Right-click** for the menu: About, Check for Updates, Minimize, Key Click and Quit
  (Ctrl+W).
- **Type on the keyboard.** Digits, `.`, `+`, `-`, `*` and `/` are their own keys; Enter is
  `ENTER`, Backspace or Delete is `←`, and Space is `R/S`. `f` and `g` are the shift keys,
  `s` is `STO`, `r` is `RCL`, `e` is `EEX` and `n` is `CHS`. Holding a key holds the
  calculator's key.

To show numbers as `1.234,50` rather than `1,234.50`, switch the calculator off, then hold
ON down with the mouse, press `.` on the keyboard and keep it down, let go of ON, and let
go of `.`. To reset Continuous Memory, do the same with `-` in place of `.`: the display
shows `Pr Error`. To light every segment and annunciator, as the self-test does, do the
same with `*`; any key clears it.

![The SN-15C showing its self-test display, with every segment and annunciator lit](Screenshots/self-test.png)

## Turn it over

Click the badge and the calculator flips to show the quick-reference label from the back
of the real one: the ISG and DSE loop counter, unit conversions, the error numbers with
the TEST and MATRIX functions, where the statistics are kept, and what each two-number
function takes and gives. Click the back to turn it face up again.

![The back of the SN-15C, with its quick-reference label](Screenshots/back.png)

## How it is checked

The engine in `SN15C.Engine` is a file-for-file port of the Swift one, and it is tested
against the same recordings. Those were made by running the HP-15C's own firmware on a
processor simulator and noting the display after every key; they hold only keys and the
displays that resulted. `SN15C.Engine.Tests` replays all 4,870 sequences and compares
every display, and works every example in the HP-15C Advanced Functions Handbook.

The Mac project's README lists what is left out or unchecked. It applies here too.

`SN15C.App.Tests` works the window itself: clicking keys, the PC keyboard, held keys,
the flip and running a program.

## Not done yet

- No screen-reader support.
- Arial stands in for the Mac version's Helvetica, so the legends are close to the Mac's
  but not identical.

## Requirements

- Windows 10 or later
- The .NET 10 SDK to build

## Building

```powershell
dotnet build
```

```powershell
dotnet test
```

```powershell
dotnet run --project SN15C.App
```

The screenshots above are drawn by the app itself; the names after the folder are keys
to press first:

```powershell
dotnet run --project SN15C.App -- --render Screenshots shiftG eex shiftF d7 d9
```

## Updates

An installed copy looks for a newer version a few seconds after it starts and once a day
after that. It downloads what it finds and installs it when the calculator is next
closed. **Check for Updates** in the menu looks at once and offers to restart. A copy run
from a build folder has no updater, and its menu has no such command.

The calculator's memory and settings are kept in `%APPDATA%\SN15C`, apart from the
installed app, so they survive updates and reinstalling.

## Release builds

Releases are packaged with [Velopack](https://velopack.io) and signed with Azure Artifact
Signing. Each script lists its one-time prerequisites at the top.

`build-release.ps1` runs the tests and builds a signed installer into `artifacts\releases`
without publishing anything. The installed app carries its own .NET.

```powershell
.\build-release.ps1
```

```powershell
.\build-release.ps1 -NoSign
```

`release.ps1` publishes a release: it needs a clean, pushed checkout and release notes in
`ReleaseNotes\<version>.md`, builds as above, uploads the installer, the update packages
and the feed to Cloudflare R2, tags the commit and creates the GitHub release. With no
version it takes the next patch after the published one.

```powershell
.\release.ps1 0.1.10
```

To try an update before publishing it, point an installed copy at a folder of packages
with the `SN15C_UPDATE_FEED` environment variable.

## License

MIT or Apache 2.0, at your option. See `LICENSE-MIT` and `LICENSE-APACHE`.
