using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class ShelfPagingTests
{
    [Test]
    // Tiles 296 apart with room for 3.4 of them: three go by at a time.
    [Arguments(0, 1000, true, 888)]
    [Arguments(888, 1000, true, 1776)]
    [Arguments(888, 1000, false, 0)]
    // From the far end, which is rarely on a tile's edge. The seventh tile was cut, so it ends the next view.
    [Arguments(2042, 1000, false, 1184)]
    // Dragged half a tile along: the tile cut at the end comes to the start.
    [Arguments(148, 1000, true, 888)]
    [Arguments(148, 1000, false, 0)]
    // A window narrower than a tile still moves by one.
    [Arguments(0, 200, true, 296)]
    [Arguments(296, 200, false, 0)]
    // A fraction off a tile's edge, from layout rounding, counts as on it.
    [Arguments(887.6, 1000, true, 1776)]
    [Arguments(888.4, 1000, false, 0)]
    public async Task GetTarget_MovesByTheWholeTilesInView(double offset, double room, bool isForward, double expected)
    {
        await Assert.That(ShelfPaging.GetTarget(offset, 296, room, isForward)).IsEqualTo(expected);
    }

    [Test]
    public async Task GetTarget_StaysPutBeforeTheTilesHaveASize()
    {
        await Assert.That(ShelfPaging.GetTarget(40, 0, 1000, true)).IsEqualTo(40);
    }
}
