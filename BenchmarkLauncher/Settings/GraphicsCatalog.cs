// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using BenchmarkLauncher.Benchmarks;

namespace BenchmarkLauncher.Settings;

/// <summary>A graphics setting a benchmark accepts, with its value in each preset.</summary>
internal sealed record ProfileSetting(GraphicsSetting Setting, IReadOnlyList<int> Presets);

/// <summary>Everything a benchmark accepts beyond the display options.</summary>
/// <param name="Settings">Graphics settings, in display order.</param>
/// <param name="PassesRegion">Whether the game takes <c>SYS.Region</c> (Dawntrail onwards).</param>
/// <param name="FixedArguments">Arguments its official launcher always passes as-is.</param>
/// <param name="LanguageIniKey">
/// The language's key in the ini's <c>[EVN]</c> section, misspelt until Dawntrail.
/// </param>
/// <param name="IniKeys">Settings stored in <c>[EVN]</c> under another name.</param>
internal sealed record GraphicsProfile(
	IReadOnlyList<ProfileSetting> Settings,
	bool PassesRegion,
	IReadOnlyList<string> FixedArguments,
	string LanguageIniKey,
	IReadOnlyDictionary<string, string> IniKeys)
{
	/// <summary>The setting's key in the ini's <c>[EVN]</c> section.</summary>
	public string IniKey(string key)
	{
		return IniKeys.GetValueOrDefault(key, key);
	}

	/// <summary>Every setting's value in the preset, by key.</summary>
	public Dictionary<string, int> Preset(GraphicsPreset preset)
	{
		return Settings.ToDictionary(
			setting => setting.Setting.Key, setting => setting.Presets[(int)preset]);
	}

	/// <summary>
	/// The values to run with: the preset's, or with no preset the custom values this
	/// benchmark accepts, completed by <paramref name="fallback"/> for missing or invalid
	/// ones (custom values may come from another benchmark).
	/// </summary>
	public Dictionary<string, int> Resolve(
		GraphicsPreset? preset,
		IReadOnlyDictionary<string, int> custom,
		GraphicsPreset fallback = GraphicsPreset.HighDesktop)
	{
		if (preset is { } chosen)
		{
			return Preset(chosen);
		}

		return Settings.ToDictionary(
			setting => setting.Setting.Key,
			setting => custom.TryGetValue(setting.Setting.Key, out var value)
				&& setting.Setting.IsValid(value)
					? value
					: setting.Presets[(int)fallback]);
	}
}

/// <summary>
/// The graphics settings, option ranges and presets of each benchmark, as defined by its
/// official launcher. The facts and their sources are listed in <c>docs/ARCHITECTURE.md</c>.
/// </summary>
internal static class GraphicsCatalog
{
	private const string Resolution = "Resolution";
	private const string Textures = "Textures";
	private const string General = "General";
	private const string Shadows = "Shadows";
	private const string Physics = "Movement physics";
	private const string Effects = "Effects";

	private static readonly GraphicsSetting UpscaleType = Choice(
		"GraphicsRezoUpscaleType", Resolution, "Graphics upscaling",
		(1, "NVIDIA DLSS"), (0, "AMD FSR"));
	private static readonly GraphicsSetting RezoScale = new(
		"GraphicsRezoScale", Resolution, "3D resolution scaling (%)", [], 50, 100);
	private static readonly GraphicsSetting DynamicRezo = Toggle(
		"DynamicRezoType", Resolution, "Dynamic resolution");
	private static readonly GraphicsSetting DynamicRezoThreshold = Choice(
		"DynamicRezoThreshold", Resolution, "Dynamic resolution threshold",
		(2, "Below 60 fps"), (1, "Below 30 fps"), (0, "Always on"));

	private static readonly GraphicsSetting TextureResolution = Choice(
		"TextureRezoType", Textures, "Texture resolution", (1, "High"), (0, "Normal"));
	private static readonly GraphicsSetting TextureFilter = Choice(
		"TextureFilterQuality_DX11", Textures, "Texture filtering",
		(2, "Anisotropic"), (1, "Trilinear"), (0, "Bilinear"));
	private static readonly GraphicsSetting Anisotropic = Choice(
		"TextureAnisotropicQuality_DX11", Textures, "Anisotropic filtering",
		(2, "x16"), (1, "x8"), (0, "x4"));

	private static readonly GraphicsSetting OcclusionCulling = Toggle(
		"OcclusionCulling_DX11", General, "Occlusion culling");
	private static readonly GraphicsSetting DistantLod = Toggle(
		"LodType_DX11", General, "LOD on distant objects");
	private static readonly GraphicsSetting Grass = Choice(
		"GrassQuality_DX11", General, "Grass quality",
		(3, "High"), (2, "Normal"), (1, "Low"), (0, "Off"));
	private static readonly GraphicsSetting GrassInteraction = Toggle(
		"GrassEnableDynamicInterference", General, "Dynamic grass interaction");
	private static readonly GraphicsSetting Parallax = Choice(
		"ParallaxOcclusion_DX11", General, "Parallax occlusion", (1, "High"), (0, "Normal"));
	private static readonly GraphicsSetting Tessellation = Choice(
		"Tessellation_DX11", General, "Tessellation", (1, "High"), (0, "Normal"));
	private static readonly GraphicsSetting GlareRepresentation = Choice(
		"GlareRepresentation_DX11", General, "Glare", (1, "Standard"), (0, "Off"));
	private static readonly GraphicsSetting Clouds = Choice(
		"CloudQuality", General, "Cloud quality",
		(2, "Maximum"), (1, "High"), (0, "Standard"));
	private static readonly GraphicsSetting Reflections = Choice(
		"ReflectionType_DX11", General, "Real-time reflections",
		(3, "Maximum"), (2, "High"), (1, "Standard"), (0, "Off"));
	private static readonly GraphicsSetting TransparentLighting = Choice(
		"TranslucentQuality_DX11", General, "Transparent lighting quality",
		(1, "High"), (0, "Normal"));
	private static readonly GraphicsSetting AntiAliasing = Choice(
		"AntiAliasing_DX11", General, "Edge smoothing (anti-aliasing)",
		(3, "TSCMAA"), (2, "TSCMAA + Camera Jitter"), (1, "FXAA"), (0, "Off"));

	private static readonly GraphicsSetting SelfShadows = Choice(
		"ShadowVisibilityTypeSelf_DX11", Shadows, "Self", (1, "Display"), (0, "Hide"));
	private static readonly GraphicsSetting OtherShadows = Choice(
		"ShadowVisibilityTypeOther_DX11", Shadows, "Other NPCs", (1, "Display"), (0, "Hide"));
	private static readonly GraphicsSetting CharacterShadowLod = Toggle(
		"ShadowLOD_DX11", Shadows, "LOD on character shadows");
	private static readonly GraphicsSetting DistantShadowLod = Toggle(
		"ShadowBgLOD", Shadows, "LOD on distant object shadows");
	private static readonly GraphicsSetting ShadowResolution = Choice(
		"ShadowTextureSizeType_DX11", Shadows, "Shadow resolution",
		(2, "High - 2048p"), (1, "Normal - 1024p"), (0, "Low - 512p"));
	private static readonly GraphicsSetting ShadowCascading = Choice(
		"ShadowCascadeCountType_DX11", Shadows, "Shadow cascading",
		(2, "Best"), (1, "Normal"), (0, "Off"));
	private static readonly GraphicsSetting ShadowSoftening = Choice(
		"ShadowSoftShadowType_DX11", Shadows, "Shadow softening",
		(2, "Strongest"), (1, "Strong"), (0, "Weak"));
	private static readonly GraphicsSetting CastShadows = Choice(
		"ShadowLightValidType", Shadows, "Cast shadows",
		(2, "Maximum"), (1, "Normal"), (0, "Minimum"));

	private static readonly GraphicsSetting SelfPhysics = Choice(
		"PhysicsTypeSelf_DX11", Physics, "Self", (2, "Full"), (1, "Simple"), (0, "Off"));
	private static readonly GraphicsSetting OtherPhysics = Choice(
		"PhysicsTypeOther_DX11", Physics, "Other NPCs", (2, "Full"), (1, "Simple"), (0, "Off"));

	private static readonly GraphicsSetting WetSurfaces = Toggle(
		"WaterWet_DX11", Effects, "Wet surface effects");
	private static readonly GraphicsSetting LimbDarkening = Toggle(
		"Vignetting_DX11", Effects, "Limb darkening");
	private static readonly GraphicsSetting RadialBlur = Toggle(
		"RadialBlur_DX11", Effects, "Radial blur");
	private static readonly GraphicsSetting AmbientOcclusion = Choice(
		"SSAO_DX11", Effects, "Screen space ambient occlusion",
		(6, "GTAO: Quality"), (5, "GTAO: Standard"), (4, "HBAO+: Quality"),
		(3, "HBAO+: Standard"), (2, "Strong"), (1, "Light"), (0, "Off"));
	private static readonly GraphicsSetting Glare = Choice(
		"Glare_DX11", Effects, "Glare", (2, "Normal"), (1, "Low"), (0, "Off"));
	private static readonly GraphicsSetting WaterRefraction = Choice(
		"DistortionWater_DX11", Effects, "Water refraction",
		(2, "Normal"), (1, "Low"), (0, "Off"));
	private static readonly GraphicsSetting DepthOfField = Toggle(
		"DepthOfField_DX11", Effects, "Depth of field");

	// Names the ini uses up to Dawntrail for settings renamed in the game's arguments
	private static readonly Dictionary<string, string> DawntrailIniKeys = new()
	{
		["ParallaxOcclusion_DX11"] = "Parallax_DX11",
		["Tessellation_DX11"] = "WaterTess_DX11",
	};

	/// <summary>Shadowbringers and Endwalker share one launcher and the same tables.</summary>
	private static readonly GraphicsProfile Shadowbringers = new(
	[
		// Presets: Maximum, High (Desktop), High (Laptop), Standard (Desktop), Standard (Laptop)
		new(TextureFilter, [2, 2, 2, 1, 1]),
		new(Anisotropic, [2, 1, 0, 0, 0]),
		new(OcclusionCulling, [0, 1, 1, 1, 1]),
		new(DistantLod, [0, 0, 1, 1, 1]),
		new(Grass, [3, 3, 2, 1, 1]),
		new(Parallax, [1, 1, 1, 0, 0]),
		new(Tessellation, [1, 1, 1, 0, 0]),
		new(GlareRepresentation, [1, 1, 0, 0, 0]),
		new(Reflections, [3, 3, 0, 0, 0]),
		new(TransparentLighting, [1, 1, 0, 0, 0]),
		new(Limit(AntiAliasing, 0, 1), [1, 1, 1, 0, 0]),
		new(SelfShadows, [1, 1, 1, 1, 1]),
		new(OtherShadows, [1, 1, 1, 0, 0]),
		new(CharacterShadowLod, [0, 1, 1, 1, 1]),
		new(ShadowResolution, [2, 2, 1, 1, 1]),
		new(ShadowCascading, [2, 2, 2, 1, 1]),
		new(Limit(ShadowSoftening, 0, 1), [1, 1, 1, 0, 0]),
		new(SelfPhysics, [2, 2, 2, 2, 2]),
		new(OtherPhysics, [2, 2, 2, 1, 0]),
		new(WetSurfaces, [1, 1, 1, 1, 1]),
		new(LimbDarkening, [1, 1, 1, 0, 0]),
		new(RadialBlur, [1, 1, 1, 1, 1]),
		new(Limit(AmbientOcclusion, 0, 4), [4, 3, 3, 0, 0]),
		new(Glare, [2, 2, 2, 2, 2]),
		new(WaterRefraction, [2, 2, 2, 2, 2]),
		new(DepthOfField, [1, 1, 1, 1, 1]),
	], PassesRegion: false, FixedArguments: [], LanguageIniKey: "LAUNGUAGE",
	IniKeys: new Dictionary<string, string>(DawntrailIniKeys)
	{
		["WaterWet_DX11"] = "WaterWetness_DX11",
	});

	private static readonly GraphicsProfile Dawntrail = new(
	[
		new(UpscaleType, [0, 0, 0, 0, 0]),
		new(RezoScale, [100, 100, 100, 100, 100]),
		new(DynamicRezo, [0, 1, 1, 1, 1]),
		new(DynamicRezoThreshold, [2, 2, 2, 2, 2]),
		new(TextureResolution, [1, 1, 1, 0, 0]),
		new(TextureFilter, [2, 2, 2, 2, 2]),
		new(Anisotropic, [2, 1, 0, 0, 0]),
		new(DistantLod, [0, 0, 1, 1, 1]),
		new(Grass, [3, 3, 2, 1, 1]),
		new(GrassInteraction, [1, 1, 1, 0, 0]),
		new(Parallax, [1, 1, 1, 0, 0]),
		new(Tessellation, [1, 1, 1, 0, 0]),
		new(GlareRepresentation, [1, 1, 0, 0, 0]),
		new(Reflections, [3, 3, 0, 0, 0]),
		new(TransparentLighting, [1, 1, 0, 0, 0]),
		new(AntiAliasing, [3, 3, 1, 1, 0]),
		new(SelfShadows, [1, 1, 1, 1, 1]),
		new(OtherShadows, [1, 1, 1, 0, 0]),
		new(CharacterShadowLod, [0, 1, 1, 1, 1]),
		new(DistantShadowLod, [0, 0, 0, 1, 1]),
		new(ShadowResolution, [2, 2, 1, 1, 1]),
		new(ShadowCascading, [2, 2, 2, 1, 1]),
		new(ShadowSoftening, [2, 1, 1, 0, 0]),
		new(CastShadows, [2, 1, 1, 0, 0]),
		new(SelfPhysics, [2, 2, 2, 2, 2]),
		new(OtherPhysics, [2, 2, 2, 1, 0]),
		new(LimbDarkening, [1, 1, 1, 0, 0]),
		new(RadialBlur, [1, 1, 1, 1, 1]),
		new(AmbientOcclusion, [6, 5, 5, 3, 3]),
		new(Glare, [2, 2, 2, 2, 2]),
		new(WaterRefraction, [2, 2, 2, 2, 2]),
		new(DepthOfField, [1, 1, 1, 1, 1]),
	], PassesRegion: true, FixedArguments: [], LanguageIniKey: "LAUNGUAGE",
	IniKeys: DawntrailIniKeys);

	/// <summary>
	/// Dawntrail's settings without texture filtering, plus cloud quality, glare that can no
	/// longer be turned off, and a UI asset type its launcher always sets.
	/// </summary>
	private static readonly GraphicsProfile Evercold = new(
	[
		new(UpscaleType, [0, 0, 0, 0, 0]),
		new(RezoScale, [100, 100, 100, 100, 100]),
		new(DynamicRezo, [0, 1, 1, 1, 1]),
		new(DynamicRezoThreshold, [2, 2, 2, 2, 2]),
		new(TextureResolution, [1, 1, 1, 0, 0]),
		new(Anisotropic, [2, 1, 0, 0, 0]),
		new(DistantLod, [0, 0, 1, 1, 1]),
		new(Grass, [3, 3, 2, 1, 1]),
		new(GrassInteraction, [1, 1, 1, 0, 0]),
		new(Parallax, [1, 1, 1, 0, 0]),
		new(Tessellation, [1, 1, 1, 0, 0]),
		new(GlareRepresentation, [1, 1, 0, 0, 0]),
		new(Clouds, [2, 1, 0, 0, 0]),
		new(Reflections, [3, 3, 0, 0, 0]),
		new(TransparentLighting, [1, 1, 0, 0, 0]),
		new(AntiAliasing, [3, 3, 1, 1, 0]),
		new(SelfShadows, [1, 1, 1, 1, 1]),
		new(OtherShadows, [1, 1, 1, 0, 0]),
		new(CharacterShadowLod, [0, 1, 1, 1, 1]),
		new(DistantShadowLod, [0, 0, 0, 1, 1]),
		new(ShadowResolution, [2, 2, 1, 1, 1]),
		new(ShadowCascading, [2, 2, 2, 1, 1]),
		new(ShadowSoftening, [2, 1, 1, 0, 0]),
		new(CastShadows, [2, 1, 1, 0, 0]),
		new(SelfPhysics, [2, 2, 2, 2, 2]),
		new(OtherPhysics, [2, 2, 2, 1, 0]),
		new(LimbDarkening, [1, 1, 1, 0, 0]),
		new(RadialBlur, [1, 1, 1, 1, 1]),
		new(AmbientOcclusion, [6, 5, 5, 3, 3]),
		new(Limit(Glare, 1, 2), [2, 2, 2, 2, 2]),
		new(WaterRefraction, [2, 2, 2, 2, 2]),
		new(DepthOfField, [1, 1, 1, 1, 1]),
	], PassesRegion: true, FixedArguments: ["SYS.UiAssetType=1"], LanguageIniKey: "LANGUAGE",
	IniKeys: new Dictionary<string, string>());

	public static GraphicsProfile For(BenchmarkProfile profile)
	{
		return profile.Id switch
		{
			"shadowbringers" or "endwalker" => Shadowbringers,
			"dawntrail" => Dawntrail,
			"evercold" => Evercold,
			_ => throw new ArgumentException($"No graphics settings for '{profile.Id}'.",
				nameof(profile)),
		};
	}

	private static GraphicsSetting Choice(
		string key, string group, string label, params (int Value, string Label)[] options)
	{
		return new GraphicsSetting(
			key, group, label,
			[.. options.Select(option => new SettingOption(option.Value, option.Label))],
			options.Min(option => option.Value),
			options.Max(option => option.Value));
	}

	private static GraphicsSetting Toggle(string key, string group, string label)
	{
		return Choice(key, group, label, (1, "On"), (0, "Off"));
	}

	/// <summary>The same setting with only the options an older benchmark accepts.</summary>
	private static GraphicsSetting Limit(GraphicsSetting setting, int min, int max)
	{
		return setting with
		{
			Options =
			[
				.. setting.Options.Where(option => option.Value >= min && option.Value <= max),
			],
			Min = min,
			Max = max,
		};
	}
}
