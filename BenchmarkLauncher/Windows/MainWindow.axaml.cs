// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using BenchmarkLauncher.Settings;
using BenchmarkLauncher.Windows.ViewModels;

namespace BenchmarkLauncher.Windows;

/// <summary>
/// The launcher's only window. Its state and actions live in <see cref="MainViewModel"/>;
/// this class only handles what needs the window itself: its lifetime and the folder picker.
/// </summary>
public partial class MainWindow : Window
{
	public MainWindow()
	{
		InitializeComponent();
	}

	private MainViewModel? ViewModel => DataContext as MainViewModel;

	private bool closing;
	private bool readyToClose;

	protected override async void OnOpened(EventArgs e)
	{
		base.OnOpened(e);
		if (ViewModel is { } viewModel)
		{
			// In physical pixels, as the game counts them; the primary screen first, for the
			// first-launch resolution filter
			viewModel.SetDesktopSizes(Screens.All
				.OrderByDescending(screen => screen == Screens.Primary)
				.Select(screen => new ScreenSize(screen.Bounds.Width, screen.Bounds.Height)));
			await viewModel.InitializeAsync();
		}
	}

	protected override async void OnClosing(WindowClosingEventArgs e)
	{
		if (readyToClose || ViewModel is null)
		{
			base.OnClosing(e);
			return;
		}

		// Keep the window open while the run is cancelled: wineserver -k must finish,
		// or the game outlives the launcher
		e.Cancel = true;
		if (closing)
		{
			return;
		}

		closing = true;
		try
		{
			await ViewModel.ShutdownAsync();
		}
		catch (Exception)
		{
			// The view model reports failures in the status line; still close
		}
		finally
		{
			readyToClose = true;
			Close();
		}
	}

	private async void OnAddFolderClick(object? sender, RoutedEventArgs e)
	{
		var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
		{
			Title = "Folder holding benchmark zips",
		});
		var path = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
		if (path is not null && ViewModel is { } viewModel)
		{
			await viewModel.AddScanDirectoryAsync(path);
		}
	}

	private void OnRemoveCopyConfirmed(object? sender, RoutedEventArgs e)
	{
		RemoveCopyButton.Flyout?.Hide();
	}

	private void OnResetPrefixConfirmed(object? sender, RoutedEventArgs e)
	{
		ResetPrefixButton.Flyout?.Hide();
	}
}
