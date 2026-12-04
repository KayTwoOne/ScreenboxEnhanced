# Screenbox Enhanced: deep review, 26 November 2026

Build reviewed: `feat/ember-theme` at 20b68e5b, Release (Native AOT) as test package 1.1.42, on the owner's PC
(Windows 11 Pro, 2560 x 1440). Every library shown here is invented. The owner's own file names appear nowhere.

## 1. Who it is for, and the five jobs it must do well

People who bring their own media: downloaded series (often anime with release-group names, several audio and
subtitle tracks, seasons gathered from different sources), films, and music that is often untagged. They chose
Screenbox because it plays anything (LibVLC) and looks good. The Store reviews say the same two things: "Beautiful
UI" and "able to play pcm and dolby audio".

| # | Task | Target |
|---|------|--------|
| 1 | Carry on the episode you stopped part way through | 2 actions, 10 s, no wrong turns |
| 2 | Play a given episode of a show (season 2, episode 4) | 5 actions, 30 s, at most 1 wrong turn |
| 3 | Play an album from its first song | 4 actions, 20 s, no wrong turns |
| 4 | Put a show into a new category | 5 actions, 45 s, at most 1 wrong turn |
| 5 | Turn on English subtitles and keep them for the whole show | 4 actions, 30 s, at most 1 wrong turn |

## 2. Baseline

Library shapes, built for this review: **large and messy** (1,015 videos in 84 folders with release-group, dotted and
unpadded names, extras and subtitle-only folders; 410 songs, 30 tagged albums, 40 untagged downloads), **empty**,
**mixed** (songs and videos in the same folders, one location shared by both libraries) and a **network share**.

| Measure | Result | How |
|---|---|---|
| Cold start to the navigation being ready | median **1,023 ms** (7 runs, 990 to 1,088) | WPR traced starts, UI Automation probe |
| CPU used by the app during a start | about **1,000 ms** | xperf sampled profile |
| Opening a file from Explorer to playing | median **1,449 ms** (5 runs) | traced, file activation |
| Memory 10 s after start | **124 MB** private, 172 MB working set | process counters |
| Memory after scrolling all 1,015 videos | **188 MB** private | process counters |
| Memory while playing | **140 MB** private | process counters |
| Package | **54.1 MB** download, **119.2 MB** installed, 709 files | msix contents |
| Screenbox.exe (Native AOT) | **30.9 MB** | msix contents |
| LibVLC plugins | about **73 MB** installed | msix contents |
| Accessibility checks (Axe.Windows, 19 scans) | **104 failures**, 3 rules | AxeWindowsCLI 2.4.2 |
| Text contrast, real token pairs | all pass 4.5:1 except light accent on pressed, **4.07:1** | computed from Ember.xaml |
| App Certification Kit | **21 pass, 2 fail, 1 warning** | appcert on the 1.1.42 package |
| Core test coverage | **34%** of lines (Helpers 85%, Services 48%, ViewModels 11%) | Microsoft code coverage |
| Unused code the analysers find | 8 private members, 363 unneeded `using` lines | IDE0051, IDE0052, IDE0005, CS0169 |
| Distance from upstream | 167 commits ahead, **57 behind**; 67 files changed on both sides | git |
| Core size since the fork point | 18,656 to **30,804** lines (+65%) | git |

Steps per task, walked on the large library:

| Task | Actions now | Where it goes wrong |
|---|---|---|
| 1 | **1** (Resume on Home) | Meets the target. The same episode then appears three times on Home under two names. |
| 2 | 4, plus scrolling 84 folders | Fails outright on a library folder Windows has not indexed: the folder page stays blank. |
| 3 | 4, plus scrolling | A to Z sections leave most rows two-thirds empty, so the album sits further down than it needs to. |
| 4 | 4 | Meets the target. |
| 5 | 3 | Keeping a track for the whole show is only offered by right-click or middle-click. Nothing on screen says so. |

## 3. Findings, ranked by reach, impact and cost

Each one was reproduced, and the evidence is listed with it.

**1. Folders Windows has not indexed show as Empty, and their pages never load.**
Reach: anyone with indexing off or narrowed (on this PC, `C:\Users` is not indexed). Impact: the library is
unusable. Cost: low.
Evidence: on three unindexed locations (AppData, the user profile, a new folder on D:) every folder tile read
"Empty" and the folder page showed a loading bar that never finished. The same query from outside the app's
sandbox returned the files (6, 1, 1 and 2 items). The owner's indexed folders, written into the library in exactly
the same form, listed normally (24 folders, items inside). The app's own library scan still knew every file.

**2. The app shows file names, not media.**
Reach: everyone, on most pages. Impact: high, because recognising what you want is the first step of every task.
Cost: medium.
Evidence: All videos, Songs, Recent, Continue watching and search show names such as
`[Hoshi] Iron_Salt - 01 [1080p] [DBB8D36B].mkv` and `01 Relay Garden.mp3`. Home names one episode three ways at
once ("Kestrel Road / S1 E03" in the hero, `Kestrel Road - S01E03.mkv` on two tiles). In the mixed library, six
tiles in All videos all read `Concert film.mkv`, with nothing to tell them apart. Untagged songs fill three columns
with "Unknown artist", "Unknown album" and "Unknown genre". Cleaning rules already exist in the app (the episode
parser and the Discord name cleaner), but each page uses its own.

**3. Each library shows the other's files.**
Reach: mixed libraries, common when a show folder holds its soundtrack. Impact: medium. Cost: low.
Evidence: Videos listed loose songs and counted a folder of songs as "6 episodes, 6 unwatched". Music > Folders
listed video clips. Both views use one shared filter of every audio and video format.

**4. Screen readers hear "button" on every media tile.**
Reach: Narrator and other screen-reader users. Impact: high for them. Cost: low.
Evidence: Axe found 71 unnamed Play buttons inside tiles, 4 other unnamed controls, 28 failures from one progress
bar with no range (present on every page), and 1 list with no bounds. The tabs on Music and Videos are announced as
headings, while the content under them has none. Home's main heading is whatever played last.

**5. The same item has a different menu on each page.**
Reach: everyone. Impact: medium (inconsistency, and actions that are missing on some pages). Cost: medium.
Evidence: the item menu is copied 12 times (about 900 lines of XAML). "Mark as watched" is on some copies and not
others; the folder list, search and playlist copies each lack entries the others have.

**6. Sentry is built in but can never send anything.**
Reach: everyone. Impact: low to medium. Cost: low.
Evidence: the DSN is an empty string in every build of the fork. A build without it was 3.7 MB smaller
(Screenbox.exe 30.9 to 27.2 MB), started in a median 973 ms against 1,023 ms, used about 80 ms less CPU and 2 MB
less memory, and lost the app's own items in the certification kit's blocked-executables test
(`CreateProcessW`, the dbghelp import, the `Cdb` string).

**7. Two pages have no empty state.** Play queue and a search with no results show a bare page. Every other page has
an icon, a sentence and an action. Reach: new users. Cost: low.

**8. A to Z sections waste most of the Albums and Artists grids.** Each letter starts a new row, so at 1,500 px most
rows hold two tiles of a possible six. Reach: music users. Cost: medium.

**9. Keeping a track for the whole show is hidden.** It is only offered by right-click and middle-click. Reach:
viewers of foreign-language media. Cost: low.

Smaller: a lone "Videos" crumb under the Videos tabs (Music has none), "Media Servers" printed twice on Network, a
stray bar after the Continue watching heading, and long album titles cut to one line at 500 px.

## 4. The pass: show media, not files

One pass through the path every item takes, from the disk to the screen: how it is **listed**, how it is **named**,
and how it is **shown and acted on**. Findings 1 to 5 all sit on that path, and so does almost every task.

- **Listed.** A folder page lists from Windows first and from the library's own records when Windows returns
  nothing, so unindexed folders work. Videos lists video files and Music lists audio files.
- **Named.** One naming rule for every surface: tiles, rows, the Home hero, Recent, Continue watching, search, the
  play queue, the player and Discord. Episodes read "Show, S1 E3, Title"; films "Title (Year)"; songs use their
  title tag, or else the file name without its extension, release tags or hashes. When two items would read the
  same, the parent folder is added.
- **Shown and acted on.** One tile, one row and one item menu, shared by every page, with every control named for
  screen readers ("Play Kestrel Road, S1 E3"). Headings mark the content, not the tabs.

| Target | Before | After |
|---|---|---|
| Axe failures across the same 19 scans | 104 | 0 |
| Surfaces showing extensions, release tags or hashes | 6 (All videos, Songs, Recent, Continue watching, search, queue) | 0 |
| Names for one item on Home | 2 | 1 |
| Identical tiles you cannot tell apart (mixed library) | 6 | 0 |
| Unindexed library: folders reading "Empty" | 84 of 84 | 0 |
| Unindexed library: folder page | never loads | lists its items |
| Songs counted as episodes, or listed in Videos | yes | no |
| Copies of the item menu | 12 (about 900 lines) | 1 |
| Cold start, memory | 1,023 ms, 124 MB | no worse |
| Usability test, task 2 | measured with five people | succeeds for 5 of 5 |

It deliberately leaves out:
- Playback and format problems. These are upstream's largest theme, but they belong to LibVLC.
- The 57 upstream commits. Merging them should be a pass of its own, done soon, because the gap grows.
- The A to Z layout, the hidden "keep this track" gesture and the two missing empty states. Each is small and
  separate.
- Trimming LibVLC plugins, the Lively visualiser, and test coverage for view models.

## 5. What to delete, merge and move

**Delete (proven unused):**
- Sentry: the package, `SentryTelemetryService`, `ITelemetryService`, the start-up call, the capture calls and the
  two empty `Secrets` constants (`SentryDsn`, `AppCenterApiKey`). Evidence: finding 6.
- `CommonViewModel._playlistService` and `_playlistsContext` (assigned, never read: IDE0052).
- `_scrollViewer` in AlbumDetailsPage, ArtistDetailsPage and PlaylistDetailsPage (IDE0052).
- `PlaylistDetailsPage.BackgroundVisualHeight` (IDE0051).
- `SettingsPage.VlcCommandLineHelpTextParts` and `SplitButtonEx._toolTipPlacementCallbackToken` (IDE0052).
- `App.SetMinWindowSize`, whose whole body is commented out, and its two calls.
- `PlayerControlsViewModel.TitleName`, `GlyphConverter.ToPlayPauseSolidGlyph`, `DeviceInfoHelper.IsTouchPresent`,
  `MatroskaTrack.TypeEncryption`, `ArtistViewModelFactory.ParseArtists`, `RendererWatcher.GetRenderers` and
  `PlaybackItem.IsDisabledInPlaybackList`: each is declared once and referenced nowhere.
- The 12 `*ThicknessFiltersConverter` resources in `Thickness_themeresources.xaml`, and the glyphs
  `RepeatAllMirroredGlyph`, `RepeatOffMirroredGlyph`, `FiltersSolidGlyph` and `StatusPlayingGlyph`.
- The template entries `Name1`, `Color1`, `Bitmap1` and `Icon1` in all three string files, and the strings
  `SelectNone`, `HyperlinkDiscord` and `HyperlinkSponsor` (no reference in code, in all 36 languages).
- 363 unneeded `using` lines.

**Merge:**
- The 12 item menus into one (part of the pass).
- The Music and Videos page headers (229 lines in common) into one control.
- The album, artist and playlist detail pages, which share 180 to 260 lines of XAML each, onto one track list.

**Move:**
- Caches out of services that the project's rules say should be stateless (artwork, folder stats, Discord) into
  coordinators.

**Keep, though they look unused:** `PlaybackActionKindNone` and `VirtualKeyNone` (found by name at run time through
`ResourceNameToResourceStringConverter`); the `CommandBar*`, `AutoSuggestBox*`, `ToggleMenuFlyoutItem*` and
`SettingsCard*` keys (WinUI and the Toolkit look these up by name); the font licence files.

## 6. What I could not measure, and why

- **Dropped frames.** The GPU trace of scrolling 1,015 videos was taken (3.8 GB), but XAML draws through the
  compositor, so the app's own present events do not count its frames. Reading them needs a WPA frame profile I
  could not run unattended.
- **The 111 ms in imagehlp.dll at every start.** It is 11% of start-up CPU and is not caused by Sentry (unchanged
  without it). Naming the caller needs Microsoft's public symbols, which needs another download.
- **High Contrast, 225% text and Narrator's actual speech.** These need a system setting changed and a person
  listening. The reading order comes from the UI Automation tree instead.
- **Opening a file over the network share.** The share works as a library location, but Windows' file-activation
  call refused the UNC path.
- **People's time, errors and SUS.** These need five people who are not you. The test script is in
  `docs/review/usability-test-script.md`.

## 7. How we will know it is right

- Five people who are not you run the test script on this build and on the improved one. Success, time, actions,
  wrong turns and SUS must all move the right way.
- The same 19 Axe scans report 0 failures.
- The same traced starts and memory readings are no worse.
- The App Certification Kit's blocked-executables failure no longer names Screenbox.exe. LibVLC's own plugins will
  still trip it, and that is upstream's to change.
- The analysers report no unused private members, every test passes, and the deletion list is gone from the code.
