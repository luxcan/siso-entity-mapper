using System.Globalization;
using System.Reflection;
using SisoEntityMapper.App.Resources;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// What Help › About says about this build, as in PDF Tool. Everything but the repository is read from the assembly, so a
/// build describes itself rather than repeating a version kept in step by hand. Nothing here goes online: the releases
/// page is only ever handed to the browser.
/// </summary>
/// <param name="Name">The product name.</param>
/// <param name="Version">The version, with the commit it was built from when that is known.</param>
/// <param name="BuildDate">The day the build was made, or null when it did not record one.</param>
/// <param name="Description">One line on what the app is for.</param>
/// <param name="RepositoryUrl">Where the source and the releases live.</param>
public sealed record AboutInfo(string Name, string Version, string? BuildDate, string Description, string RepositoryUrl)
{
    private const string Repository = "https://github.com/luxcan/siso-entity-mapper";

    /// <summary>Stamped by the App project; nothing else records when a build was made.</summary>
    private const string BuildDateKey = "BuildDate";

    public static AboutInfo Current { get; } = Read(typeof(AboutInfo).Assembly);

    /// <summary>The line under the name: the version, then the build day when known.</summary>
    public string VersionAndBuild => BuildDate is null
        ? Version
        : string.Format(CultureInfo.CurrentCulture, Strings.AboutBuilt, Version, BuildDate);

    /// <summary>The newest release's page (GitHub redirects to it).</summary>
    public string ReleasesUrl => $"{RepositoryUrl}/releases/latest";

    public string IssuesUrl => $"{RepositoryUrl}/issues";

    /// <summary>The address as a person would quote it, without the scheme.</summary>
    public string RepositoryLabel =>
        new Uri(RepositoryUrl).GetComponents(UriComponents.Host | UriComponents.Path, UriFormat.Unescaped);

    private static AboutInfo Read(Assembly assembly) => new(
        assembly.GetCustomAttribute<AssemblyProductAttribute>()?.Product ?? "SISO Entity Mapper",
        DescribeVersion(assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion, assembly.GetName().Version),
        DescribeBuildDate(assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(m => m.Key == BuildDateKey)?.Value),
        assembly.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description ?? string.Empty,
        Repository);

    /// <summary>
    /// "Version 0.2.1 (8f3129b)": the SDK appends "+commit" to the informational version, and seven characters name a
    /// commit well enough to read out. Without one, just the version.
    /// </summary>
    public static string DescribeVersion(string? informationalVersion, Version? assemblyVersion)
    {
        if (string.IsNullOrWhiteSpace(informationalVersion))
        {
            return string.Format(CultureInfo.CurrentCulture, Strings.AboutVersion, assemblyVersion?.ToString(fieldCount: 3) ?? "?");
        }

        string[] parts = informationalVersion.Split('+', 2);
        return parts is [string version, { Length: > 0 } commit]
            ? string.Format(CultureInfo.CurrentCulture, Strings.AboutVersionWithCommit, version, commit[..Math.Min(7, commit.Length)])
            : string.Format(CultureInfo.CurrentCulture, Strings.AboutVersion, parts[0]);
    }

    /// <summary>The stamped build day as "18 December 2026"; nothing, or not a date, gives null rather than a guess.</summary>
    public static string? DescribeBuildDate(string? stamped) =>
        DateTime.TryParseExact(stamped, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date)
            ? date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)
            : null;
}
