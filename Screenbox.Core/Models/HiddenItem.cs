namespace Screenbox.Core.Models;

/// <summary>A hidden file or folder as Settings lists it.</summary>
/// <param name="Path">The full path.</param>
/// <param name="Name">What the library called it.</param>
/// <param name="Parent">The name of the folder it is in.</param>
/// <param name="IsFile">Whether it is known to be a single video.</param>
public sealed record HiddenItem(string Path, string Name, string Parent, bool IsFile);
