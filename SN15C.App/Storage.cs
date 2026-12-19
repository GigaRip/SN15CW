// -----------------------------------------------------------------------------
// Copyright © 2026 GigaRip LLC.
//
// Licensed under the MIT License or the Apache License, Version 2.0, at your
// option. See LICENSE-MIT and LICENSE-APACHE in the repository root.
//
// SPDX-License-Identifier: MIT OR Apache-2.0
// -----------------------------------------------------------------------------

using System;
using System.IO;
using System.Text.Json;

namespace SN15C.App;

/// <summary>What the app remembers besides the calculator itself.</summary>
internal sealed class Settings
{
    public bool KeyClick { get; set; }
    /// <summary>Where the window was, if it has been anywhere.</summary>
    public double? Left { get; set; }
    public double? Top { get; set; }
}

/// <summary>
/// The app's files, in its own folder under the user's application data: the calculator's
/// continuous memory, and the settings. The folder is apart from the one the app is
/// installed in, which is replaced by every update and removed when the app is.
/// </summary>
internal static class Storage
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SN15C");
    private static readonly string StateFile = Path.Combine(Folder, "state.json");
    private static readonly string SettingsFile = Path.Combine(Folder, "settings.json");

    public static string? LoadState() => Read(StateFile);

    public static void SaveState(string state) => Write(StateFile, state);

    public static Settings LoadSettings()
    {
        try
        {
            if (Read(SettingsFile) is { } text) return JsonSerializer.Deserialize<Settings>(text) ?? new Settings();
        }
        catch (JsonException)
        {
            // Settings that can't be read are as good as none.
        }
        return new Settings();
    }

    public static void SaveSettings(Settings settings) => Write(SettingsFile, JsonSerializer.Serialize(settings));

    private static string? Read(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Writes the whole file or leaves the old one: a file half written is never left in its place.</summary>
    private static void Write(string path, string text)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var temporary = path + ".new";
            File.WriteAllText(temporary, text);
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            // The calculator works without its memory being kept.
        }
    }
}
