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
			["shadowbringers", "endwalker", "dawntrail", "evercold"],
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
		var zip = temp.CreateBenchmarkZip("ew.zip", "ffxiv-endwalker-bench.exe", "bench/");

		var source = BenchmarkSource.TryOpen(zip);

		Assert.Equal("endwalker", source?.Profile.Id);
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
		var root = Directory.CreateDirectory(temp.Combine("ffxiv-shadowbringers-bench")).FullName;
		Directory.CreateDirectory(Path.Combine(root, "game"));
		File.WriteAllText(Path.Combine(root, "ffxiv-shadowbringers-bench.exe"), "");
		File.WriteAllText(Path.Combine(root, "game", "ffxiv_dx11.exe"), "");

		var source = BenchmarkSource.TryOpen(root);

		Assert.Equal(BenchmarkSourceKind.Folder, source?.Kind);
		Assert.Equal("shadowbringers", source?.Profile.Id);
	}

	[Fact]
	public void CacheKeyUsesTheProfileAndSize()
	{
		using var temp = new TempDirectory();
		var zip = temp.CreateBenchmarkZip("ew.zip", "ffxiv-endwalker-bench.exe");
		var key = BenchmarkSource.TryOpen(zip)!.CacheKey;

		File.SetLastWriteTimeUtc(zip, DateTime.UtcNow.AddDays(1));
		Assert.Equal(key, BenchmarkSource.TryOpen(zip)!.CacheKey);

		var renamed = Path.Combine(temp.Path, "renamed.zip");
		File.Move(zip, renamed);
		Assert.Equal(key, BenchmarkSource.TryOpen(renamed)!.CacheKey);

		temp.CreateBenchmarkZip("renamed.zip", "ffxiv-endwalker-bench.exe", "", "extra.txt");
		Assert.NotEqual(key, BenchmarkSource.TryOpen(renamed)!.CacheKey);
	}

	[Fact]
	public void ScannerFindsUppercaseZipsAndLauncherExes()
	{
		using var temp = new TempDirectory();
		temp.CreateBenchmarkZip("UPPER.ZIP", "ffxiv-evercold-bench.exe");
		var folder = Directory.CreateDirectory(temp.Combine("BENCH")).FullName;
		Directory.CreateDirectory(Path.Combine(folder, "game"));
		File.WriteAllText(Path.Combine(folder, "FFXIV-DAWNTRAIL-BENCH.EXE"), "");
		File.WriteAllText(Path.Combine(folder, "game", "ffxiv_dx11.exe"), "");

		var sources = BenchmarkScanner.Scan([temp.Path]);

		Assert.Equal(["dawntrail", "evercold"], sources.Select(source => source.Profile.Id));
	}

	[Fact]
	public void ScannerListsTheSameZipOnce()
	{
		using var first = new TempDirectory();
		using var second = new TempDirectory();
		first.CreateBenchmarkZip("evercold.zip", "ffxiv-evercold-bench.exe");
		second.CreateBenchmarkZip("evercold.zip", "ffxiv-evercold-bench.exe");

		var sources = BenchmarkScanner.Scan([first.Path, second.Path]);

		Assert.Single(sources);
		Assert.Equal("evercold", sources[0].Profile.Id);
	}

	[Fact]
	public async Task ScannerKeepsTheCopyOfAReplacedZipReachable()
	{
		using var temp = new TempDirectory();
		var cache = new ZipCache(temp.Combine("cache"));
		var zip = temp.CreateBenchmarkZip("dt.zip", "ffxiv-dawntrail-bench.exe");
		var cancellationToken = TestContext.Current.CancellationToken;
		var oldCopy = await cache.ExtractAsync(
			BenchmarkSource.TryOpen(zip)!, cancellationToken: cancellationToken);

		var before = BenchmarkScanner.Scan([temp.Path], cache);
		Assert.Single(before);
		Assert.Equal(BenchmarkSourceKind.Zip, before[0].Kind);

		temp.CreateBenchmarkZip("dt.zip", "ffxiv-dawntrail-bench.exe", "", "v11.txt");
		var sources = BenchmarkScanner.Scan([temp.Path], cache);

		Assert.Equal(2, sources.Count);
		var zipSource = Assert.Single(sources, source => source.Kind == BenchmarkSourceKind.Zip);
		Assert.Equal(CacheState.Missing, cache.GetState(zipSource));
		var extracted = Assert.Single(
			sources, source => source.Kind == BenchmarkSourceKind.Extracted);
		Assert.Equal(oldCopy, extracted.Path);
		Assert.Equal("dt", extracted.Name);
		Assert.Equal(CacheState.Ready, cache.GetState(extracted));

		cache.Remove(extracted);

		var remaining = BenchmarkScanner.Scan([temp.Path], cache);
		Assert.Equal([zipSource.Path], remaining.Select(source => source.Path));
	}

	[Fact]
	public async Task ScannerDoesNotListCacheFoldersAsBenchmarks()
	{
		using var temp = new TempDirectory();
		var cache = new ZipCache(temp.Combine("cache"));
		var zip = temp.CreateBenchmarkZip("dt.zip", "ffxiv-dawntrail-bench.exe");
		await cache.ExtractAsync(
			BenchmarkSource.TryOpen(zip)!, cancellationToken: TestContext.Current.CancellationToken);

		var sources = BenchmarkScanner.Scan([cache.Root], cache);

		Assert.Single(sources);
		Assert.Equal(BenchmarkSourceKind.Extracted, sources[0].Kind);
	}

	[Fact]
	public void ScannerListsBenchmarksByRelease()
	{
		using var temp = new TempDirectory();
		temp.CreateBenchmarkZip("b.zip", "ffxiv-evercold-bench.exe");
		temp.CreateBenchmarkZip("a.zip", "ffxiv-shadowbringers-bench.exe");
		temp.CreateZip("unrelated.zip", "readme.txt");

		var sources = BenchmarkScanner.Scan([temp.Path, temp.Path, temp.Combine("missing")]);

		Assert.Equal(["shadowbringers", "evercold"], sources.Select(source => source.Profile.Id));
	}
}
