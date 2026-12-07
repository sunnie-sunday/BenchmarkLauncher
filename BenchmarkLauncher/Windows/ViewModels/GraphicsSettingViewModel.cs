// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using BenchmarkLauncher.Settings;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BenchmarkLauncher.Windows.ViewModels;

/// <summary>Graphics settings shown under one heading.</summary>
internal sealed record GraphicsGroupViewModel(
	string Name,
	IReadOnlyList<GraphicsSettingViewModel> Settings);

/// <summary>
/// One graphics setting: a list of options, or a number edited with a slider. Every way of
/// editing it goes through <see cref="Value"/>, which reports the change.
/// </summary>
internal sealed class GraphicsSettingViewModel : ObservableObject
{
	private readonly Action<GraphicsSettingViewModel> edited;
	private int value;

	public GraphicsSettingViewModel(
		GraphicsSetting setting, int value, Action<GraphicsSettingViewModel> edited)
	{
		Setting = setting;
		this.value = value;
		this.edited = edited;
	}

	public GraphicsSetting Setting { get; }

	public string Label => Setting.Label;

	public IReadOnlyList<SettingOption> Options => Setting.Options;

	public bool IsRange => Setting.IsRange;

	public bool IsChoice => !Setting.IsRange;

	public int Value
	{
		get => value;
		set => Set(value, notify: true);
	}

	/// <summary>The selected option, for a list.</summary>
	public SettingOption? SelectedOption
	{
		get => Options.FirstOrDefault(option => option.Value == value);
		set
		{
			if (value is not null)
			{
				Value = value.Value;
			}
		}
	}

	/// <summary>The value as a slider position, rounded to a whole number.</summary>
	public double RangeValue
	{
		get => value;
		set => Value = (int)Math.Round(value);
	}

	/// <summary>Changes the value without reporting it as an edit, for applying a preset.</summary>
	public void Apply(int newValue)
	{
		Set(newValue, notify: false);
	}

	private void Set(int newValue, bool notify)
	{
		if (!SetProperty(ref value, newValue, nameof(Value)))
		{
			return;
		}

		OnPropertyChanged(nameof(SelectedOption));
		OnPropertyChanged(nameof(RangeValue));
		if (notify)
		{
			edited(this);
		}
	}
}
