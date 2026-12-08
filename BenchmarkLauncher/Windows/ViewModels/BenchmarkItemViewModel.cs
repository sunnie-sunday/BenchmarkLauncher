// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Globalization;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using BenchmarkLauncher.Benchmarks;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BenchmarkLauncher.Windows.ViewModels;

/// <summary>A benchmark in the list: where it comes from and its copy.</summary>
internal sealed partial class BenchmarkItemViewModel : ObservableObject, IDisposable
{
	// Twice the shown size, to stay sharp on high-density screens
	private const int IconWidth = 96;

	// Adwaita's archive icon, for a benchmark not extracted yet (see THIRD-PARTY-NOTICES.md)
	private static readonly Lazy<Bitmap> ArchiveIcon = new(() =>
	{
		using var stream = AssetLoader.Open(
			new Uri("avares://xiv-benchmark-launcher/Assets/package-x-generic.png"));
		return new Bitmap(stream);
	});

	// The launcher the icon was read from, to read it only when that changes
	private string? iconSource;

	public BenchmarkItemViewModel(BenchmarkSource source)
	{
		Source = source;
		Detail = "";
		Icon = ArchiveIcon.Value;
	}

	public BenchmarkSource Source { get; }

	public string Title => Source.Profile.DisplayName;

	/// <summary>The zip or folder name, then the copy's state on a second line.</summary>
	[ObservableProperty]
	public partial string Detail { get; set; }

	/// <summary>
	/// The official launcher's icon once the benchmark is extracted, else an archive icon.
	/// </summary>
	[ObservableProperty]
	public partial Bitmap Icon { get; set; }

	/// <summary>Whether there is an extracted copy, complete or not.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanRemove))]
	public partial bool HasCopy { get; set; }

	/// <summary>
	/// Whether the zip can be extracted: it has no ready copy. Extracting replaces an
	/// incomplete one.
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanRemove))]
	public partial bool CanExtract { get; set; }

	/// <summary>Whether there is a copy to remove; an incomplete one is extracted again.</summary>
	public bool CanRemove => HasCopy && !CanExtract;

	/// <summary>
	/// Reads the copy's state and size, which touches the disk: safe to call off the UI
	/// thread before the item is shown.
	/// </summary>
	public void Refresh(ZipCache cache)
	{
		var ready = cache.GetState(Source) == CacheState.Ready;
		var size = Source.Kind == BenchmarkSourceKind.Folder ? 0 : cache.GetSize(Source);
		HasCopy = size > 0;
		CanExtract = Source.Kind == BenchmarkSourceKind.Zip && !ready;
		Detail = Source.Kind switch
		{
			BenchmarkSourceKind.Folder => $"{Source.Name}\nfolder",
			BenchmarkSourceKind.Extracted => $"{Source.Name}\nzip not found, copy of {Size(size)}",
			_ when ready => $"{Source.Name}.zip\nextracted, {Size(size)}",
			_ when HasCopy => $"{Source.Name}.zip\nincomplete copy",
			_ => $"{Source.Name}.zip\nnot extracted yet",
		};

		RefreshIcon(Source.Kind == BenchmarkSourceKind.Zip
			? ready ? cache.GetPath(Source) : null
			: Source.Path);
	}

	/// <summary>Reads the launcher's icon from the benchmark folder, if any.</summary>
	private void RefreshIcon(string? directory)
	{
		var launcher = directory is not null && Directory.Exists(directory)
			? BenchmarkSource.FindLauncher(directory, Source.Profile)
			: null;
		if (launcher == iconSource)
		{
			return;
		}

		var previous = Icon;
		iconSource = launcher;
		Icon = ReadIcon(launcher) ?? ArchiveIcon.Value;
		if (!ReferenceEquals(previous, Icon) && !ReferenceEquals(previous, ArchiveIcon.Value))
		{
			previous.Dispose();
		}
	}

	private static Bitmap? ReadIcon(string? launcher)
	{
		if (launcher is null)
		{
			return null;
		}

		try
		{
			using var stream = File.OpenRead(launcher);
			return LauncherIcon.Read(stream) is { } image
				? Bitmap.DecodeToWidth(new MemoryStream(image), IconWidth)
				: null;
		}
		catch (Exception)
		{
			// The icon is decorative: a malformed or undecodable one means the archive icon
			return null;
		}
	}

	/// <summary>Releases the launcher's icon; the shared archive icon is never disposed.</summary>
	public void Dispose()
	{
		if (!ReferenceEquals(Icon, ArchiveIcon.Value))
		{
			Icon.Dispose();
		}
	}

	internal static string Size(long bytes)
	{
		return string.Create(CultureInfo.CurrentCulture, $"{bytes / 1e9:F1} GB");
	}
}
