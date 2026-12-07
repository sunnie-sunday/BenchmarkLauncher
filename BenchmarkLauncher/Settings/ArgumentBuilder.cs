// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Globalization;

namespace BenchmarkLauncher.Settings;

/// <summary>
/// Builds the arguments of <c>game/ffxiv_dx11.exe</c>, as the official launchers do: display
/// options, then every graphics setting the benchmark accepts.
/// </summary>
internal static class ArgumentBuilder
{
	// The official launchers' default, which they never change for a run
	private const int Gamma = 50;

	/// <param name="values">
	/// Graphics values by key. Keys the benchmark doesn't accept are ignored, so settings can
	/// be carried between benchmarks. Each accepted key must have a valid value.
	/// </param>
	/// <param name="characterCreation">Opens the character creator, not the benchmark.</param>
	public static IReadOnlyList<string> Build(
		GraphicsProfile graphics,
		LaunchOptions options,
		IReadOnlyDictionary<string, int> values,
		bool characterCreation = false)
	{
		if (options.Width <= 0 || options.Height <= 0)
		{
			throw new ArgumentException("The resolution must be positive.", nameof(options));
		}

		var arguments = new List<string> { Sys("Language", (int)options.Language) };
		if (graphics.PassesRegion)
		{
			arguments.Add(Sys("Region", Region(options.Language)));
		}

		// Like the official launchers: frame rate capped only in the character creator
		arguments.Add(Sys("Fps", characterCreation ? 1 : 0));
		arguments.Add(Sys("ScreenMode", (int)options.ScreenMode));
		arguments.Add(Sys("ScreenWidth", options.Width));
		arguments.Add(Sys("ScreenHeight", options.Height));
		arguments.Add(Sys("FullScreenWidth", options.Width));
		arguments.Add(Sys("FullScreenHeight", options.Height));
		arguments.Add(Sys("Gamma", Gamma));

		foreach (var setting in graphics.Settings.Select(setting => setting.Setting))
		{
			if (!values.TryGetValue(setting.Key, out var value) || !setting.IsValid(value))
			{
				throw new ArgumentException(
					$"Missing or invalid value for {setting.Key}.", nameof(values));
			}

			arguments.Add(Sys(setting.Key, value));
		}

		arguments.AddRange(graphics.FixedArguments);
		if (characterCreation)
		{
			arguments.Add("Bench.CharacterCreation=1");
		}

		return arguments;
	}

	/// <summary>The region matching the language, as the official launchers pair them.</summary>
	private static int Region(GameLanguage language)
	{
		return language switch
		{
			GameLanguage.Japanese => 1,
			GameLanguage.English => 2,
			_ => 3,
		};
	}

	private static string Sys(string key, int value)
	{
		return string.Create(CultureInfo.InvariantCulture, $"SYS.{key}={value}");
	}
}
