// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using BenchmarkLauncher.Results;
using BenchmarkLauncher.Settings;

namespace BenchmarkLauncher.Tests;

public class ResultsTests
{
	[Fact]
	public void ReadsTheScoreAndClearsItWithoutTouchingTheRest()
	{
		using var benchmark = new TempDirectory();
		var path = benchmark.Combine(BenchIni.FileName);
		File.WriteAllText(path, "[EVN]\r\nSCREENWIDTH_DX11=1920\r\n"
			+ "[SCORE]\r\nSCORE=12345\r\nSCORE_FPSAVERAGE=98.7\r\n");

		var score = BenchIni.Load(path).ReadScore();
		BenchIni.ClearScore(benchmark.Path);

		Assert.Equal(12345, score?.Score);
		Assert.Equal(98.7, score?.FpsAverage);
		Assert.Null(BenchIni.Load(path).ReadScore());
		Assert.Equal("1920", BenchIni.Load(path).GetSection("evn")["SCREENWIDTH_DX11"]);
	}

	[Fact]
	public void KeepsEveryRunInTheHistory()
	{
		using var data = new TempDirectory();
		var history = new ResultHistory(data.Combine("results.json"));
		var run = new RunResult(
			DateTime.UtcNow, "evercold", "ffxiv-evercold-bench", GraphicsPreset.Maximum,
			ScreenMode.Windowed, 1920, 1080, 12345, 98.7,
			new Dictionary<string, int> { ["SSAO_DX11"] = 6 });

		history.Append(run);
		history.Append(run with { Preset = null, Score = 11000 });

		var runs = history.Load();
		Assert.Equal([12345, 11000], runs.Select(result => result.Score));
		Assert.Equal(6, runs[0].Settings["SSAO_DX11"]);
		Assert.Null(runs[1].Preset);
	}
}
