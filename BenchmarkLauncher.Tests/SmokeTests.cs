// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

namespace BenchmarkLauncher.Tests;

public class SmokeTests
{
	[Fact]
	public void LauncherAssemblyLoads()
	{
		Assert.Equal("BenchmarkLauncher", typeof(App).Assembly.GetName().Name);
	}
}
