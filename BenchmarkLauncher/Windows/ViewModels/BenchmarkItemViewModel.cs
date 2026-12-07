// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Globalization;
using BenchmarkLauncher.Benchmarks;
using BenchmarkLauncher.Results;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BenchmarkLauncher.Windows.ViewModels;

/// <summary>A benchmark in the list: where it comes from, its copy and its last score.</summary>
internal sealed partial class BenchmarkItemViewModel : ObservableObject
{
	public BenchmarkItemViewModel(BenchmarkSource source)
	{
		Source = source;
		Detail = "";
		LastScore = "";
	}

	public BenchmarkSource Source { get; }

	public string Title => Source.Profile.DisplayName;

	[ObservableProperty]
	public partial string Detail { get; set; }

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasLastScore))]
	public partial string LastScore { get; set; }

	public bool HasLastScore => LastScore.Length > 0;

	/// <summary>Whether there is an extracted copy (complete or not) that can be removed.</summary>
	[ObservableProperty]
	public partial bool HasCopy { get; set; }

	/// <summary>
	/// Reads the copy's state and size, which touches the disk: safe to call off the UI
	/// thread before the item is shown.
	/// </summary>
	public void Refresh(ZipCache cache, IReadOnlyList<RunResult> runs)
	{
		var ready = cache.GetState(Source) == CacheState.Ready;
		var size = Source.Kind == BenchmarkSourceKind.Folder ? 0 : cache.GetSize(Source);
		HasCopy = size > 0;
		Detail = Source.Kind switch
		{
			BenchmarkSourceKind.Folder => $"{Source.Name} · folder",
			BenchmarkSourceKind.Extracted => $"{Source.Name} · zip not found, copy of {Size(size)}",
			_ when ready => $"{Source.Name}.zip · extracted, {Size(size)}",
			_ when HasCopy => $"{Source.Name}.zip · incomplete copy",
			_ => $"{Source.Name}.zip · not extracted yet",
		};

		var last = runs.LastOrDefault(run => run.ProfileId == Source.Profile.Id);
		LastScore = last is null
			? ""
			: string.Create(CultureInfo.CurrentCulture, $"Last score {last.Score:N0}");
	}

	internal static string Size(long bytes)
	{
		return string.Create(CultureInfo.CurrentCulture, $"{bytes / 1e9:F1} GB");
	}
}
