// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Text.Json;
using System.Text.Json.Serialization;
using BenchmarkLauncher.Settings;

namespace BenchmarkLauncher.Results;

/// <summary>One finished run, as kept in the history.</summary>
/// <param name="Preset">The preset used, or null when settings were customized.</param>
internal sealed record RunResult(
	DateTime FinishedUtc,
	string ProfileId,
	string SourceName,
	GraphicsPreset? Preset,
	ScreenMode ScreenMode,
	int Width,
	int Height,
	int Score,
	double FpsAverage,
	IReadOnlyDictionary<string, int> Settings);

/// <summary>
/// Every run's score, kept in <c>results.json</c> in the data folder rather than in the
/// benchmark folder, so it survives removing or re-extracting a benchmark.
/// </summary>
internal sealed class ResultHistory(string path)
{
	private static readonly JsonSerializerOptions JsonOptions = new()
	{
		WriteIndented = true,
		Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
		RespectNullableAnnotations = true,
	};

	public string Path { get; } = path;

	/// <summary>All runs, oldest first. Throws on an unreadable file rather than lose it.</summary>
	public IReadOnlyList<RunResult> Load()
	{
		if (!File.Exists(Path))
		{
			return [];
		}

		try
		{
			return JsonSerializer.Deserialize<List<RunResult>>(File.ReadAllText(Path), JsonOptions)
				?? [];
		}
		catch (JsonException exception)
		{
			throw new InvalidDataException($"{Path} is not a valid results file.", exception);
		}
		catch (Exception exception) when (
			exception is IOException or UnauthorizedAccessException)
		{
			throw new IOException($"{Path} could not be read.", exception);
		}
	}

	/// <summary>Adds a run, replacing the file only once the new one is fully written.</summary>
	public void Append(RunResult result)
	{
		List<RunResult> results = [.. Load(), result];
		Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
		var temporary = Path + ".tmp";
		File.WriteAllText(temporary, JsonSerializer.Serialize(results, JsonOptions));
		File.Move(temporary, Path, overwrite: true);
	}
}
