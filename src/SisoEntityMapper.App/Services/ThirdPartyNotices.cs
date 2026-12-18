using System.IO;
using System.Reflection;
using System.Text;

namespace SisoEntityMapper.App.Services;

/// <summary>
/// THIRD-PARTY-NOTICES.md and the licence texts it refers to, all embedded in the exe (the release is one file), read
/// back as one text for Help › About › Third-Party Notices.
/// </summary>
public static class ThirdPartyNotices
{
    /// <summary>The embedded notices file's resource name (set in the App project).</summary>
    public const string NoticesResource = "THIRD-PARTY-NOTICES.md";

    /// <summary>The licence texts' resource names start with this (set in the App project).</summary>
    public const string LicencePrefix = "Licenses/";

    /// <summary>The notices, then each licence text under its file name.</summary>
    /// <exception cref="FileNotFoundException">The build has no embedded notices.</exception>
    public static string Read()
    {
        Assembly assembly = typeof(ThirdPartyNotices).Assembly;
        var text = new StringBuilder(ReadResource(assembly, NoticesResource));
        foreach (string name in assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(LicencePrefix, StringComparison.Ordinal))
            .Order(StringComparer.OrdinalIgnoreCase))
        {
            text.AppendLine().AppendLine().Append("==== ").Append(name.Replace('\\', '/')).AppendLine(" ====").AppendLine();
            text.Append(ReadResource(assembly, name));
        }

        return text.ToString();
    }

    private static string ReadResource(Assembly assembly, string name)
    {
        using Stream stream = assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
