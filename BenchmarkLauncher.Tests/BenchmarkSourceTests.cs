// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using BenchmarkLauncher.Benchmarks;

namespace BenchmarkLauncher.Tests;

public class BenchmarkSourceTests
{
	[Fact]
	public void CatalogHasEveryBenchmarkOnce()
	{
		Assert.Equal(
			["heavensward", "stormblood", "shadowbringers", "endwalker", "dawntrail", "evercold"],
			BenchmarkCatalog.All.Select(profile => profile.Id));
		Assert.Equal(
			BenchmarkCatalog.All.Count,
			BenchmarkCatalog.All.Select(profile => profile.LauncherExe).Distinct().Count());
	}

	[Fact]
	public void CatalogMatchesLauncherNamesIgnoringCase()
	{
		Assert.Equal(
			"dawntrail", BenchmarkCatalog.FindByLauncherExe("FFXIV-Dawntrail-Bench.exe")?.Id);
		Assert.Null(BenchmarkCatalog.FindByLauncherExe("ffxiv_dx11.exe"));
	}

	[Fact]
	public void RecognizesAnOfficialZipByItsContents()
	{
		using var temp = new TempDirectory();
		// Renamed on purpose: detection must not depend on the zip name
		var zip = temp.CreateBenchmarkZip("renamed.zip", "ffxiv-evercold-bench.exe");

		var source = BenchmarkSource.TryOpen(zip);

		Assert.NotNull(source);
		Assert.Equal(BenchmarkSourceKind.Zip, source.Kind);
		Assert.Equal("evercold", source.Profile.Id);
		Assert.Equal("", source.EntryPrefix);
		Assert.Equal("renamed", source.Name);
		Assert.Equal(new FileInfo(zip).Length, source.Length);
	}

	[Fact]
	public void RecognizesAZipRepackedInsideOneFolder()
	{
		using var temp = new TempDirectory();
		var zip = temp.CreateBenchmarkZip("hw.zip", "ffxiv-heavensward-bench.exe", "bench/");

		var source = BenchmarkSource.TryOpen(zip);

		Assert.Equal("heavensward", source?.Profile.Id);
		Assert.Equal("bench/", source?.EntryPrefix);
	}

	[Fact]
	public void IgnoresZipsThatAreNotBenchmarks()
	{
		using var temp = new TempDirectory();
		var noGame = temp.CreateZip("nogame.zip", "ffxiv-evercold-bench.exe", "data/data.txt");
		var tooDeep = temp.CreateBenchmarkZip("deep.zip", "ffxiv-evercold-bench.exe", "a/b/");
		var other = temp.CreateZip("other.zip", "readme.txt");
		var corrupt = temp.Combine("corrupt.zip");
		File.WriteAllText(corrupt, "not a zip");

		Assert.Null(BenchmarkSource.TryOpen(noGame));
		Assert.Null(BenchmarkSource.TryOpen(tooDeep));
		Assert.Null(BenchmarkSource.TryOpen(other));
		Assert.Null(BenchmarkSource.TryOpen(corrupt));
		Assert.Null(BenchmarkSource.TryOpen(temp.Combine("missing.zip")));
	}

	[Fact]
	public void RecognizesAnExtractedFolder()
	{
		using var temp = new TempDirectory();
		var root = Directory.CreateDirectory(temp.Combine("ffxiv-stormblood-bench")).FullName;
		Directory.CreateDirectory(Path.Combine(root, "game"));
		File.WriteAllText(Path.Combine(root, "ffxiv-stormblood-bench.exe"), "");
		File.WriteAllText(Path.Combine(root, "game", "ffxiv_dx11.exe"), "");

		var source = BenchmarkSource.TryOpen(root);

		Assert.Equal(BenchmarkSourceKind.Folder, source?.Kind);
		Assert.Equal("stormblood", source?.Profile.Id);
	}

	[Fact]
	public void CacheKeyChangesWhenTheZipChanges()
	{
		using var temp = new TempDirectory();
		var zip = temp.CreateBenchmarkZip("ew.zip", "ffxiv-endwalker-bench.exe");
		var before = BenchmarkSource.TryOpen(zip)!.CacheKey;

		File.SetLastWriteTimeUtc(zip, DateTime.UtcNow.AddDays(1));

		Assert.NotEqual(before, BenchmarkSource.TryOpen(zip)!.CacheKey);
	}

	[Fact]
	public void ScannerListsBenchmarksByRelease()
	{
		using var temp = new TempDirectory();
		temp.CreateBenchmarkZip("b.zip", "ffxiv-evercold-bench.exe");
		temp.CreateBenchmarkZip("a.zip", "ffxiv-heavensward-bench.exe");
		temp.CreateZip("unrelated.zip", "readme.txt");

		var sources = BenchmarkScanner.Scan([temp.Path, temp.Path, temp.Combine("missing")]);

		Assert.Equal(["heavensward", "evercold"], sources.Select(source => source.Profile.Id));
	}
}
