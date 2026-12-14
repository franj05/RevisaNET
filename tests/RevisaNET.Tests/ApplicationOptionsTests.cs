// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
namespace RevisaNET.Tests;

public sealed class ApplicationOptionsTests
{
    [Fact]
    public void PresentationDefaultsGroupExecutablesAndHideIdleSockets()
    {
        var defaults = ApplicationOptions.Parse([]);
        Assert.True(defaults.GroupByName);
        Assert.False(defaults.ShowIdle);
        var expanded = ApplicationOptions.Parse(["--by-pid", "--show-idle", "--all"]);
        Assert.False(expanded.GroupByName);
        Assert.True(expanded.ShowIdle);
        Assert.True(expanded.ShowAll);
    }

    [Fact]
    public void AutomationOptionsKeepSettingsAndZeroPid()
    {
        var options = ApplicationOptions.Parse(["--demo", "--all", "--no-dns", "--samples", "3", "--details", "0"]);
        Assert.True(options.Demo);
        Assert.True(options.ShowAll);
        Assert.False(options.Dns);
        Assert.Equal(3, options.Samples);
        Assert.Equal(0, options.ProcessId);
    }

    [Theory]
    [InlineData("--samples", "0")]
    [InlineData("--samples", "-2")]
    [InlineData("--samples", "x")]
    [InlineData("--details", "-1")]
    public void InvalidNumbersHaveClearValidation(string option, string value) =>
        Assert.Throws<ArgumentException>(() => ApplicationOptions.Parse([option, value]));

    [Fact]
    public void MissingValueAndIncompatibleModesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => ApplicationOptions.Parse(["--samples"]));
        Assert.Throws<ArgumentException>(() => ApplicationOptions.Parse(["--demo", "--inventory"]));
        Assert.Throws<ArgumentException>(() => ApplicationOptions.Parse(["--unknown"]));
    }

    [Fact]
    public void ConfigurationChangesDoNotLeakBetweenSessionOptions()
    {
        var settings = new ApplicationOptions(ShowAll: true, Dns: false, Samples: 5);
        var demo = settings with { Demo = true };
        var real = settings with { ProcessId = 45 };
        Assert.False(real.Demo);
        Assert.Null(demo.ProcessId);
        Assert.True(real.ShowAll);
        Assert.Equal(5, demo.Samples);
    }
}
