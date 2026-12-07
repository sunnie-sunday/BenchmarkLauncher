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

		Assert.Equal(Path.Combine(cache.Root, "ffxiv-evercold-bench"), path);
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
			temp.CreateBenchmarkZip("sb.zip", "ffxiv-stormblood-bench.exe", "bench/"));

		var path = await cache.ExtractAsync(
			source, cancellationToken: TestContext.Current.CancellationToken);

		Assert.True(File.Exists(Path.Combine(path, "ffxiv-stormblood-bench.exe")));
		Assert.False(Directory.Exists(Path.Combine(path, "bench")));
	}

	[Fact]
	public async Task AChangedZipMakesTheCopyStaleUntilExtractedAgain()
	{
		var zip = temp.CreateBenchmarkZip("dt.zip", "ffxiv-dawntrail-bench.exe");
		var path = await cache.ExtractAsync(
			Open(zip), cancellationToken: TestContext.Current.CancellationToken);
		File.WriteAllText(Path.Combine(path, "leftover.txt"), "");

		File.SetLastWriteTimeUtc(zip, DateTime.UtcNow.AddDays(1));
		var changed = Open(zip);
		Assert.Equal(CacheState.Stale, cache.GetState(changed));

		await cache.ExtractAsync(changed, cancellationToken: TestContext.Current.CancellationToken);
		Assert.Equal(CacheState.Ready, cache.GetState(changed));
		Assert.False(File.Exists(Path.Combine(path, "leftover.txt")));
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
		var source = Open(temp.CreateBenchmarkZip("hw.zip", "ffxiv-heavensward-bench.exe"));
		using var cancellation = new CancellationTokenSource();
		await cancellation.CancelAsync();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(
			() => cache.ExtractAsync(source, cancellationToken: cancellation.Token));

		Assert.Equal(CacheState.Missing, cache.GetState(source));
		Assert.False(Directory.Exists(cache.GetPath(source) + ".partial"));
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
