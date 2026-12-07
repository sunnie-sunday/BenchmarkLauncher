// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Globalization;
using System.Text;

namespace BenchmarkLauncher.Results;

/// <summary>The result the game writes to the <c>[SCORE]</c> section after a full run.</summary>
/// <param name="Values">Every <c>SCORE_*</c> entry as written, including the settings used.</param>
internal sealed record ScoreResult(
	int Score,
	double FpsAverage,
	IReadOnlyDictionary<string, string> Values);

/// <summary>
/// Minimal reader and writer for <c>ffxivbenchmarklauncher.ini</c>, the file the official
/// launcher and the game share at the benchmark root. Sections and keys are matched ignoring
/// case like the Windows profile API, and anything not edited is written back unchanged.
/// </summary>
internal sealed class BenchIni
{
	public const string FileName = "ffxivbenchmarklauncher.ini";
	public const string ScoreSection = "SCORE";
	public const string EnvironmentSection = "EVN";

	// Lines before the first section are kept under an unnamed section
	private readonly List<(string Name, List<string> Lines)> sections = [("", [])];

	public static BenchIni Load(string path)
	{
		var ini = new BenchIni();
		if (!File.Exists(path))
		{
			return ini;
		}

		foreach (var line in File.ReadAllLines(path))
		{
			var trimmed = line.Trim();
			if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
			{
				ini.sections.Add((trimmed[1..^1].Trim(), []));
			}
			else
			{
				ini.sections[^1].Lines.Add(line);
			}
		}

		return ini;
	}

	/// <summary>The <c>key=value</c> entries of a section, empty when it doesn't exist.</summary>
	public IReadOnlyDictionary<string, string> GetSection(string name)
	{
		var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (var section in sections.Where(section => Matches(section.Name, name)))
		{
			foreach (var line in section.Lines)
			{
				if (KeyOf(line) is { } key)
				{
					entries.TryAdd(key, line[(line.IndexOf('=') + 1)..].Trim());
				}
			}
		}

		return entries;
	}

	/// <summary>
	/// Sets entries in a section, replacing a key's line where it is and adding the others at
	/// the end. The section is created if missing.
	/// </summary>
	public void SetValues(string name, IEnumerable<KeyValuePair<string, string>> values)
	{
		var index = sections.FindIndex(section =>
			section.Name.Length > 0 && Matches(section.Name, name));
		if (index < 0)
		{
			sections.Add((name, []));
			index = sections.Count - 1;
		}

		var lines = sections[index].Lines;
		foreach (var (key, value) in values)
		{
			var line = lines.FindIndex(line => Matches(KeyOf(line) ?? "", key));
			if (line >= 0)
			{
				lines[line] = $"{key}={value}";
			}
			else
			{
				lines.Add($"{key}={value}");
			}
		}
	}

	/// <summary>Removes entries from a section, if present.</summary>
	public void RemoveValues(string name, IEnumerable<string> keys)
	{
		var removed = keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
		foreach (var (_, lines) in sections.Where(section =>
			section.Name.Length > 0 && Matches(section.Name, name)))
		{
			lines.RemoveAll(line => KeyOf(line) is { } key && removed.Contains(key));
		}
	}

	public void RemoveSection(string name)
	{
		sections.RemoveAll(section => section.Name.Length > 0 && Matches(section.Name, name));
	}

	public void Save(string path)
	{
		var builder = new StringBuilder();
		foreach (var (name, lines) in sections)
		{
			if (name.Length > 0)
			{
				builder.Append('[').Append(name).Append("]\r\n");
			}

			foreach (var line in lines)
			{
				builder.Append(line).Append("\r\n");
			}
		}

		File.WriteAllText(path, builder.ToString());
	}

	/// <summary>The score of the last complete run, or null if there is none.</summary>
	public ScoreResult? ReadScore()
	{
		var values = GetSection(ScoreSection);
		var invariant = CultureInfo.InvariantCulture;
		if (!values.TryGetValue("SCORE", out var score)
			|| !int.TryParse(score, NumberStyles.Integer, invariant, out var points))
		{
			return null;
		}

		var fps = values.TryGetValue("SCORE_FPSAVERAGE", out var average)
			&& double.TryParse(average, NumberStyles.Float, invariant, out var parsed)
				? parsed
				: 0;
		return new ScoreResult(points, fps, values);
	}

	/// <summary>
	/// Prepares a benchmark folder's ini before a run, as the official launcher does: writes
	/// the run's settings to <c>[EVN]</c>, removing the <paramref name="obsolete"/> entries,
	/// and removes the previous score so a run that stops early isn't mistaken for a new
	/// result. Creates the ini if needed.
	/// </summary>
	public static void Prepare(
		string benchmarkDirectory,
		IEnumerable<KeyValuePair<string, string>> environment,
		IEnumerable<string>? obsolete = null)
	{
		var path = Path.Combine(benchmarkDirectory, FileName);
		var ini = Load(path);
		ini.RemoveValues(EnvironmentSection, obsolete ?? []);
		ini.SetValues(EnvironmentSection, environment);
		ini.RemoveSection(ScoreSection);
		ini.Save(path);
	}

	/// <summary>The key of a <c>key=value</c> line, or null for anything else.</summary>
	private static string? KeyOf(string line)
	{
		var separator = line.IndexOf('=');
		return separator > 0 && !line.TrimStart().StartsWith(';')
			? line[..separator].Trim()
			: null;
	}

	private static bool Matches(string sectionName, string name)
	{
		return string.Equals(sectionName, name, StringComparison.OrdinalIgnoreCase);
	}
}
