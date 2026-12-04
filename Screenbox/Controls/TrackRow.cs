using CommunityToolkit.Mvvm.ComponentModel;

namespace Screenbox.Controls;

/// <summary>
/// One row of the audio or subtitle menu. Rows are equal when their names are, so rebuilding the list keeps the rows
/// that stay and the selection with them. Partial, so AOT builds can show it.
/// </summary>
public sealed partial class TrackRow : ObservableObject
{
    public TrackRow(string label) => Label = label;

    /// <summary>The track's name.</summary>
    public string Label { get; }

    /// <summary>"Default for" the show, on the row the show's default chose, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string? Note { get; set; }

    public bool HasNote => Note is not null;

    public override bool Equals(object? obj) => obj is TrackRow other && other.Label == Label;

    public override int GetHashCode() => Label.GetHashCode();

    // Narrator reads a row by this.
    public override string ToString() => Note is null ? Label : $"{Label}, {Note}";
}
