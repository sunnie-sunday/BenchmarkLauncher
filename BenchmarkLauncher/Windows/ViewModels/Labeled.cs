// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

namespace BenchmarkLauncher.Windows.ViewModels;

/// <summary>A value shown in a list under a readable label.</summary>
internal sealed record Labeled<T>(T Value, string Label)
{
	public override string ToString()
	{
		return Label;
	}
}
