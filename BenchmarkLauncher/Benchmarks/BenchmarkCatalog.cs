// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

namespace BenchmarkLauncher.Benchmarks;

/// <summary>One official benchmark release, recognized by its launcher executable.</summary>
/// <param name="Id">Stable identifier used in paths, settings and results.</param>
/// <param name="DisplayName">Expansion name shown in the UI.</param>
/// <param name="LauncherExe">The official launcher at the root of the benchmark folder.</param>
/// <param name="Year">Release year of the benchmark, for display and ordering.</param>
internal sealed record BenchmarkProfile(
	string Id,
	string DisplayName,
	string LauncherExe,
	int Year);

/// <summary>The benchmarks this launcher supports, from Heavensward to Evercold.</summary>
internal static class BenchmarkCatalog
{
	/// <summary>Game executable, relative to the benchmark root. DX11 for every release.</summary>
	public const string GameExe = "game/ffxiv_dx11.exe";

	public static IReadOnlyList<BenchmarkProfile> All { get; } =
	[
		new("heavensward", "Heavensward", "ffxiv-heavensward-bench.exe", 2015),
		new("stormblood", "Stormblood", "ffxiv-stormblood-bench.exe", 2017),
		new("shadowbringers", "Shadowbringers", "ffxiv-shadowbringers-bench.exe", 2019),
		new("endwalker", "Endwalker", "ffxiv-endwalker-bench.exe", 2021),
		new("dawntrail", "Dawntrail", "ffxiv-dawntrail-bench.exe", 2024),
		new("evercold", "Evercold", "ffxiv-evercold-bench.exe", 2026),
	];

	/// <summary>Finds the profile whose launcher has this file name (case-insensitive).</summary>
	public static BenchmarkProfile? FindByLauncherExe(string fileName)
	{
		return All.FirstOrDefault(profile =>
			string.Equals(profile.LauncherExe, fileName, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>Finds a profile by its <see cref="BenchmarkProfile.Id"/>.</summary>
	public static BenchmarkProfile? FindById(string id)
	{
		return All.FirstOrDefault(profile => profile.Id == id);
	}
}
