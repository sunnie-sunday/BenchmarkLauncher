// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

namespace BenchmarkLauncher.Settings;

/// <summary>One choice of a graphics setting: the value passed to the game and its label.</summary>
internal sealed record SettingOption(int Value, string Label);

/// <summary>
/// A graphics setting as the game receives it, <c>SYS.&lt;Key&gt;=&lt;value&gt;</c>. Either a
/// list of options (from best to lowest, as in the official launcher) or, with no options, a
/// number between <see cref="Min"/> and <see cref="Max"/>.
/// </summary>
internal sealed record GraphicsSetting(
	string Key,
	string Group,
	string Label,
	IReadOnlyList<SettingOption> Options,
	int Min,
	int Max)
{
	public bool IsRange => Options.Count == 0;

	public bool IsValid(int value)
	{
		return IsRange
			? value >= Min && value <= Max
			: Options.Any(option => option.Value == value);
	}
}

/// <summary>The official presets, in the order of the official launchers' tables.</summary>
internal enum GraphicsPreset
{
	Maximum,
	HighDesktop,
	HighLaptop,
	StandardDesktop,
	StandardLaptop,
}

internal static class GraphicsPresetNames
{
	public static string Label(this GraphicsPreset preset)
	{
		return preset switch
		{
			GraphicsPreset.Maximum => "Maximum",
			GraphicsPreset.HighDesktop => "High (Desktop)",
			GraphicsPreset.HighLaptop => "High (Laptop)",
			GraphicsPreset.StandardDesktop => "Standard (Desktop)",
			GraphicsPreset.StandardLaptop => "Standard (Laptop)",
			_ => throw new ArgumentOutOfRangeException(nameof(preset)),
		};
	}
}
