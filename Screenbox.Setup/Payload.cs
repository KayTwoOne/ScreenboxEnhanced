using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Linq;

namespace Screenbox.Setup;

/// <summary>What this file carries: the package, the packages it needs and the public certificate.</summary>
internal sealed class Payload
{
    public const string PackageResource = "package.msix";
    public const string DependencyPrefix = "dependency/";

    public string Name { get; }
    public string Publisher { get; }
    public Version Version { get; }
    public string DisplayName { get; }
    public string AppId { get; }
    public int MinimumBuild { get; }
    public IReadOnlyList<string> Requires { get; }
    public X509Certificate2 Certificate { get; }

    public Payload(XDocument manifest, X509Certificate2 certificate)
    {
        XElement root = manifest.Root!;
        XNamespace ns = root.Name.Namespace;
        XElement identity = Child(root, ns + "Identity");
        XElement needs = Child(root, ns + "Dependencies");
        Name = Value(identity, "Name");
        Publisher = Value(identity, "Publisher");
        Version = Version.Parse(Value(identity, "Version"));
        DisplayName = Child(Child(root, ns + "Properties"), ns + "DisplayName").Value;
        AppId = Value(Child(Child(root, ns + "Applications"), ns + "Application"), "Id");
        MinimumBuild = needs.Elements(ns + "TargetDeviceFamily").Min(e => Version.Parse(Value(e, "MinVersion")).Build);
        Requires = needs.Elements(ns + "PackageDependency").Select(e => Value(e, "Name")).ToList();
        Certificate = certificate;
    }

    public static Payload Read()
    {
        using Stream certificate = Open("publisher.cer");
        var bytes = new MemoryStream();
        certificate.CopyTo(bytes);
        return new Payload(ReadManifest(PackageResource), new X509Certificate2(bytes.ToArray()));
    }

    public static XDocument ReadManifest(string resource)
    {
        using var zip = new ZipArchive(Open(resource), ZipArchiveMode.Read);
        using Stream manifest = (zip.GetEntry("AppxManifest.xml") ?? throw new InvalidDataException()).Open();
        return XDocument.Load(manifest);
    }

    public static IEnumerable<string> Dependencies() =>
        Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.StartsWith(DependencyPrefix, StringComparison.Ordinal));

    public static Stream Open(string resource) =>
        Assembly.GetExecutingAssembly().GetManifestResourceStream(resource) ?? throw new InvalidDataException(resource);

    private static XElement Child(XElement parent, XName name) => parent.Element(name) ?? throw new InvalidDataException(name.LocalName);

    private static string Value(XElement element, string name) => element.Attribute(name)?.Value ?? throw new InvalidDataException(name);
}
