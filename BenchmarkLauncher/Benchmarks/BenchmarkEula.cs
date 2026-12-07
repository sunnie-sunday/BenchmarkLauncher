// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Collections;
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Resources;
using BenchmarkLauncher.Common;
using BenchmarkLauncher.Settings;

namespace BenchmarkLauncher.Benchmarks;

/// <summary>
/// Reads Square Enix's end user license agreement from a benchmark's own official launcher,
/// which shows it before every run. It is embedded there as RTF in the launcher's .NET
/// resources, one per language. Nothing is bundled: the text comes from the user's copy.
/// </summary>
internal static class BenchmarkEula
{
	// The resources of every supported official launcher (see docs/ARCHITECTURE.md)
	private const string ResourcesName =
		"ffxivbenchmarklanucher_proto.Properties.Resources.resources";

	/// <summary>The EULA as plain text in the language, or null if it can't be read.</summary>
	public static string? Read(BenchmarkSource source, GameLanguage language)
	{
		try
		{
			using var launcher = OpenLauncher(source);
			var rtf = launcher is null ? null : ReadRtf(launcher, source.Profile, language);
			return rtf is null ? null : RtfText.ToPlainText(rtf);
		}
		catch (Exception exception) when (exception is IOException
			or InvalidDataException or BadImageFormatException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	/// <summary>
	/// The resource names to try: Shadowbringers to Dawntrail name the expansion,
	/// Evercold doesn't. English is the North American text, matching the region the
	/// launcher pairs with English.
	/// </summary>
	internal static IReadOnlyList<string> ResourceKeys(
		BenchmarkProfile profile, GameLanguage language)
	{
		var suffix = language switch
		{
			GameLanguage.Japanese => "JA",
			GameLanguage.German => "DE",
			GameLanguage.French => "FR",
			_ => "EN_NA_",
		};
		return
		[
			$"FFXIV_{profile.DisplayName}_Benchmark_EULA_{suffix}",
			$"FFXIV_Benchmark_EULA_{suffix}",
		];
	}

	/// <summary>The official launcher's bytes, from the zip or the benchmark folder.</summary>
	private static Stream? OpenLauncher(BenchmarkSource source)
	{
		if (source.Kind == BenchmarkSourceKind.Zip)
		{
			using var archive = ZipFile.OpenRead(source.Path);
			var entry = archive.Entries.FirstOrDefault(entry =>
				entry.FullName.StartsWith(source.EntryPrefix, StringComparison.Ordinal)
				&& string.Equals(entry.FullName[source.EntryPrefix.Length..],
					source.Profile.LauncherExe, StringComparison.OrdinalIgnoreCase));
			if (entry is null)
			{
				return null;
			}

			// The PE reader needs to seek, which a zip entry can't
			var memory = new MemoryStream();
			using (var input = entry.Open())
			{
				input.CopyTo(memory);
			}

			memory.Position = 0;
			return memory;
		}

		var options = new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive };
		var path = Directory.EnumerateFiles(source.Path, source.Profile.LauncherExe, options)
			.FirstOrDefault();
		return path is null ? null : File.OpenRead(path);
	}

	/// <summary>
	/// Finds the launcher's embedded <c>.resources</c> through its .NET metadata, without
	/// loading or running it, then reads the EULA string from it.
	/// </summary>
	private static string? ReadRtf(Stream launcher, BenchmarkProfile profile, GameLanguage language)
	{
		using var pe = new PEReader(launcher);
		var corHeader = pe.PEHeaders.CorHeader;
		if (!pe.HasMetadata || corHeader is null)
		{
			return null;
		}

		var metadata = pe.GetMetadataReader();
		foreach (var handle in metadata.ManifestResources)
		{
			var resource = metadata.GetManifestResource(handle);
			if (!resource.Implementation.IsNil
				|| !metadata.StringComparer.Equals(resource.Name, ResourcesName))
			{
				continue;
			}

			// Embedded resources sit in the CLI resources block, each prefixed by its length
			var block = pe.GetSectionData(corHeader.ResourcesDirectory.RelativeVirtualAddress);
			var reader = block.GetReader();
			reader.Offset = checked((int)resource.Offset);
			var bytes = reader.ReadBytes(reader.ReadInt32());
			using var resources = new ResourceReader(new MemoryStream(bytes));
			return FindString(resources, ResourceKeys(profile, language));
		}

		return null;
	}

	/// <summary>
	/// The first of the keys found. Only the matching entry's value is read: the others
	/// include images, which would need a deserializer .NET no longer ships.
	/// </summary>
	private static string? FindString(ResourceReader resources, IReadOnlyList<string> keys)
	{
		var found = new Dictionary<string, string>(StringComparer.Ordinal);
		IDictionaryEnumerator entries = resources.GetEnumerator();
		while (entries.MoveNext())
		{
			if (entries.Key is string key && keys.Contains(key)
				&& entries.Value is string value)
			{
				found[key] = value;
			}
		}

		return keys
			.Select(key => found.GetValueOrDefault(key))
			.FirstOrDefault(value => value is not null);
	}
}
