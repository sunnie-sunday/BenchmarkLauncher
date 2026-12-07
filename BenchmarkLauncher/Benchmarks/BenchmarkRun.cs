// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Globalization;
using BenchmarkLauncher.Results;
using BenchmarkLauncher.Settings;
using BenchmarkLauncher.Wine;

namespace BenchmarkLauncher.Benchmarks;

/// <summary>What to run: a ready benchmark folder and the settings to run it with.</summary>
/// <param name="Directory">The extracted benchmark root.</param>
/// <param name="Preset">The preset the values come from, or null when customized.</param>
/// <param name="Graphics">A value for every setting the benchmark accepts.</param>
internal sealed record RunRequest(
	BenchmarkSource Source,
	string Directory,
	LaunchOptions Display,
	GraphicsPreset? Preset,
	IReadOnlyDictionary<string, int> Graphics,
	bool CharacterCreation);

/// <summary>What a run found.</summary>
/// <param name="Result">
/// The run's result, or null for the character creator or a run closed before the end.
/// </param>
/// <param name="Adapter">The graphics card the game used by default, if it was found.</param>
internal sealed record RunOutcome(RunResult? Result, GraphicsAdapter? Adapter);

/// <summary>Runs a benchmark once in Wine and records its score.</summary>
internal static class BenchmarkRun
{
	/// <summary>
	/// Finds the graphics card, writes the settings to the ini and clears the previous score,
	/// runs the game until the prefix is idle, then reads the score it wrote and appends it
	/// to the history.
	/// </summary>
	public static async Task<RunOutcome> RunAsync(
		RunRequest request,
		CompatibilityTools tools,
		ResultHistory history,
		string logsDirectory,
		CancellationToken cancellationToken = default)
	{
		var graphics = GraphicsCatalog.For(request.Source.Profile);
		var arguments = ArgumentBuilder.Build(
			graphics, request.Display, request.Graphics, request.CharacterCreation);

		var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
		var log = Path.Combine(logsDirectory, $"{request.Source.Profile.Id}-{stamp}.log");
		var adapter = await GraphicsAdapters.DetectAsync(
			tools, request.Source.Profile, request.Directory, log, cancellationToken);
		// Without a card found, clear the last one rather than show it in the overlay
		BenchIni.Prepare(request.Directory,
		[
			.. ArgumentBuilder.BuildEnvironment(
				graphics, request.Display, request.Preset, request.Graphics),
			.. adapter?.Entries ?? [],
		],
		adapter is null ? GraphicsAdapters.IniKeys : []);
		await tools.RunAsync(
			Path.Combine(request.Directory, BenchmarkCatalog.GameExe),
			arguments, request.Directory, log, cancellationToken);

		var score = request.CharacterCreation
			? null
			: BenchIni.Load(Path.Combine(request.Directory, BenchIni.FileName)).ReadScore();
		if (score is null)
		{
			return new RunOutcome(null, adapter);
		}

		var result = new RunResult(
			DateTime.UtcNow, request.Source.Profile.Id, request.Source.Name, request.Preset,
			request.Display.ScreenMode, request.Display.Width, request.Display.Height,
			score.Score, score.FpsAverage,
			graphics.Settings.ToDictionary(
				setting => setting.Setting.Key, setting => request.Graphics[setting.Setting.Key]));
		history.Append(result);
		return new RunOutcome(result, adapter);
	}
}
