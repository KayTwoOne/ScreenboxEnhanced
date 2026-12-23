using System;

namespace Screenbox.Core.Models;

/// <summary>A newer version that this app can download and install by itself.</summary>
/// <param name="Version">The version, without the revision.</param>
/// <param name="FileName">The package's file name, which is this app's own name with the version and the architecture.</param>
/// <param name="Address">Where the package is.</param>
/// <param name="Size">The package's size in bytes, as GitHub lists it.</param>
/// <param name="Sha256">What the file's SHA-256 must be, in hexadecimal.</param>
public sealed record UpdatePackage(Version Version, string FileName, Uri Address, long Size, string Sha256);
