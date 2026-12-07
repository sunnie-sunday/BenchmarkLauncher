// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using BenchmarkLauncher.Benchmarks;

namespace BenchmarkLauncher.Tests;

public sealed class ZipCacheTests : IDisposable
{
	private readonly TempDirectory temp = new();
	private readonly ZipCache cache;

	public ZipCacheTests()
	{
		cache = new ZipCache(temp.Combine("cache"));
	}

	public void Dispose()
	{
		temp.Dispose();
	}

	[Fact]
	public async Task ExtractsAZipOnceAndMarksIt()
	{
		var source = Open(
			temp.CreateBenchmarkZip("ffxiv-evercold-bench.zip", "ffxiv-evercold-bench.exe"));
		var reports = new List<ExtractionProgress>();
		Assert.Equal(CacheState.Missing, cache.GetState(source));

		var path = await cache.ExtractAsync(
			source, new SynchronousProgress(reports.Add), TestContext.Current.CancellationToken);

		Assert.Equal(cache.GetPath(source), path);
		Assert.StartsWith("evercold-", Path.GetFileName(path));
		Assert.Equal(
			"game/ffxiv_dx11.exe", File.ReadAllText(Path.Combine(path, "game", "ffxiv_dx11.exe")));
		Assert.True(File.Exists(Path.Combine(path, ZipCache.MarkerFileName)));
		Assert.False(Directory.Exists(path + ".partial"));
		Assert.Equal(CacheState.Ready, cache.GetState(source));
		Assert.Equal(1, reports[^1].Fraction);
		Assert.True(cache.GetSize(source) > 0);
	}

	[Fact]
	public async Task StripsTheFolderOfARepackedZip()
	{
		var source = Open(
			temp.CreateBenchmarkZip("shb.zip", "ffxiv-shadowbringers-bench.exe", "bench/"));

		var path = await cache.ExtractAsync(
			source, cancellationToken: TestContext.Current.CancellationToken);

		Assert.True(File.Exists(Path.Combine(path, "ffxiv-shadowbringers-bench.exe")));
		Assert.False(Directory.Exists(Path.Combine(path, "bench")));
	}

	[Fact]
	public async Task ADifferentZipVersionGetsItsOwnCache()
	{
		var zip = temp.CreateBenchmarkZip("dt.zip", "ffxiv-dawntrail-bench.exe");
		var first = Open(zip);
		var firstPath = await cache.ExtractAsync(
			first, cancellationToken: TestContext.Current.CancellationToken);

		temp.CreateBenchmarkZip("dt.zip", "ffxiv-dawntrail-bench.exe", "", "extra.txt");
		var second = Open(zip);

		Assert.NotEqual(first.CacheKey, second.CacheKey);
		Assert.NotEqual(firstPath, cache.GetPath(second));
		Assert.Equal(CacheState.Missing, cache.GetState(second));

		var secondPath = await cache.ExtractAsync(
			second, cancellationToken: TestContext.Current.CancellationToken);

		Assert.Equal(CacheState.Ready, cache.GetState(first));
		Assert.Equal(CacheState.Ready, cache.GetState(second));
		Assert.True(Directory.Exists(firstPath));
		Assert.True(Directory.Exists(secondPath));
	}

	[Fact]
	public async Task ReextractingTheSameZipReplacesTheCopy()
	{
		var source = Open(temp.CreateBenchmarkZip("dt.zip", "ffxiv-dawntrail-bench.exe"));
		var path = await cache.ExtractAsync(
			source, cancellationToken: TestContext.Current.CancellationToken);
		File.WriteAllText(Path.Combine(path, "leftover.txt"), "");

		await cache.ExtractAsync(
			source, cancellationToken: TestContext.Current.CancellationToken);

		Assert.False(File.Exists(Path.Combine(path, "leftover.txt")));
		Assert.Equal(CacheState.Ready, cache.GetState(source));
	}

	[Fact]
	public async Task RemoveDeletesTheExtractedCopy()
	{
		var source = Open(temp.CreateBenchmarkZip("ew.zip", "ffxiv-endwalker-bench.exe"));
		var path = await cache.ExtractAsync(
			source, cancellationToken: TestContext.Current.CancellationToken);

		cache.Remove(source);

		Assert.False(Directory.Exists(path));
		Assert.Equal(CacheState.Missing, cache.GetState(source));
		Assert.True(File.Exists(source.Path));
	}

	[Theory]
	[InlineData("../evil.txt")]
	[InlineData("game/../../evil.txt")]
	public async Task RejectsEntriesEscapingTheFolder(string entryName)
	{
		var source = Open(temp.CreateBenchmarkZip(
			"slip.zip", "ffxiv-evercold-bench.exe", "", entryName));

		await Assert.ThrowsAsync<InvalidDataException>(() => cache.ExtractAsync(
			source, cancellationToken: TestContext.Current.CancellationToken));

		Assert.False(File.Exists(temp.Combine("evil.txt")));
		Assert.False(File.Exists(temp.Combine("cache", "evil.txt")));
		Assert.Empty(Directory.EnumerateFileSystemEntries(cache.Root));
	}

	[Fact]
	public void RejectsAbsoluteEntryNames()
	{
		var root = Path.GetFullPath(temp.Path) + Path.DirectorySeparatorChar;

		Assert.Throws<InvalidDataException>(() => ZipCache.ResolveInside(root, "/etc/passwd"));
		Assert.Equal(
			Path.Combine(root, "game", "a.dat"), ZipCache.ResolveInside(root, "game/a.dat"));
	}

	[Fact]
	public async Task CancellingLeavesNothingBehind()
	{
		var source = Open(temp.CreateBenchmarkZip("ew.zip", "ffxiv-endwalker-bench.exe"));
		using var cancellation = new CancellationTokenSource();
		await cancellation.CancelAsync();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(
			() => cache.ExtractAsync(source, cancellationToken: cancellation.Token));

		Assert.Equal(CacheState.Missing, cache.GetState(source));
		Assert.False(Directory.Exists(cache.GetPath(source) + ".partial"));
	}

	[Fact]
	public async Task CancellingBeforeStartingKeepsThePreviousCopy()
	{
		var source = Open(temp.CreateBenchmarkZip("ew.zip", "ffxiv-endwalker-bench.exe"));
		var path = await cache.ExtractAsync(
			source, cancellationToken: TestContext.Current.CancellationToken);

		using var cancellation = new CancellationTokenSource();
		await cancellation.CancelAsync();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(
			() => cache.ExtractAsync(source, cancellationToken: cancellation.Token));

		Assert.Equal(CacheState.Ready, cache.GetState(source));
		Assert.True(File.Exists(Path.Combine(path, "game", "ffxiv_dx11.exe")));
	}

	[Fact]
	public async Task GetStateRequiresTheGameExecutable()
	{
		var source = Open(temp.CreateBenchmarkZip("ew.zip", "ffxiv-endwalker-bench.exe"));
		var path = await cache.ExtractAsync(
			source, cancellationToken: TestContext.Current.CancellationToken);

		File.Delete(Path.Combine(path, "game", "ffxiv_dx11.exe"));

		Assert.Equal(CacheState.Missing, cache.GetState(source));
	}

	[Fact]
	public void FoldersAreUsedInPlace()
	{
		var root = Directory.CreateDirectory(temp.Combine("bench")).FullName;
		Directory.CreateDirectory(Path.Combine(root, "game"));
		File.WriteAllText(Path.Combine(root, "ffxiv-evercold-bench.exe"), "");
		File.WriteAllText(Path.Combine(root, "game", "ffxiv_dx11.exe"), "");
		var source = Open(root);

		Assert.Equal(root, cache.GetPath(source));
		Assert.Equal(CacheState.Ready, cache.GetState(source));
	}

	private static BenchmarkSource Open(string path)
	{
		var source = BenchmarkSource.TryOpen(path);
		Assert.NotNull(source);
		return source;
	}

	/// <summary>Reports on the calling thread, unlike <see cref="Progress{T}"/>.</summary>
	private sealed class SynchronousProgress(Action<ExtractionProgress> report)
		: IProgress<ExtractionProgress>
	{
		public void Report(ExtractionProgress value)
		{
			report(value);
		}
	}
}
