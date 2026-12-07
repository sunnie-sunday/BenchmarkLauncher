// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using BenchmarkLauncher.Benchmarks;
using BenchmarkLauncher.Settings;

namespace BenchmarkLauncher.Tests;

public class ArgumentBuilderTests
{
	public static TheoryData<string> Profiles =>
		[.. BenchmarkCatalog.All.Select(profile => profile.Id)];

	[Theory]
	[MemberData(nameof(Profiles))]
	public void EveryPresetValueIsAValidOption(string id)
	{
		var graphics = Graphics(id);

		Assert.All(graphics.Settings, setting =>
		{
			Assert.Equal(5, setting.Presets.Count);
			Assert.All(setting.Presets, value => Assert.True(
				setting.Setting.IsValid(value), $"{setting.Setting.Key}={value}"));
		});
		Assert.Equal(
			graphics.Settings.Count,
			graphics.Settings.Select(setting => setting.Setting.Key).Distinct().Count());
	}

	[Fact]
	public void BuildsEvercoldMaximumLikeTheOfficialLauncher()
	{
		var graphics = Graphics("evercold");

		var arguments = ArgumentBuilder.Build(
			graphics, new LaunchOptions(), graphics.Preset(GraphicsPreset.Maximum));

		Assert.Equal(
		[
			"SYS.Language=1", "SYS.Region=2", "SYS.Fps=0", "SYS.ScreenMode=0",
			"SYS.ScreenWidth=1920", "SYS.ScreenHeight=1080",
			"SYS.FullScreenWidth=1920", "SYS.FullScreenHeight=1080", "SYS.Gamma=50",
			"SYS.GraphicsRezoUpscaleType=0", "SYS.GraphicsRezoScale=100",
			"SYS.DynamicRezoType=0", "SYS.DynamicRezoThreshold=2", "SYS.TextureRezoType=1",
			"SYS.TextureAnisotropicQuality_DX11=2", "SYS.LodType_DX11=0",
			"SYS.GrassQuality_DX11=3", "SYS.GrassEnableDynamicInterference=1",
			"SYS.ParallaxOcclusion_DX11=1", "SYS.Tessellation_DX11=1",
			"SYS.GlareRepresentation_DX11=1", "SYS.CloudQuality=2",
			"SYS.ReflectionType_DX11=3", "SYS.TranslucentQuality_DX11=1",
			"SYS.AntiAliasing_DX11=3", "SYS.ShadowVisibilityTypeSelf_DX11=1",
			"SYS.ShadowVisibilityTypeOther_DX11=1", "SYS.ShadowLOD_DX11=0", "SYS.ShadowBgLOD=0",
			"SYS.ShadowTextureSizeType_DX11=2", "SYS.ShadowCascadeCountType_DX11=2",
			"SYS.ShadowSoftShadowType_DX11=2", "SYS.ShadowLightValidType=2",
			"SYS.PhysicsTypeSelf_DX11=2", "SYS.PhysicsTypeOther_DX11=2", "SYS.Vignetting_DX11=1",
			"SYS.RadialBlur_DX11=1", "SYS.SSAO_DX11=6", "SYS.Glare_DX11=2",
			"SYS.DistortionWater_DX11=2", "SYS.DepthOfField_DX11=1", "SYS.UiAssetType=1",
		], arguments);
	}

	[Fact]
	public void OlderBenchmarksOnlyGetTheirOwnSettings()
	{
		var graphics = Graphics("shadowbringers");
		var values = Graphics("evercold").Preset(GraphicsPreset.HighDesktop);
		foreach (var (key, value) in graphics.Preset(GraphicsPreset.HighDesktop))
		{
			values.TryAdd(key, value);
		}

		// Shared keys keep Evercold's values; anti-aliasing is also out of range here, so
		// set it valid to isolate the SSAO range check
		values["AntiAliasing_DX11"] = 1;
		var exception = Assert.Throws<ArgumentException>(() =>
			ArgumentBuilder.Build(graphics, new LaunchOptions(), values));
		Assert.Contains("SSAO_DX11", exception.Message);

		values["SSAO_DX11"] = 4;
		var arguments = ArgumentBuilder.Build(graphics, new LaunchOptions(), values);

		Assert.DoesNotContain(arguments, argument => argument.StartsWith("SYS.Region="));
		Assert.DoesNotContain(arguments, argument => argument.StartsWith("SYS.CloudQuality="));
		Assert.Contains("SYS.WaterWet_DX11=1", arguments);
	}

	[Fact]
	public void TheCharacterCreatorCapsTheFrameRate()
	{
		var graphics = Graphics("dawntrail");
		var options = new LaunchOptions(ScreenMode.Borderless, 2560, 1440, GameLanguage.French);

		var arguments = ArgumentBuilder.Build(
			graphics, options, graphics.Preset(GraphicsPreset.StandardLaptop),
			characterCreation: true);

		Assert.Equal(
			["SYS.Language=3", "SYS.Region=3", "SYS.Fps=1", "SYS.ScreenMode=2"], arguments.Take(4));
		Assert.Equal("Bench.CharacterCreation=1", arguments[^1]);
	}

	[Fact]
	public void WritesTheSameSettingsUnderEachLaunchersIniNames()
	{
		var shadowbringers = Graphics("shadowbringers");
		var values = shadowbringers.Preset(GraphicsPreset.Maximum);
		var evercold = Graphics("evercold");

		var older = ArgumentBuilder.BuildEnvironment(
			shadowbringers, new LaunchOptions(Language: GameLanguage.German), null, values)
			.ToDictionary();
		var newer = ArgumentBuilder.BuildEnvironment(
			evercold, new LaunchOptions(), GraphicsPreset.Maximum,
			evercold.Preset(GraphicsPreset.Maximum)).ToDictionary();

		Assert.Equal("2", older["LAUNGUAGE"]);
		Assert.Equal("3", older["REGION"]);
		Assert.Equal("8", older["SPEC_DX11"]);
		Assert.Equal($"{values["ParallaxOcclusion_DX11"]}", older["Parallax_DX11"]);
		Assert.Equal($"{values["WaterWet_DX11"]}", older["WaterWetness_DX11"]);
		Assert.DoesNotContain("ParallaxOcclusion_DX11", older.Keys);
		Assert.Equal("1", newer["LANGUAGE"]);
		Assert.Equal("0", newer["SPEC_DX11"]);
		Assert.Contains("ParallaxOcclusion_DX11", newer.Keys);
	}

	private static GraphicsProfile Graphics(string id)
	{
		return GraphicsCatalog.For(BenchmarkCatalog.FindById(id)!);
	}
}
