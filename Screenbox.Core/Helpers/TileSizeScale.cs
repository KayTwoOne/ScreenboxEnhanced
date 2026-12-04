using System;
using Screenbox.Core.Enums;

namespace Screenbox.Core.Helpers;

/// <summary>Scales the library tile sizes for the Tile size setting. Medium keeps the original sizes.</summary>
public static class TileSizeScale
{
    /// <summary>How much a tile grows or shrinks at each size.</summary>
    public static double Factor(TileSizeOption size) => size switch
    {
        TileSizeOption.Small => 0.85,
        TileSizeOption.Large => 1.25,
        _ => 1,
    };

    /// <summary>Scales one of the Medium item sizes, rounded to a whole pixel so tiles stay sharp.</summary>
    public static double Scale(double mediumSize, TileSizeOption size) => Math.Round(mediumSize * Factor(size));
}
