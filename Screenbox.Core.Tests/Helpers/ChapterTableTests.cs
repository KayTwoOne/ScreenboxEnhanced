using Screenbox.Core.Helpers;
using Chapter = Screenbox.Core.Helpers.ChapterTable.Chapter;

namespace Screenbox.Core.Tests.Helpers;

public sealed class ChapterTableTests
{
    [Test]
    public async Task Normalise_TheReportedFile_KeepsOnlyTheFirstChapter_EndingAtTheLength()
    {
        // The table that crashed the app: an 8,700.6 s film with chapters at 0, 10,000, 44,000 and 78,000 s. LibVLC
        // gives each chapter the next start minus its start, and the last the length minus its start.
        const long length = 8_700_600;
        Chapter[] raw =
        [
            new(0, 0, 10_000_000, "Scene 1"),
            new(1, 10_000_000, 34_000_000, "Scene 2"),
            new(2, 44_000_000, 34_000_000, "Scene 3"),
            new(3, 78_000_000, length - 78_000_000, "Scene 4"),
        ];

        List<Chapter> kept = ChapterTable.Normalise(raw, length);

        await Assert.That(kept.Count).IsEqualTo(1);
        await Assert.That(kept[0]).IsEqualTo(new Chapter(0, 0, length, "Scene 1"));
    }

    [Test]
    public async Task Normalise_UnknownLength_SortsAndDropsOnlyWhatHasNoLength()
    {
        Chapter[] raw = [new(0, 5_000, 1_000, "B"), new(1, 0, 5_000, "A"), new(2, 9_000, -4_000, "C")];

        List<Chapter> kept = ChapterTable.Normalise(raw, -1);

        await Assert.That(string.Join(",", kept.Select(c => c.Title))).IsEqualTo("A,B");
    }

    /// <summary>
    /// Random tables of every shape a file could hold, with the properties the chapter bar relies on checked on each.
    /// Seeded, so a failure repeats exactly.
    /// </summary>
    [Test]
    public async Task Normalise_AnyTable_GivesSortedNonOverlappingChaptersInsideTheLength()
    {
        Random random = new(20261124);
        int tablesWithChapters = 0;
        for (int run = 0; run < 20_000; run++)
        {
            long length = random.Next(4) switch { 0 => -1, 1 => 0, _ => random.Next(1, 10_000_000) };
            long span = Math.Max(length, 10_000);
            Chapter[] raw = Enumerable.Range(0, random.Next(0, 12))
                .Select(i => new Chapter(i, random.NextInt64(-span, span * 3), random.NextInt64(-span * 2, span * 2), $"#{i}"))
                .ToArray();

            List<Chapter> kept = ChapterTable.Normalise(raw, length);

            string table = $"run {run}, length {length}: " + string.Join("; ", raw.Select(c => $"{c.StartMs}+{c.DurationMs}"));
            for (int i = 0; i < kept.Count; i++)
            {
                Chapter c = kept[i];
                if (c.StartMs < 0 || c.DurationMs <= 0) throw new Exception($"Bad chapter {c} in {table}");
                if (length > 0 && c.StartMs + c.DurationMs > length) throw new Exception($"Ends past the length: {c} in {table}");
                if (i > 0 && kept[i - 1].StartMs + kept[i - 1].DurationMs > c.StartMs) throw new Exception($"Overlap at {i} in {table}");
                if (raw.All(r => r.Index != c.Index || r.StartMs != c.StartMs)) throw new Exception($"Not from the input: {c} in {table}");
            }

            if (kept.Count > 0) tablesWithChapters++;
        }

        // Guards the generator: the checks above mean nothing if every table came out empty.
        await Assert.That(tablesWithChapters).IsGreaterThan(5_000);
    }
}
