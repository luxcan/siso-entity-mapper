using System.IO;
using SisoEntityMapper.App.Resources;

namespace SisoEntityMapper.App.Services;

/// <summary>
/// The SISO-REF-010 XML that new workbooks import and that names Kind, Domain and Country for older workbooks. The release
/// is one exe, so the app reads the copy inside it (<see cref="Embedded"/>); nothing beside the exe overrides it, so an old
/// Data folder left from a zip release cannot hide a newer list. A newer list goes into a workbook through File › Import
/// From SISO-REF-010 XML. Tests read a file (<see cref="FromFile"/>).
/// </summary>
public sealed class BundledSisoList
{
    /// <summary>The embedded copy's resource name (set in the App project).</summary>
    public const string ResourceName = "SISO-REF-010.xml";

    private readonly Func<bool> _exists;
    private readonly Func<Stream?> _open;

    private BundledSisoList(string where, string fileName, Func<bool> exists, Func<Stream?> open)
    {
        Where = where;
        FileName = fileName;
        _exists = exists;
        _open = open;
    }

    /// <summary>Where it is read from, for messages: a path, or "inside SisoEntityMapper.exe".</summary>
    public string Where { get; }

    /// <summary>The file's name, which the importers report as the source.</summary>
    public string FileName { get; }

    public bool Exists => _exists();

    public static BundledSisoList FromFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return new BundledSisoList(path, Path.GetFileName(path), () => File.Exists(path), () => File.OpenRead(path));
    }

    public static BundledSisoList Embedded() => new(
        Strings.BundledSisoInsideApp,
        ResourceName,
        () => typeof(BundledSisoList).Assembly.GetManifestResourceInfo(ResourceName) is not null,
        () => typeof(BundledSisoList).Assembly.GetManifestResourceStream(ResourceName));

    /// <summary>Opens it for reading.</summary>
    /// <exception cref="FileNotFoundException">It is not there (a missing file, or a build without the embedded copy).</exception>
    public Stream Open() => _open() ?? throw new FileNotFoundException(string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.BundledSisoMissing, Where));
}
