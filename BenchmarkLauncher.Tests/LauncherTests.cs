// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using BenchmarkLauncher.Benchmarks;
using BenchmarkLauncher.Common;
using BenchmarkLauncher.Settings;
using BenchmarkLauncher.Wine;

namespace BenchmarkLauncher.Tests;

public class LauncherTests
{
	[Fact]
	public void ConvertsRtfUsingEachFontsCharacterSet()
	{
		// A Japanese document (code page 932) whose second font is Western (charset 0),
		// as in the official English agreements
		const string Rtf = @"{\rtf1\ansi\ansicpg932\deff0{\fonttbl{\f0\fcharset128 MS Gothic;}"
			+ @"{\f1\fcharset0 Arial;}}{\*\generator Test;}"
			+ @"\f1 FINAL FANTASY\'ae XIV\par\f0 \'82\'a0\u12354?\tab end}";

		Assert.Equal("FINAL FANTASY® XIV\nああ\tend", RtfText.ToPlainText(Rtf));
	}

	[Fact]
	public void CustomValuesFromAnotherBenchmarkAreCompletedByTheFallbackPreset()
	{
		var shadowbringers = GraphicsCatalog.For(BenchmarkCatalog.FindById("shadowbringers")!);
		var custom = new Dictionary<string, int>
		{
			["SSAO_DX11"] = 6, // GTAO: Quality, which Shadowbringers doesn't have
			["Glare_DX11"] = 0,
			["CloudQuality"] = 2, // Evercold only
		};

		var values = shadowbringers.Resolve(null, custom, GraphicsPreset.StandardLaptop);

		Assert.Equal(0, values["Glare_DX11"]);
		Assert.Equal(
			shadowbringers.Preset(GraphicsPreset.StandardLaptop)["SSAO_DX11"],
			values["SSAO_DX11"]);
		Assert.False(values.ContainsKey("CloudQuality"));
		Assert.Equal(shadowbringers.Preset(GraphicsPreset.Maximum),
			shadowbringers.Resolve(GraphicsPreset.Maximum, custom));
	}

	[Fact]
	public void KeepsTheSettingsAndSetsABrokenFileAside()
	{
		using var config = new TempDirectory();
		var path = config.Combine("settings.json");
		var saved = new Configuration { Preset = null, AcceptedEulas = ["evercold"] };
		saved.Graphics["SSAO_DX11"] = 4;
		saved.MonitorDisplaySize = new ScreenSize(1920, 1080);

		saved.Save(path);
		var loaded = Configuration.Load(path);
		File.WriteAllText(path, "{ not json");
		var reset = Configuration.Load(path);

		Assert.Null(loaded.Preset);
		Assert.Equal(4, loaded.Graphics["SSAO_DX11"]);
		Assert.Equal(["evercold"], loaded.AcceptedEulas);
		Assert.Equal(new ScreenSize(1920, 1080), loaded.MonitorDisplaySize);
		Assert.Equal(GraphicsPreset.HighDesktop, reset.Preset);
		Assert.True(File.Exists(path + ".broken"));
	}

	[Theory]
	[InlineData("{\"Preset\":99}")]
	[InlineData("{\"Display\":null}")]
	[InlineData("{\"Wine\":null}")]
	[InlineData("{\"Wine\":{\"CustomWinePath\":null}}")]
	public void InvalidOrNullSettingsFallBackToDefaults(string json)
	{
		using var config = new TempDirectory();
		var path = config.Combine("settings.json");
		File.WriteAllText(path, json);

		var loaded = Configuration.Load(path);

		Assert.Equal(GraphicsPreset.HighDesktop, loaded.Preset);
		Assert.Equal(ScreenMode.Windowed, loaded.Display.ScreenMode);
		Assert.Equal(WineVersion.Stable, loaded.Wine.Wine);
		Assert.True(File.Exists(path + ".broken"));
	}

	[Fact]
	public void AnUnreadableSettingsFileFallsBackToDefaults()
	{
		if (!OperatingSystem.IsLinux() || Environment.IsPrivilegedProcess)
		{
			return;
		}

		using var config = new TempDirectory();
		var path = config.Combine("settings.json");
		File.WriteAllText(path, "{}");
		File.SetUnixFileMode(path, UnixFileMode.None);

		var loaded = Configuration.Load(path);

		Assert.Equal(GraphicsPreset.HighDesktop, loaded.Preset);
	}
}
