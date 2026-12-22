using System.Threading.Tasks;
using Screenbox.Core.Helpers;

namespace Screenbox.Core.Tests.Helpers;

public sealed class LogoContrastTests
{
    private static readonly byte[] White = [255, 255, 255, 255];
    private static readonly byte[] Black = [0, 0, 0, 255];
    private static readonly byte[] Clear = [255, 255, 255, 0];

    [Test]
    public async Task IsReadable_ComparesTheLettersWithThePage()
    {
        await Assert.That(LogoContrast.IsReadable(White, 0x15, 0x10, 0x0D)).IsTrue();
        await Assert.That(LogoContrast.IsReadable(White, 0xF6, 0xEF, 0xE6)).IsFalse();
        await Assert.That(LogoContrast.IsReadable(Black, 0x15, 0x10, 0x0D)).IsFalse();
        await Assert.That(LogoContrast.IsReadable(Black, 0xF6, 0xEF, 0xE6)).IsTrue();
    }

    [Test]
    public async Task IsReadable_IgnoresWhatIsTransparent()
    {
        await Assert.That(LogoContrast.IsReadable([.. Black, .. Clear, .. Clear], 0, 0, 0)).IsFalse();
        await Assert.That(LogoContrast.IsReadable(Clear, 0, 0, 0)).IsFalse();
        await Assert.That(LogoContrast.IsReadable([], 0, 0, 0)).IsFalse();
    }

    [Test]
    public async Task IsReadable_AcceptsADarkLogoWithAPaleOutline()
    {
        await Assert.That(LogoContrast.IsReadable([.. Black, .. Black, .. White], 0, 0, 0)).IsTrue();
        await Assert.That(LogoContrast.IsReadable([.. Black, .. Black, .. Black, .. White], 0, 0, 0)).IsFalse();
    }
}
