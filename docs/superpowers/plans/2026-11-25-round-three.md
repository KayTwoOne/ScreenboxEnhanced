# Round three Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build approved boards 19 to 22 (skip opening, show track defaults, dragging between categories, song names), the "!" warning the owner asked for, and fix the accent error.

**Architecture:** Each rule lives in a pure Core helper with TUnit tests (opening detection, track matching, show lookup, name cleaning); view models apply them; XAML only shows state. New user data goes in one durable SQLite table.

**Tech Stack:** UWP, .NET 10 Native AOT, WinUI 2.8, CommunityToolkit.Mvvm, ReswPlus, TUnit, LibVLCSharp.

**Spec:** canvas https://claude.ai/artifact/GwYHKaf8ZpjAghuLSPD34e, boards 19 to 22 (approved 2026-11-25), plus the owner's note on show defaults: match the closest default from the same parent folder or a folder titled as the show, else a very small "!" on the Audio and captions button.

## Global Constraints

- UK English, no em or en dashes, in strings, comments and commits. Commits carry no AI attribution.
- Every new string in `Screenbox/Strings/en-US/Resources.resw`, read only from the View layer.
- Any class XAML enumerates or binds as an item is `partial` (AOT).
- Durable tables use `EnsureDurableTable`; never drop user rows.
- Motion respects `UISettings.AnimationsEnabled`: off means no fade or slide.
- No new colours: Ember tokens and WinUI theme resources only.
- Builds with VS 2026 MSBuild and vswhere on PATH; tests with `dotnet run --project Screenbox.Core.Tests/Screenbox.Core.Tests.csproj`.

## Review Focus

1. A show whose seasons came from different releases: track labels differ, so the default must fall back to the same language and the closest name, and only show "!" when no track in that language exists.
2. Resuming an episode part way into its opening: the button shows only while under half way.
3. Audio picked before VLC has started the item can be overridden by VLC's own default; the choice is applied again on the first Playing state.
4. A drag dropped back on its own section, or outside the grid, changes nothing.
5. Song names with a single dash (Ada-Vale) and titles containing "Up" keep their words.

---

### Task 1: Accent error (done before this plan)

Settings no longer re-applies an unchanged accent; WinUI brushes are set last and a locked one is skipped.

### Task 2: Song names

**Files:** Modify `Screenbox.Core/Helpers/DiscordActivityBuilder.cs`, `Screenbox.Core/Services/DiscordPresenceService.cs`; Test `Screenbox.Core.Tests/Helpers/DiscordActivityBuilderTests.cs`.

**Interfaces:** `CleanTrackName(string fileName, string? titleTag = null)`; `BuildMusic(string fileName, DiscordPlayback, DiscordActivityLabels, DateTimeOffset, string? titleTag = null)`.

- Dash slug = stem with no spaces and three or more dash-joined words. Slug with a tag: the cleaned tag. Slug without: dashes to spaces, each word capitalised.
- Effects removed when bracketed, or trailing after a dash or at the end: slowed, slowed + reverb, reverb, sped up, speed up, nightcore, bass boosted, 8D audio.
- Tests: `glass-weather-northfold` + tag "Glass Weather" gives "Glass Weather"; `paper-kites-acoustic` gives "Paper Kites Acoustic"; `Ada-Vale` unchanged; `Harbour Lights (Slowed + Reverb)` and `harbour-lights-slowed-reverb` give "Harbour Lights"; `Glass Weather - Nightcore` gives "Glass Weather"; `Never Give Up` unchanged.

### Task 3: Show folders and track defaults (Core)

**Files:** Create `Screenbox.Core/Helpers/ShowFolders.cs`, `Screenbox.Core/Helpers/TrackDefaults.cs`, `Screenbox.Core/Models/ShowTrackDefaultsDto.cs`, `Screenbox.Core/Services/IShowTrackDefaultsStore.cs`, `Screenbox.Core/Services/DatabaseService.ShowTrackDefaults.cs`; Modify `DatabaseService.Schema.cs`, `ServiceHelpers.cs`, `DiscordPresenceService.cs` (use `ShowFolders.Walk`), `ISettingsService`/`SettingsService` (`PersistentAudioLanguage`, key `Player/PersistentAudioLanguage`), `.github/copilot-instructions.md`; Tests `Helpers/ShowFoldersTests.cs`, `Helpers/TrackDefaultsTests.cs`, `Database/ShowTrackDefaultsStoreTests.cs`.

**Interfaces:**
- `record TrackPreference(string Label, string Language, string LanguageTag, bool IsOff = false)`
- `record ShowTrackDefaultsDto(string ShowPath, string ShowName, TrackPreference? Audio, TrackPreference? Subtitle)`
- `IShowTrackDefaultsStore`: `ListShowTrackDefaultsAsync()`, `SaveShowTrackDefaultsAsync(ShowTrackDefaultsDto)` (a row with neither is deleted).
- `ShowFolders.Walk(string filePath, IReadOnlySet<string> libraryRoots, int maxDepth) -> (IReadOnlyList<string> Paths, bool InLibrary)`, nearest first.
- `TrackDefaults.NameKey(string folderName)`: lower case letters and digits only, after removing `[...]` and a trailing Season N, Nth Season, S1, S1-2, Part N or Cour N.
- `TrackDefaults.Find(IReadOnlyList<string> paths, string showName, IReadOnlyList<ShowTrackDefaultsDto> all)`: nearest path first, then a row whose name key equals this show's.
- `TrackDefaults.Match(IReadOnlyList<TrackInfo> tracks, TrackPreference pref) -> (int Index, TrackMatchQuality Quality)` with `Exact`, `Close`, `None`. Close = same language, best word overlap, signs, songs and forced tracks only for a preference that is one.

Table `show_track_defaults`: `show_path TEXT PRIMARY KEY NOT NULL`, `show_name`, `audio_label`, `audio_language`, `audio_tag`, `has_audio INTEGER`, `subtitle_label`, `subtitle_language`, `subtitle_tag`, `subtitle_state INTEGER` (0 none, 1 track, 2 off).

### Task 4: Track defaults (player)

**Files:** Modify `CompositeTrackPickerViewModel.cs`, `Controls/CompositeTrackPicker.xaml(.cs)`, `Controls/PlayerControls.xaml(.cs)`, `NotificationViewModel.cs`, a new `ShowDefaultChangedNotificationMessage`; strings.

- Order on each item: show default (closest), then remembered language, then the file's own. Audio is applied after parsing and again on the first Playing state.
- `TrackWarning` (string or null) drives the "!" badge, a 14 px accent circle at the button's bottom right, and a line at the top of the menu. The button's name gains the warning.
- Rows become `partial class TrackRow` (Label, DefaultNote). Middle-click toggles; right-click, Shift+F10 and the menu key open the one-item menu. Menu width 280.

### Task 5: Skip opening

**Files:** Create `Screenbox.Core/Helpers/OpeningChapter.cs`, `Screenbox.Core/ViewModels/SkipOpeningViewModel.cs`; Modify `Pages/PlayerPage.xaml(.cs)`, `ServiceHelpers.cs`, strings; Test `Helpers/OpeningChapterTests.cs`.

- `OpeningChapter.IsOpening(string? title)`: Opening, OP, OP1 to OP9, Intro, Opening credits, Opening theme, ignoring case.
- `OpeningChapter.Evaluate(IReadOnlyList<ChapterSpan>, TimeSpan position) -> (bool Visible, TimeSpan SkipTo)`; visible while `start <= position < start + duration / 2`.
- Button bottom right, 32 px from the side and 30 px above the controls; 24 px from both edges when the controls hide (150 ms move). Fade in 150 ms, out 300 ms. Narrator notification "Skip opening" on show.
- Tests: no chapters; "Chapter 1"; at 0:00; at 0:44 and 0:46 of a 1:30 opening; skip target is the next chapter's start.

### Task 6: Dragging between categories

**Files:** Modify `Pages/FolderViewPage.xaml(.cs)`, strings.

- `CanDragItems` only while grouped. The target section is the last realised header at or above the pointer. A highlight border (2 px `EmberAccentBrush`, radius 8, surface gradient) sits behind the grid from that header to the next. Caption "Move to {0}" or "Take out of {0}"; own section accepts nothing. Drop calls `MoveFolderToCategoryAsync`.

### Task 7: Verify and ship to the dev install

QA build, generated test media (chapters named Opening, two audio and two subtitle languages, a second release with different labels), live checks of every board note, then `deploy_dev.ps1`.

---

## Status at pause (2026-11-25, evening)

Code for Tasks 1 to 6 is written but **uncommitted** in the working tree. 845 Core tests pass. The app project has **not compiled yet**: the first Release build (QA 1.1.37) was stopped part way, and the manifest was restored afterwards.

Resume in this order:
1. Build with `qa_build.ps1 -Version 1.1.37` (old scratchpad `...\8b68dee6-...\scratchpad`). Fix any XAML or C# errors in the app project first: `CompositeTrackPicker`, `PlayerControls` badge binding, `PlayerPage` skip button, `FolderViewPage` drag (`Rect.Union`, `FindDescendants`).
2. Make test media with ffmpeg and mkvmerge (both installed): an invented show with Season 1 (release A: audio Japanese and English, subtitles "Full Subs" and "Signs and Songs", chapters Opening 0:00 to 0:40 then Part A), Season 2 (release B: different track names), and a folder elsewhere titled "<show> S3" with only German subtitles. Open them with `open_in.ps1`; no library changes are needed.
3. Check live: the skip button shows 0:00 to 0:20 and fades, moves with the controls, and jumps to 0:40; a middle-click sets a default, which matches closely in Season 2 and shows "!" for S3; the right-click menu; remembered audio; dragging between sections (outline, caption, own section does nothing); no accent error in `debug.log` when opening Settings; Discord song names.
4. Commit in pieces (no AI attribution), deploy to the dev install with `deploy_dev.ps1`, then update boards 20 and 22 to match the build. Board 20's warning line still says "The file's own choice is on" and uses a possessive; the build says "the default for {show} could not be used".

Waiting on the owner: approval of board 23 (music Folders tab with categories). Also still pending from earlier: WPR traces (owner says "go"), and the on-screen accessibility phase.
