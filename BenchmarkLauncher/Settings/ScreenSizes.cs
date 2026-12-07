// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using BenchmarkLauncher.Benchmarks;

namespace BenchmarkLauncher.Settings;

/// <summary>A screen resolution, in pixels.</summary>
internal readonly record struct ScreenSize(int Width, int Height);

/// <summary>
/// A resolution offered in the list. Official ones are those the benchmark's launcher
/// marks as such; it shows the others in parentheses.
/// </summary>
internal sealed record ResolutionChoice(ScreenSize Size, bool IsOfficial)
{
	public override string ToString()
	{
		var text = $"{Size.Width} × {Size.Height}";
		return IsOfficial ? text : $"({text})";
	}
}

/// <summary>
/// The resolutions offered for a benchmark, built like its official launcher builds them
/// (see <c>docs/ARCHITECTURE.md</c>).
/// </summary>
internal static class ScreenSizes
{
	// The official launchers leave out smaller display modes
	private const int MinWidth = 1024;
	private const int MinHeight = 720;

	// The rest of every launcher's table of standard sizes
	private static readonly ScreenSize[] Standard =
	[
		new(1152, 864), new(1280, 768), new(1280, 780), new(1280, 960), new(1280, 1024),
		new(1360, 768), new(1440, 1080), new(1600, 900), new(1600, 1000), new(1600, 1024),
		new(1600, 1200), new(1680, 1050), new(1920, 1200),
	];

	/// <summary>
	/// The monitor's display modes from 1024 × 768 up, the benchmark's official sizes first,
	/// each group in the monitor's order. Evercold's launcher also hides, in windowed and
	/// borderless modes, the sizes larger than the desktop; the other launchers show every
	/// mode. Without modes (the monitor is detected on the first launch), the benchmark's own
	/// table of sizes and the desktop's resolutions, which are always among the monitor's
	/// modes, each group from the smallest.
	/// </summary>
	/// <param name="screenMode">
	/// The chosen screen mode; Evercold filters in windowed and borderless modes.
	/// </param>
	/// <param name="displaySize">
	/// The monitor's desktop size from Evercold's helper, or null before the first launch.
	/// </param>
	public static IReadOnlyList<ResolutionChoice> For(
		BenchmarkProfile profile,
		IReadOnlyList<ScreenSize> monitorModes,
		IReadOnlyList<ScreenSize> desktopSizes,
		ScreenMode screenMode,
		ScreenSize? displaySize)
	{
		var official = Official(profile);
		IEnumerable<ScreenSize> sizes = monitorModes;
		if (monitorModes.Count == 0)
		{
			ScreenSize[] table = [.. official, .. Unofficial(profile), .. desktopSizes];
			sizes = table.OrderBy(size => size.Width).ThenBy(size => size.Height);
		}

		// Only Evercold's launcher hides sizes larger than the desktop, and only when not
		// full screen. Before the helper has run, the user's primary screen stands in.
		var limit = displaySize ?? desktopSizes.FirstOrDefault();
		if (profile.Id == "evercold" && screenMode != ScreenMode.FullScreen
			&& limit.Width > 0 && limit.Height > 0)
		{
			sizes = sizes.Where(size => size.Width <= limit.Width && size.Height <= limit.Height);
		}

		return
		[
			.. sizes.Where(size => size.Width >= MinWidth && size.Height >= MinHeight)
				.Distinct()
				.Select(size => new ResolutionChoice(size, official.Contains(size)))
				.OrderByDescending(choice => choice.IsOfficial),
		];
	}

	/// <summary>The sizes the benchmark's launcher marks as official.</summary>
	internal static IReadOnlyList<ScreenSize> Official(BenchmarkProfile profile)
	{
		return profile.Id switch
		{
			"shadowbringers" => [new(1024, 768), new(1280, 720), new(1920, 1080)],
			"endwalker" or "dawntrail" =>
				[new(1024, 768), new(1280, 720), new(1920, 1080), new(3840, 2160)],
			_ => [new(1280, 720), new(1920, 1080), new(2560, 1440), new(3840, 2160)],
		};
	}

	/// <summary>The rest of the benchmark's table: Evercold no longer marks 1024 × 768.</summary>
	private static IEnumerable<ScreenSize> Unofficial(BenchmarkProfile profile)
	{
		return profile.Id == "evercold" ? [new(1024, 768), .. Standard] : Standard;
	}
}
