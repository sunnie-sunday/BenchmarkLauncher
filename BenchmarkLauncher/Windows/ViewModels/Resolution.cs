// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

namespace BenchmarkLauncher.Windows.ViewModels;

/// <summary>A screen resolution in the list, shown with its aspect ratio.</summary>
internal sealed record Resolution(int Width, int Height)
{
	/// <summary>
	/// Common monitor resolutions, up to 3840 × 2160: the largest the official launchers
	/// accept in their settings.
	/// </summary>
	public static IReadOnlyList<Resolution> Common { get; } =
	[
		new(1280, 720),
		new(1366, 768),
		new(1600, 900),
		new(1920, 1080),
		new(1920, 1200),
		new(2560, 1080),
		new(2560, 1440),
		new(2560, 1600),
		new(3440, 1440),
		new(3840, 1600),
		new(3840, 2160),
	];

	/// <summary>The common resolutions, plus <paramref name="extra"/> if it isn't one.</summary>
	public static IReadOnlyList<Resolution> CommonWith(Resolution extra)
	{
		return Common.Contains(extra)
			? Common
			: [.. Common.Append(extra).OrderBy(resolution => resolution.Width * resolution.Height)];
	}

	public override string ToString()
	{
		var ratio = (double)Width / Height;
		var aspect = ratio switch
		{
			>= 2.3 => " (21:9)",
			_ when Math.Abs(ratio - (16.0 / 9)) < 0.01 => " (16:9)",
			_ when Math.Abs(ratio - 1.6) < 0.01 => " (16:10)",
			_ => "",
		};
		return $"{Width} × {Height}{aspect}";
	}
}
