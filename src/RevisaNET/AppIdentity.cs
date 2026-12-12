// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
namespace RevisaNET;

public static class AppIdentity
{
    public const string Author = "Francisco Reyes (franj05)";
    public const string Title = "RevisaNET";
    public const string GitHubUser = "franj05";
    public const string GitHubProfile = "https://github.com/" + GitHubUser;
    public const string RepositoryUrl = GitHubProfile + "/RevisaNET";
    public const string LicenseName = "MIT";
    public const string LicenseUrl = RepositoryUrl + "/blob/main/LICENSE";
    public static string Version => System.Reflection.CustomAttributeExtensions
        .GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(AppIdentity).Assembly)
        ?.InformationalVersion.Split('+')[0]
        ?? typeof(AppIdentity).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
}
