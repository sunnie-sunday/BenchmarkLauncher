// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

namespace BenchmarkLauncher.Benchmarks;

/// <summary>Finds benchmark zips and folders in the download folders.</summary>
internal static class BenchmarkScanner
{
	// Case-insensitive like TryOpen; keep hidden files, as the plain overload does
	private static readonly EnumerationOptions ZipOptions = new()
	{
		MatchCasing = MatchCasing.CaseInsensitive,
		AttributesToSkip = 0,
		IgnoreInaccessible = false,
	};

	/// <summary>
	/// Lists the benchmarks found directly inside each folder (zips and extracted folders, not
	/// recursively), ordered by release, then name and path. A path found twice is listed once,
	/// and a zip found twice by identity (same benchmark and size) is listed once. With a
	/// cache, its copies whose zip was not found are listed too, so they stay reachable.
	/// </summary>
	public static IReadOnlyList<BenchmarkSource> Scan(
		IEnumerable<string> directories, ZipCache? cache = null)
	{
		var sources = new List<BenchmarkSource>();
		var seenPaths = new HashSet<string>(StringComparer.Ordinal);
		var seenZips = new HashSet<string>(StringComparer.Ordinal);
		var cacheRoot = cache is null ? null : Path.GetFullPath(cache.Root);

		foreach (var directory in directories.Where(Directory.Exists))
		{
			IEnumerable<string> candidates;
			try
			{
				candidates = Directory.EnumerateFiles(directory, "*.zip", ZipOptions)
					.Concat(Directory.EnumerateDirectories(directory))
					.ToList();
			}
			catch (Exception exception) when (
				exception is IOException or UnauthorizedAccessException)
			{
				continue;
			}

			foreach (var candidate in candidates)
			{
				// The cache folders are listed as extracted copies below, with a Remove action
				if (cacheRoot is not null && IsUnder(candidate, cacheRoot))
				{
					continue;
				}

				var source = BenchmarkSource.TryOpen(candidate);
				if (source is null || !seenPaths.Add(source.Path))
				{
					continue;
				}

				if (source.Kind == BenchmarkSourceKind.Zip && !seenZips.Add(source.CacheKey))
				{
					continue;
				}

				sources.Add(source);
			}
		}

		foreach (var extracted in cache?.EnumerateExtracted() ?? [])
		{
			if (seenZips.Add(extracted.CacheKey))
			{
				sources.Add(extracted);
			}
		}

		return sources
			.OrderBy(source => source.Profile.Year)
			.ThenBy(source => source.Name, StringComparer.OrdinalIgnoreCase)
			.ThenBy(source => source.Path, StringComparer.Ordinal)
			.ToList();
	}

	private static bool IsUnder(string path, string root)
	{
		var directory = Path.GetFullPath(path);
		var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))
			+ Path.DirectorySeparatorChar;
		return directory.StartsWith(prefix, StringComparison.Ordinal);
	}
}
