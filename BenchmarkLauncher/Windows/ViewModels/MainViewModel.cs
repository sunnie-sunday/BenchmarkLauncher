// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Collections.ObjectModel;
using System.Globalization;
using BenchmarkLauncher.Benchmarks;
using BenchmarkLauncher.Common;
using BenchmarkLauncher.Results;
using BenchmarkLauncher.Settings;
using BenchmarkLauncher.Wine;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BenchmarkLauncher.Windows.ViewModels;

/// <summary>A past run, formatted for the results list.</summary>
internal sealed record HistoryEntry(string When, string Settings, string Score);

/// <summary>
/// The main window's state and actions: the benchmark list, the settings, and the launch
/// sequence (license agreement, extraction, Wine, run, score).
/// </summary>
internal sealed partial class MainViewModel : ObservableObject
{
	private static readonly HttpClient Http = CreateHttpClient();

	private readonly AppPaths paths;
	private readonly Configuration configuration;
	private readonly ZipCache cache;
	private readonly ResultHistory history;
	private CancellationTokenSource? operation;
	private Task? currentOperation;
	private TaskCompletionSource<bool>? eulaDecision;
	// The resolution last picked by the user, kept when a benchmark can't offer it
	private ScreenSize preferredResolution;
	private IReadOnlyList<ScreenSize> desktopSizes = [];
	private bool buildingResolutions;

	public MainViewModel(AppPaths paths)
	{
		this.paths = paths;
		configuration = Configuration.Load(paths.ConfigFile);
		cache = new ZipCache(paths.BenchmarksDirectory);
		history = new ResultHistory(paths.ResultsFile);

		var display = configuration.Display;
		var wine = configuration.Wine;
		SelectedPreset = Find(Presets, configuration.Preset);
		SelectedScreenMode = Find(ScreenModes, display.ScreenMode);
		preferredResolution = new ScreenSize(display.Width, display.Height);
		Resolutions = [];
		SelectedLanguage = Find(Languages, display.Language);
		SelectedWine = Find(WineVersions, wine.Wine);
		CustomWinePath = wine.CustomWinePath;
		SelectedDxvk = Find(DxvkVersions, wine.Dxvk);
		SelectedSync = Find(Syncs, wine.Sync);
		SelectedHud = Find(Huds, wine.Hud);
		GameMode = wine.GameMode;
		ExtraEnvironment = wine.ExtraEnvironment;
		Status = "";
		SelectedTitle = "No benchmark selected";
		SelectedDetail = "";
		EulaTitle = "";
		EulaText = "";
	}

	public IReadOnlyList<Labeled<GraphicsPreset?>> Presets { get; } =
	[
		.. Enum.GetValues<GraphicsPreset>()
			.Select(preset => new Labeled<GraphicsPreset?>(preset, preset.Label())),
		new(null, "Custom"),
	];

	public IReadOnlyList<Labeled<ScreenMode>> ScreenModes { get; } =
	[
		new(ScreenMode.Windowed, "Windowed"),
		new(ScreenMode.Borderless, "Borderless window"),
		new(ScreenMode.FullScreen, "Full screen"),
	];

	public IReadOnlyList<Labeled<GameLanguage>> Languages { get; } =
	[
		new(GameLanguage.English, "English"),
		new(GameLanguage.Japanese, "日本語"),
		new(GameLanguage.German, "Deutsch"),
		new(GameLanguage.French, "Français"),
	];

	public IReadOnlyList<Labeled<WineVersion>> WineVersions { get; } =
	[
		new(WineVersion.Stable, "Stable: Wine 10.8 (recommended)"),
		new(WineVersion.Beta, "Beta: Wine 10.8 with lsteamclient"),
		new(WineVersion.Legacy, "Legacy: Wine 8.5"),
		new(WineVersion.System, "System Wine"),
		new(WineVersion.Custom, "Custom folder"),
	];

	public IReadOnlyList<Labeled<DxvkVersion>> DxvkVersions { get; } =
	[
		new(DxvkVersion.Stable, "Stable: DXVK 2.6.1 (Mesa 24, Nvidia 535)"),
		new(DxvkVersion.Beta, "Beta: DXVK 2.7 (Mesa 25, Nvidia 550)"),
		new(DxvkVersion.Legacy, "Legacy: DXVK 1.10.3 (Mesa 22, Nvidia 470)"),
		new(DxvkVersion.Disabled, "Disabled: WineD3D (slow)"),
	];

	public IReadOnlyList<Labeled<WineSync>> Syncs { get; } =
	[
		new(WineSync.FSync, "FSync (Linux 5.16+, recommended)"),
		new(WineSync.ESync, "ESync"),
	];

	public IReadOnlyList<Labeled<DxvkHud>> Huds { get; } =
	[
		new(DxvkHud.None, "Off"),
		new(DxvkHud.Fps, "Frame rate"),
		new(DxvkHud.Full, "Everything"),
	];

	public ObservableCollection<BenchmarkItemViewModel> Benchmarks { get; } = [];

	public ObservableCollection<GraphicsGroupViewModel> GraphicsGroups { get; } = [];

	public ObservableCollection<HistoryEntry> History { get; } = [];

	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(LaunchCommand))]
	[NotifyCanExecuteChangedFor(nameof(CharacterCreatorCommand))]
	[NotifyCanExecuteChangedFor(nameof(RemoveCopyCommand))]
	[NotifyCanExecuteChangedFor(nameof(ExtractCopyCommand))]
	public partial BenchmarkItemViewModel? SelectedBenchmark { get; set; }

	[ObservableProperty]
	public partial string SelectedTitle { get; set; }

	[ObservableProperty]
	public partial string SelectedDetail { get; set; }

	[ObservableProperty]
	public partial Labeled<GraphicsPreset?> SelectedPreset { get; set; }

	[ObservableProperty]
	public partial Labeled<ScreenMode> SelectedScreenMode { get; set; }

	/// <summary>The resolutions offered for the selected benchmark and the monitor.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<ResolutionChoice> Resolutions { get; set; }

	/// <summary>
	/// The list's selection, run as is. The user's choice is also kept in
	/// <see cref="preferredResolution"/>, for the benchmarks that can't offer it.
	/// </summary>
	[ObservableProperty]
	public partial ResolutionChoice? SelectedResolution { get; set; }

	[ObservableProperty]
	public partial Labeled<GameLanguage> SelectedLanguage { get; set; }

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsCustomWine))]
	public partial Labeled<WineVersion> SelectedWine { get; set; }

	[ObservableProperty]
	public partial string CustomWinePath { get; set; }

	[ObservableProperty]
	public partial Labeled<DxvkVersion> SelectedDxvk { get; set; }

	[ObservableProperty]
	public partial Labeled<WineSync> SelectedSync { get; set; }

	[ObservableProperty]
	public partial Labeled<DxvkHud> SelectedHud { get; set; }

	[ObservableProperty]
	public partial bool GameMode { get; set; }

	[ObservableProperty]
	public partial string ExtraEnvironment { get; set; }

	public bool IsCustomWine => SelectedWine.Value == WineVersion.Custom;

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsIdle))]
	[NotifyCanExecuteChangedFor(nameof(LaunchCommand))]
	[NotifyCanExecuteChangedFor(nameof(CharacterCreatorCommand))]
	[NotifyCanExecuteChangedFor(nameof(RemoveCopyCommand))]
	[NotifyCanExecuteChangedFor(nameof(ExtractCopyCommand))]
	[NotifyCanExecuteChangedFor(nameof(RescanCommand))]
	[NotifyCanExecuteChangedFor(nameof(ResetPrefixCommand))]
	[NotifyCanExecuteChangedFor(nameof(CancelCommand))]
	public partial bool IsBusy { get; set; }

	public bool IsIdle => !IsBusy;

	[ObservableProperty]
	public partial string Status { get; set; }

	[ObservableProperty]
	public partial bool IsProgressVisible { get; set; }

	[ObservableProperty]
	public partial bool IsProgressIndeterminate { get; set; }

	[ObservableProperty]
	public partial double ProgressValue { get; set; }

	[ObservableProperty]
	public partial bool IsEulaVisible { get; set; }

	[ObservableProperty]
	public partial string EulaTitle { get; set; }

	[ObservableProperty]
	public partial string EulaText { get; set; }

	/// <summary>Lists the benchmarks once the window is shown.</summary>
	public Task InitializeAsync()
	{
		return RunExclusiveAsync(ScanAsync);
	}

	/// <summary>
	/// Adds a folder to scan. Picking a benchmark folder itself adds the folder holding it,
	/// since benchmarks are looked for inside the scanned folders.
	/// </summary>
	public Task AddScanDirectoryAsync(string path)
	{
		var directory = BenchmarkSource.TryOpen(path) is null
			? path
			: Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path)) ?? path;
		if (!configuration.ScanDirectories.Contains(directory, StringComparer.Ordinal))
		{
			configuration.ScanDirectories.Add(directory);
			SaveConfiguration();
		}

		return RunExclusiveAsync(ScanAsync);
	}

	/// <summary>
	/// Stops what is running, waits for it to clean up (a cancelled run kills the Wine
	/// prefix), then saves the settings. Called before the window closes.
	/// </summary>
	public async Task ShutdownAsync()
	{
		eulaDecision?.TrySetResult(false);
		operation?.Cancel();
		if (currentOperation is { } task)
		{
			try
			{
				await task;
			}
			catch (Exception)
			{
				// RunExclusiveAsync reports the failure; the window still closes
			}
		}

		SaveConfiguration();
		foreach (var item in Benchmarks)
		{
			item.Dispose();
		}
	}

	[RelayCommand(CanExecute = nameof(CanLaunch))]
	private Task LaunchAsync()
	{
		return RunExclusiveAsync(token => RunBenchmarkAsync(characterCreation: false, token));
	}

	[RelayCommand(CanExecute = nameof(CanLaunch))]
	private Task CharacterCreatorAsync()
	{
		return RunExclusiveAsync(token => RunBenchmarkAsync(characterCreation: true, token));
	}

	private bool CanLaunch()
	{
		return IsIdle && SelectedBenchmark is not null;
	}

	[RelayCommand(CanExecute = nameof(IsBusy))]
	private void Cancel()
	{
		eulaDecision?.TrySetResult(false);
		operation?.Cancel();
	}

	[RelayCommand(CanExecute = nameof(IsIdle))]
	private Task RescanAsync()
	{
		return RunExclusiveAsync(ScanAsync);
	}

	[RelayCommand(CanExecute = nameof(CanRemoveCopy))]
	private Task RemoveCopyAsync()
	{
		return RunExclusiveAsync(async _ =>
		{
			var source = SelectedBenchmark!.Source;
			ShowProgress($"Removing the extracted copy of {source.Name}…");
			await Task.Run(() => cache.Remove(source));
			await ScanAsync(CancellationToken.None);
			Status = $"Removed the extracted copy of {source.Name}.";
		});
	}

	private bool CanRemoveCopy()
	{
		return IsIdle && SelectedBenchmark is { CanRemove: true };
	}

	/// <summary>
	/// Extracts the selected zip ahead of its first launch, which would otherwise do it.
	/// The license agreement is still shown on launch.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanExtractCopy))]
	private Task ExtractCopyAsync()
	{
		return RunExclusiveAsync(async token =>
		{
			var item = SelectedBenchmark!;
			await ExtractAsync(item, token);
			Status = $"Extracted {item.Source.Name}: ready to launch.";
		});
	}

	private bool CanExtractCopy()
	{
		return IsIdle && SelectedBenchmark is { CanExtract: true };
	}

	/// <summary>Deletes the Wine prefix; the next launch creates a fresh one.</summary>
	[RelayCommand(CanExecute = nameof(IsIdle))]
	private Task ResetPrefixAsync()
	{
		return RunExclusiveAsync(async _ =>
		{
			ShowProgress("Deleting the Wine prefix…");
			var prefix = paths.PrefixDirectory;
			await Task.Run(() =>
			{
				if (Directory.Exists(prefix))
				{
					Directory.Delete(prefix, recursive: true);
				}
			});
			Status = "Wine prefix deleted: the next launch creates a new one.";
		});
	}

	[RelayCommand]
	private void AcceptEula()
	{
		eulaDecision?.TrySetResult(true);
	}

	[RelayCommand]
	private void DeclineEula()
	{
		eulaDecision?.TrySetResult(false);
	}

	partial void OnSelectedBenchmarkChanged(BenchmarkItemViewModel? value)
	{
		SelectedTitle = value is null ? "No benchmark selected" : $"{value.Title} benchmark";
		SelectedDetail = value?.Detail ?? "";
		RemoveCopyCommand.NotifyCanExecuteChanged();
		ExtractCopyCommand.NotifyCanExecuteChanged();
		BuildResolutions();
		BuildGraphics();
		ShowHistory();
	}

	partial void OnSelectedResolutionChanged(ResolutionChoice? value)
	{
		// Only a pick by the user: rebuilding the list selects for itself
		if (value is not null && !buildingResolutions)
		{
			preferredResolution = value.Size;
		}
	}

	/// <summary>Evercold hides modes larger than the desktop when not full screen.</summary>
	partial void OnSelectedScreenModeChanged(Labeled<ScreenMode> value)
	{
		BuildResolutions();
	}

	/// <summary>
	/// The resolutions of the user's screens, offered until a launch detects the monitor's
	/// display modes, which include them.
	/// </summary>
	public void SetDesktopSizes(IEnumerable<ScreenSize> sizes)
	{
		desktopSizes = [.. sizes];
		BuildResolutions();
	}

	/// <summary>
	/// Lists the resolutions for the selected benchmark, selecting the user's preferred one
	/// if offered, or else the nearest in pixels, as the official launchers do.
	/// </summary>
	private void BuildResolutions()
	{
		if (SelectedBenchmark is null)
		{
			return;
		}

		var chosen = preferredResolution;
		var choices = ScreenSizes.For(
			SelectedBenchmark.Source.Profile, configuration.MonitorModes, desktopSizes,
			SelectedScreenMode.Value, configuration.MonitorDisplaySize);
		buildingResolutions = true;
		try
		{
			Resolutions = choices;
			SelectedResolution = choices.FirstOrDefault(choice => choice.Size == chosen)
				?? choices.MinBy(choice => Math.Abs(
					(choice.Size.Width * choice.Size.Height) - (chosen.Width * chosen.Height)));
		}
		finally
		{
			buildingResolutions = false;
		}
	}

	/// <summary>A preset replaces the shown values; Custom keeps them as they are.</summary>
	partial void OnSelectedPresetChanged(Labeled<GraphicsPreset?> value)
	{
		configuration.Preset = value.Value;
		if (value.Value is not { } preset || SelectedBenchmark is null)
		{
			RememberGraphics();
			return;
		}

		var values = GraphicsCatalog.For(SelectedBenchmark.Source.Profile).Preset(preset);
		foreach (var setting in AllSettings())
		{
			setting.Apply(values[setting.Setting.Key]);
		}

		RememberGraphics();
	}

	/// <summary>Editing a setting turns the preset into Custom, keeping the other values.</summary>
	private void OnGraphicsEdited(GraphicsSettingViewModel setting)
	{
		RememberGraphics();
		if (SelectedPreset.Value is not null)
		{
			SelectedPreset = Presets[^1];
		}
	}

	private void BuildGraphics()
	{
		GraphicsGroups.Clear();
		if (SelectedBenchmark is null)
		{
			return;
		}

		var graphics = GraphicsCatalog.For(SelectedBenchmark.Source.Profile);
		var values = graphics.Resolve(SelectedPreset.Value, configuration.Graphics);
		foreach (var group in graphics.Settings.GroupBy(setting => setting.Setting.Group))
		{
			GraphicsGroups.Add(new GraphicsGroupViewModel(
				group.Key,
				[
					.. group.Select(setting => new GraphicsSettingViewModel(
						setting.Setting, values[setting.Setting.Key], OnGraphicsEdited)),
				]));
		}
	}

	/// <summary>Keeps the shown values as the custom ones, shared with other benchmarks.</summary>
	private void RememberGraphics()
	{
		foreach (var setting in AllSettings())
		{
			configuration.Graphics[setting.Setting.Key] = setting.Value;
		}
	}

	private IEnumerable<GraphicsSettingViewModel> AllSettings()
	{
		return GraphicsGroups.SelectMany(group => group.Settings);
	}

	private void ShowHistory()
	{
		History.Clear();
		if (SelectedBenchmark is null)
		{
			return;
		}

		var id = SelectedBenchmark.Source.Profile.Id;
		foreach (var run in LoadHistory().Where(run => run.ProfileId == id).Reverse().Take(20))
		{
			var culture = CultureInfo.CurrentCulture;
			var mode = ScreenModes.FirstOrDefault(mode => mode.Value == run.ScreenMode)?.Label
				?? run.ScreenMode.ToString();
			History.Add(new HistoryEntry(
				run.FinishedUtc.ToLocalTime().ToString("g", culture),
				string.Create(culture,
					$"{PresetLabel(run.Preset)} · {run.Width}×{run.Height} {mode}"),
				string.Create(culture, $"{run.Score:N0} · {run.FpsAverage:F1} fps")));
		}
	}

	private static string PresetLabel(GraphicsPreset? preset)
	{
		return preset is { } value && Enum.IsDefined(value) ? value.Label() : "Custom";
	}

	private IReadOnlyList<RunResult> LoadHistory()
	{
		try
		{
			return history.Load();
		}
		catch (Exception exception) when (
			exception is InvalidDataException or IOException or UnauthorizedAccessException)
		{
			Status = exception.Message;
			return [];
		}
	}

	private async Task ScanAsync(CancellationToken cancellationToken)
	{
		ShowProgress("Looking for benchmarks…");
		// The scanner skips missing folders and paths seen twice
		List<string> directories =
			[AppPaths.UserDownloadDirectory(), .. configuration.ScanDirectories];
		var items = await Task.Run(() => BenchmarkScanner.Scan(directories, cache)
			.Select(source =>
			{
				var item = new BenchmarkItemViewModel(source);
				item.Refresh(cache);
				return item;
			})
			.ToList(), cancellationToken);

		var selected = SelectedBenchmark?.Source.Path ?? configuration.SelectedPath;
		foreach (var item in Benchmarks)
		{
			item.Dispose();
		}

		Benchmarks.Clear();
		foreach (var item in items)
		{
			Benchmarks.Add(item);
		}

		// The last one selected, or the newest benchmark
		SelectedBenchmark = Benchmarks.FirstOrDefault(item => item.Source.Path == selected)
			?? Benchmarks.LastOrDefault();
		Status = Benchmarks.Count == 0
			? "No benchmark found: put the official zips in your Downloads folder, or add the "
				+ "folder holding them."
			: "";
	}

	/// <summary>
	/// The launch sequence: license agreement, extraction if needed, Wine and DXVK, then
	/// the run and its score.
	/// </summary>
	private async Task RunBenchmarkAsync(bool characterCreation, CancellationToken token)
	{
		var item = SelectedBenchmark!;
		var source = item.Source;
		SaveConfiguration();
		if (!await ConfirmEulaAsync(source))
		{
			Status = "The license agreement was declined: nothing was run.";
			return;
		}

		if (cache.GetState(source) == CacheState.Missing)
		{
			if (source.Kind != BenchmarkSourceKind.Zip)
			{
				Status = "This copy is incomplete: remove it, then extract its zip again.";
				return;
			}

			await ExtractAsync(item, token);
		}

		var tools = new CompatibilityTools(paths, CurrentWineSettings(), Http);
		ShowProgress("Preparing Wine…");
		await tools.EnsureReadyAsync(new Progress<DownloadProgress>(ShowDownload), token);

		ShowProgress(characterCreation
			? "Character creator running…"
			: "Benchmark running: its score appears here once it ends.");
		var request = new RunRequest(
			source, cache.GetPath(source), RunDisplay(), SelectedPreset.Value,
			AllSettings().ToDictionary(setting => setting.Setting.Key, setting => setting.Value),
			characterCreation);
		var (result, adapter) = await BenchmarkRun.RunAsync(
			request, tools, history, paths.LogsDirectory, token);

		// The monitor's modes are now known: offer them from now on
		if (adapter is not null)
		{
			configuration.MonitorModes = [.. adapter.Monitors[0].Modes];
			if (adapter.Monitors[0].DisplaySize is { } displaySize)
			{
				configuration.MonitorDisplaySize = displaySize;
			}

			BuildResolutions();
			SaveConfiguration();
		}

		ShowHistory();
		Status = result is not null
			? string.Create(CultureInfo.CurrentCulture,
				$"Score {result.Score:N0}, {result.FpsAverage:F1} fps average.")
			: characterCreation
				? "Character creator closed."
				: "No score: the benchmark was closed before the end.";
	}

	/// <summary>
	/// Shows the benchmark's license agreement, as its official launcher would, unless the
	/// user already agreed to it. Waits for Agree or Decline.
	/// </summary>
	private async Task<bool> ConfirmEulaAsync(BenchmarkSource source)
	{
		if (configuration.AcceptedEulas.Contains(source.Profile.Id))
		{
			return true;
		}

		ShowProgress("Reading the license agreement…");
		var language = SelectedLanguage.Value;
		var text = await Task.Run(() => BenchmarkEula.Read(source, language));
		HideProgress();

		EulaTitle = $"{source.Profile.DisplayName} benchmark: software license agreement";
		EulaText = text ?? $"The license agreement could not be read from "
			+ $"{source.Profile.LauncherExe}. This benchmark is subject to Square Enix's "
			+ "software license agreement, shown by its official launcher.";
		// Completed by the Agree and Decline buttons, which resumes this method
		eulaDecision = new TaskCompletionSource<bool>();
		IsEulaVisible = true;
		var agreed = await eulaDecision.Task;
		IsEulaVisible = false;
		eulaDecision = null;

		if (agreed)
		{
			configuration.AcceptedEulas.Add(source.Profile.Id);
			SaveConfiguration();
		}

		return agreed;
	}

	private async Task ExtractAsync(BenchmarkItemViewModel item, CancellationToken token)
	{
		var name = item.Source.Name;
		ShowProgress($"Extracting {name}…");
		IsProgressIndeterminate = false;
		var progress = new Progress<ExtractionProgress>(update =>
		{
			ProgressValue = update.Fraction * 100;
			Status = $"Extracting {name}: {BenchmarkItemViewModel.Size(update.BytesDone)} of "
				+ $"{BenchmarkItemViewModel.Size(update.BytesTotal)}";
		});
		try
		{
			await cache.ExtractAsync(item.Source, progress, token);
		}
		finally
		{
			// Also after a cancelled or failed extraction, which removes the partial copy
			item.Refresh(cache);
			SelectedDetail = item.Detail;
		}
	}

	private void ShowDownload(DownloadProgress update)
	{
		const double MiB = 1 << 20;
		IsProgressIndeterminate = update.BytesTotal is null;
		ProgressValue = update.BytesTotal is > 0 and var total
			? 100.0 * update.BytesDone / total
			: 0;
		var culture = CultureInfo.CurrentCulture;
		var done = string.Create(culture, $"{update.BytesDone / MiB:F0} MiB");
		Status = update.BytesTotal is { } size
			? string.Create(culture, $"Downloading {update.Name}: {done} of {size / MiB:F0} MiB")
			: $"Downloading {update.Name}: {done}";
	}

	/// <summary>
	/// Runs one action at a time with the window locked, reporting any failure in the
	/// status line rather than closing the launcher.
	/// </summary>
	private async Task RunExclusiveAsync(Func<CancellationToken, Task> action)
	{
		using var cancellation = new CancellationTokenSource();
		operation = cancellation;
		IsBusy = true;
		Status = "";
		try
		{
			currentOperation = action(cancellation.Token);
			await currentOperation;
		}
		catch (OperationCanceledException)
		{
			Status = "Cancelled.";
		}
		catch (Exception exception)
		{
			// The UI's outermost handler: anything left unhandled would close the launcher
			Status = exception.Message;
		}
		finally
		{
			HideProgress();
			IsBusy = false;
			operation = null;
			currentOperation = null;
		}
	}

	private void ShowProgress(string status)
	{
		Status = status;
		IsProgressVisible = true;
		IsProgressIndeterminate = true;
	}

	private void HideProgress()
	{
		IsProgressVisible = false;
		ProgressValue = 0;
	}

	/// <summary>The display settings to save, with the user's preferred resolution.</summary>
	private LaunchOptions CurrentDisplay()
	{
		return new LaunchOptions(
			SelectedScreenMode.Value, preferredResolution.Width, preferredResolution.Height,
			SelectedLanguage.Value);
	}

	/// <summary>The display settings to run with: the resolution the list shows.</summary>
	private LaunchOptions RunDisplay()
	{
		var size = SelectedResolution?.Size ?? preferredResolution;
		return CurrentDisplay() with { Width = size.Width, Height = size.Height };
	}

	private WineSettings CurrentWineSettings()
	{
		return configuration.Wine with
		{
			Wine = SelectedWine.Value,
			CustomWinePath = CustomWinePath.Trim(),
			Dxvk = SelectedDxvk.Value,
			Sync = SelectedSync.Value,
			Hud = SelectedHud.Value,
			GameMode = GameMode,
			ExtraEnvironment = ExtraEnvironment.Trim(),
		};
	}

	private void SaveConfiguration()
	{
		configuration.Display = CurrentDisplay();
		configuration.Wine = CurrentWineSettings();
		configuration.SelectedPath = SelectedBenchmark?.Source.Path ?? configuration.SelectedPath;
		try
		{
			configuration.Save(paths.ConfigFile);
		}
		catch (Exception exception) when (
			exception is IOException or UnauthorizedAccessException)
		{
			Status = $"Settings not saved: {exception.Message}";
		}
	}

	private static Labeled<T> Find<T>(IReadOnlyList<Labeled<T>> items, T value)
	{
		return items.FirstOrDefault(item => EqualityComparer<T>.Default.Equals(item.Value, value))
			?? items[0];
	}

	private static HttpClient CreateHttpClient()
	{
		var http = new HttpClient();
		var version = typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "0";
		http.DefaultRequestHeaders.UserAgent.ParseAdd($"{AppPaths.AppName}/{version}");
		return http;
	}
}
