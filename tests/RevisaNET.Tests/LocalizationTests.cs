// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using System.Text.RegularExpressions;
using RevisaNET.Localization;
using RevisaNET.Models;
using RevisaNET.Services;
using Spectre.Console;

namespace RevisaNET.Tests;

public sealed class LocalizationTests
{
    [Fact]
    public void CatalogsHaveIdenticalKeysAndFormattingArguments()
    {
        Assert.True(I18n.Spanish.Count > 150);
        Assert.Equal(I18n.Spanish.Keys.Order(), I18n.English.Keys.Order());
        foreach (var pair in I18n.Spanish)
        {
            var spanishArguments = Regex.Matches(pair.Value, @"\{\d+(?:[^}]*)\}").Select(x => x.Value).Order();
            var englishArguments = Regex.Matches(I18n.English[pair.Key], @"\{\d+(?:[^}]*)\}").Select(x => x.Value).Order();
            Assert.Equal(spanishArguments, englishArguments);
            Assert.DoesNotContain("Ã", pair.Value);
            Assert.DoesNotContain("Ã", I18n.English[pair.Key]);
        }
    }

    [Fact]
    public void LanguageChangesImmediatelyAndAboutKeepsAuthorAndGithub()
    {
        I18n.SetLanguage("en");
        Assert.Contains("About", I18n.T("menu.about"));
        Assert.Contains("Settings", I18n.T("menu.settings"));
        Assert.Contains("Idioma / Language", I18n.T("menu.language"));
        var about = I18n.T("about.content", AppIdentity.Author, AppIdentity.GitHubUser, AppIdentity.GitHubProfile,
            AppIdentity.Version, AppIdentity.RepositoryUrl, AppIdentity.LicenseName, AppIdentity.LicenseUrl);
        Assert.Contains("Francisco Reyes (franj05)", about);
        Assert.Contains("https://github.com/franj05", about);
        Assert.Contains("Author and maintainer", about);
        Assert.Contains(AppIdentity.Version, about);
        Assert.Contains(AppIdentity.RepositoryUrl, about);
        Assert.Contains(AppIdentity.LicenseUrl, about);
        I18n.SetLanguage("es");
        Assert.Contains("Acerca de", I18n.T("menu.about"));
        Assert.Contains("Ajustes", I18n.T("menu.settings"));
        Assert.Equal("RevisaNET", AppIdentity.Title);
    }

    [Fact]
    public async Task LanguageScopesAreIndependentForConcurrentOperations()
    {
        I18n.SetLanguage("es");
        var english = await Task.Run(() => { I18n.SetLanguage("en"); return I18n.T("state.connected"); });
        Assert.Equal("Connected", english);
        Assert.Equal("Conectado", I18n.T("state.connected"));
    }

    [Theory]
    [InlineData(80)]
    [InlineData(120)]
    [InlineData(160)]
    public async Task EnglishDashboardAndDemoAreFullyLocalizedWithoutAuthor(int width)
    {
        I18n.SetLanguage("en");
        var snapshot = DemoData.Create(0);
        var totals = new SessionStatistics();
        totals.Add(snapshot);
        await using var checker = new SecurityCheckerService(resolveDns: false);
        using var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
        console.Profile.Width = width;
        console.Write(new ConsoleRenderer(checker, true, true, null).Render(snapshot, totals));
        var text = output.ToString();
        Assert.Contains("DEMONSTRATION", text);
        Assert.Contains("Example", text);
        Assert.Contains("Downloaded:", text);
        Assert.Contains("Uploaded:", text);
        Assert.Contains("Connections: 4", text);
        Assert.Contains("SIMULATED", text);
        Assert.DoesNotContain("Bajada", text);
        Assert.DoesNotContain("Subida", text);
        Assert.DoesNotContain("Estadísticas", text);
        Assert.DoesNotContain("Francisco", text);
        Assert.DoesNotContain("franj05", text);
    }

    [Fact]
    public async Task EnglishSecurityAndValidationMessagesDoNotRequireNetwork()
    {
        I18n.SetLanguage("en");
        await using var checker = new SecurityCheckerService(resolveDns: false);
        Assert.Contains("Local network", checker.Get(IPAddress.Parse("10.2.3.4")).Label);
        Assert.Contains("DANGEROUS IP", checker.Get(IPAddress.Parse("193.47.62.152")).Label);
        Assert.Contains("No remote", checker.Get(null).Label);
        Assert.Contains("greater than zero", Assert.Throws<ArgumentException>(() => ApplicationOptions.Parse(["--samples", "0"])).Message);
        Assert.Contains("Unknown option", Assert.Throws<ArgumentException>(() => ApplicationOptions.Parse(["--unknown"])).Message);
        Assert.Equal("Connected (ESTABLISHED)", ConsoleRenderer.FriendlyState("ESTABLISHED"));
    }
}
