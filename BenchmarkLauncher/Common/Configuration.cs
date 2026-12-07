// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Text.Json;
using System.Text.Json.Serialization;
using BenchmarkLauncher.Settings;
using BenchmarkLauncher.Wine;

namespace BenchmarkLauncher.Common;

/// <summary>The user's choices, kept in <c>settings.json</c> in the config folder.</summary>
internal sealed class Configuration
{
	private static readonly JsonSerializerOptions JsonOptions = new()
	{
		WriteIndented = true,
		Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
		RespectNullableAnnotations = true,
	};

	public LaunchOptions Display { get; set; } = new();

	/// <summary>
	/// The display modes of the monitor the game uses, found on the last launch, from which
	/// the resolutions are offered. Empty until then.
	/// </summary>
	public List<ScreenSize> MonitorModes { get; set; } = [];

	/// <summary>
	/// The desktop size of the monitor the game uses, when Evercold's helper reports it.
	/// Null until an Evercold launch.
	/// </summary>
	public ScreenSize? MonitorDisplaySize { get; set; }

	/// <summary>The official preset to run with, or null for <see cref="Graphics"/>.</summary>
	public GraphicsPreset? Preset { get; set; } = GraphicsPreset.HighDesktop;

	/// <summary>
	/// Custom graphics values by key, shared by every benchmark: each uses the keys it
	/// accepts (see <see cref="GraphicsProfile.Resolve"/>).
	/// </summary>
	public Dictionary<string, int> Graphics { get; set; } = [];

	public WineSettings Wine { get; set; } = new();

	/// <summary>Folders scanned for benchmarks besides the download folders.</summary>
	public List<string> ScanDirectories { get; set; } = [];

	/// <summary>Benchmarks whose EULA the user agreed to, by profile id.</summary>
	public List<string> AcceptedEulas { get; set; } = [];

	/// <summary>Path of the benchmark selected last.</summary>
	public string? SelectedPath { get; set; }

	/// <summary>
	/// Loads the settings, or defaults when there are none. An unreadable file is kept
	/// aside as <c>settings.json.broken</c> rather than overwritten by the next save.
	/// </summary>
	public static Configuration Load(string path)
	{
		if (!File.Exists(path))
		{
			return new Configuration();
		}

		try
		{
			return JsonSerializer.Deserialize<Configuration>(File.ReadAllText(path), JsonOptions)
				?? new Configuration();
		}
		catch (Exception exception) when (
			exception is JsonException or IOException or UnauthorizedAccessException)
		{
			MoveAside(path);
			return new Configuration();
		}
	}

	/// <summary>Keeps a broken settings file for inspection, when the folder allows it.</summary>
	private static void MoveAside(string path)
	{
		try
		{
			File.Move(path, path + ".broken", overwrite: true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// Best effort: the defaults are used either way
		}
	}

	/// <summary>Saves the settings, replacing the file only once the new one is written.</summary>
	public void Save(string path)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		var temporary = path + ".tmp";
		File.WriteAllText(temporary, JsonSerializer.Serialize(this, JsonOptions));
		File.Move(temporary, path, overwrite: true);
	}
}
