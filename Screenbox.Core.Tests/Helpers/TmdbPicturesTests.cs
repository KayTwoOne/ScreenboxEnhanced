using System.Threading.Tasks;
using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public class TmdbPicturesTests
{
    private const string Base = "https://image.tmdb.org/t/p/";

    [Test]
    [Arguments(380, "w500")]
    [Arguments(500, "w500")]
    [Arguments(570, "w780")]
    [Arguments(1260.4, "w1280")]
    [Arguments(1506, "w1920")]
    [Arguments(1921, "original")]
    public async Task Fit_TakesTheSmallestSharpSize(double width, string size) =>
        await Assert.That(TmdbPictures.Fit(Base + "original/a.png", width)).IsEqualTo($"{Base}{size}/a.png");

    [Test]
    [Arguments(Base + "w185/a.jpg")]
    [Arguments("https://s4.anilist.co/original/a.jpg")]
    public async Task Fit_LeavesOtherAddressesAlone(string url) =>
        await Assert.That(TmdbPictures.Fit(url, 380)).IsEqualTo(url);
}
