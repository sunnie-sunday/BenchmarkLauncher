// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using BenchmarkLauncher.Results;
using BenchmarkLauncher.Settings;

namespace BenchmarkLauncher.Tests;

public class ResultsTests
{
	[Fact]
	public void ReadsTheScoreThenPreparesTheNextRun()
	{
		using var benchmark = new TempDirectory();
		var path = benchmark.Combine(BenchIni.FileName);
		File.WriteAllText(path, "[EVN]\r\nLANGUAGE=0\r\nGPU_INFO_DX11=Old card\r\n"
			+ "SOUNDMASTER=50\r\n[SCORE]\r\nSCORE=12345\r\nSCORE_FPSAVERAGE=98.7\r\n"
			+ "[STATUS]\r\nSTATUS_TEST=0\r\n");

		var score = BenchIni.Load(path).ReadScore();
		BenchIni.Prepare(benchmark.Path, [new("LANGUAGE", "1"), new("SPEC_DX11", "8")],
			["GPU_INFO_DX11", "ADAPTER_DX11"]);

		Assert.Equal(12345, score?.Score);
		Assert.Equal(98.7, score?.FpsAverage);
		Assert.Equal(
			"[EVN]\r\nLANGUAGE=1\r\nSOUNDMASTER=50\r\nSPEC_DX11=8\r\n[STATUS]\r\nSTATUS_TEST=0\r\n",
			File.ReadAllText(path));
	}

	[Fact]
	public void KeepsEveryRunInTheHistory()
	{
		using var data = new TempDirectory();
		var history = new ResultHistory(data.Combine("results.json"));
		var run = Run();

		history.Append(run);
		history.Append(run with { Preset = null, Score = 11000 });

		var runs = history.Load();
		Assert.Equal([12345, 11000], runs.Select(result => result.Score));
		Assert.Equal(6, runs[0].Settings["SSAO_DX11"]);
		Assert.Null(runs[1].Preset);
	}

	[Theory]
	[InlineData("\"Preset\": \"Maximum\"", "\"Preset\": 99")]
	[InlineData("\"ScreenMode\": \"Windowed\"", "\"ScreenMode\": 99")]
	[InlineData("\"SourceName\": \"ffxiv-evercold-bench\"", "\"SourceName\": null")]
	public void InvalidOrNullResultsAreRejected(string original, string replacement)
	{
		using var data = new TempDirectory();
		var path = data.Combine("results.json");
		var history = new ResultHistory(path);
		history.Append(Run());

		File.WriteAllText(path, File.ReadAllText(path).Replace(original, replacement));

		Assert.Throws<InvalidDataException>(() => history.Load());
	}

	[Fact]
	public void AnUnreadableResultsFileIsReported()
	{
		if (!OperatingSystem.IsLinux() || Environment.IsPrivilegedProcess)
		{
			return;
		}

		using var data = new TempDirectory();
		var path = data.Combine("results.json");
		var history = new ResultHistory(path);
		history.Append(Run());
		File.SetUnixFileMode(path, UnixFileMode.None);

		Assert.Throws<IOException>(() => history.Load());
	}

	private static RunResult Run()
	{
		return new RunResult(
			DateTime.UtcNow, "evercold", "ffxiv-evercold-bench", GraphicsPreset.Maximum,
			ScreenMode.Windowed, 1920, 1080, 12345, 98.7,
			new Dictionary<string, int> { ["SSAO_DX11"] = 6 });
	}
}
