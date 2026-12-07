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

/// <summary>Runs a benchmark once in Wine and records its score.</summary>
internal static class BenchmarkRun
{
	/// <summary>
	/// Writes the settings to the ini and clears the previous score, runs the game until the
	/// prefix is idle, then reads the score it wrote and appends it to the history.
	/// </summary>
	/// <returns>
	/// The run's result, or null for the character creator or a run closed before the end.
	/// </returns>
	public static async Task<RunResult?> RunAsync(
		RunRequest request,
		CompatibilityTools tools,
		ResultHistory history,
		string logsDirectory,
		CancellationToken cancellationToken = default)
	{
		var graphics = GraphicsCatalog.For(request.Source.Profile);
		var arguments = ArgumentBuilder.Build(
			graphics, request.Display, request.Graphics, request.CharacterCreation);

		BenchIni.Prepare(request.Directory, ArgumentBuilder.BuildEnvironment(
			graphics, request.Display, request.Preset, request.Graphics));
		var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
		var log = Path.Combine(logsDirectory, $"{request.Source.Profile.Id}-{stamp}.log");
		await tools.RunAsync(
			Path.Combine(request.Directory, BenchmarkCatalog.GameExe),
			arguments, request.Directory, log, cancellationToken);

		var score = request.CharacterCreation
			? null
			: BenchIni.Load(Path.Combine(request.Directory, BenchIni.FileName)).ReadScore();
		if (score is null)
		{
			return null;
		}

		var result = new RunResult(
			DateTime.UtcNow, request.Source.Profile.Id, request.Source.Name, request.Preset,
			request.Display.ScreenMode, request.Display.Width, request.Display.Height,
			score.Score, score.FpsAverage,
			graphics.Settings.ToDictionary(
				setting => setting.Setting.Key, setting => request.Graphics[setting.Setting.Key]));
		history.Append(result);
		return result;
	}
}
