# Scores

**Version tested:** 1.5.0, the published 64-bit release<br>
**Date:** 23 December 2026<br>
**Next assessment:** a later release, compared with this one

| Index | Score | Biggest reason for the points lost |
|---|---:|---|
| Performance | 19 | Measured against an empty window, and scrolling All videos drops frames |
| Design | 91 | Small faults, most of them caught before release |
| Accessibility | 31 | Known gaps, and areas nobody has tested yet |
| User experience | 60 | Most tasks take few clicks, but 13 of 22 wishes are still open |
| Reliability | 15 | Two serious clipping faults |

> [!WARNING]
> **Clipping can delete a video in 1.5.0.** Saving a clip under the name of the video it came from, and agreeing to replace it, permanently deletes that video. Fixed in 1.5.1, along with the crash on damaged MP4 files. The scores below are still those of 1.5.0. If you stay on 1.5.0, always give a clip a new name.

## Why this page exists

This project is built with AI assistance, and [says so in the README](README.md). That is a reason to check the result harder, not a reason to trust it. Each assessed version gets a score for how it performs, looks and holds up, with the faults listed beside it.

- **Every point has evidence:** a measurement, a count or a named fault.
- **Low scores stay in.** 100 is meant to be very hard to reach.
- **The rules are the same each time**, so a higher score means a better app. Any change to a rule is written down here.
- **The scoring is done with AI too.** A separate AI reviewer that didn't build the update scores it, and its claims are checked against the evidence. This is a self-assessment, not an outside audit.

Found something we missed? Please [open an issue](https://github.com/KayTwoOne/ScreenboxEnhanced/issues).

## Performance: 18.6

Counts up. Each measure is worth 20 points and scores 20 x target / measured. The targets come from a bare window that only starts the same player engine, so 100 means no slower or heavier than an empty app. A real app with a library, pages and artwork can't reach that, so watch the measured times more than the score.

| Measure | 1.5.0 | Target | Points |
|---|---:|---:|---:|
| Cold start, until Home shows | 1465 ms | 452 ms | 6.2 |
| Memory when idle on Home | 70.5 MB | 21.6 MB | 6.1 |
| Memory with the full library open | 80.0 MB | 21.6 MB | 5.4 |
| Opening a page | 329 ms | 14 ms | 0.9 |
| Dropped frames | see below | 0% | 0 |

- **Pages:** Videos 288 ms, a show 365, a season 127, Settings 591, Home 276.
- **Playback:** 4 of 3428 frames were never shown at 1080p and 60 frames a second (0.12%).
- **Scrolling:** the posters page missed no screen refreshes. All videos missed 23.8% on a 165 Hz screen, which is about 125 pictures a second.
- **Memory** rose to 104.5 MB after visiting several pages. That is not one of the five measures.

**Method:** release build, default settings, the same saved library of 691 files each time, middle value of at least five runs. Memory is the private working set. "Cold" means the app was closed, not that the PC had just started. PC: Core i9-9900K, 32 GB of memory, RTX 3060, 2560x1440 at 165 Hz, Windows 11.

## Design: 90.5

Starts at 100 for each changed screen, then the 28 screens and components are averaged. Minus 10 for a fault that shipped or a correction the owner asked for, minus 5 for a fault caught first. Faults of 1.2.0 that this version repaired cost nothing. The 17 screens with a finding average 84.4 on their own.

<details>
<summary>Every point lost on design</summary>

| Points | Screen | Why |
|---:|---|---|
| 10 | Home | Correction asked for: the new Genres shelf did not appear after a real scan. |
| 10 | Home | Correction asked for: Home named titles in plain text while the new title pages used their logos. |
| 10 | Home | Shipped: the Recent shelf keeps a scroll bar while the other two shelves on the same page use arrows. |
| 5 | Home | Caught first: the Continue watching count was cut off beside the new arrows in a narrow window. |
| 5 | Home | Caught first: shelf arrows jumped instead of gliding when only the app's motion was on. |
| 10 | Videos | Shipped: the tooltip on a film's poster says 1 episode. |
| 10 | Videos | Shipped: Back to top jumps when only the app's motion is on. It also affects Music but is one shared fault, so it is charged once. |
| 5 | Videos | Caught first: Show and Sort overlapped the All videos tab in narrow windows. |
| 5 | Videos | Caught first: tick boxes covered running times in the list view. |
| 5 | Videos | Caught first: a 4:5 poster left a gap at the bottom of its tile. |
| 5 | Videos | Caught first: an edit moved a category heading's line to the row below. |
| 10 | Show page | Correction asked for: the artwork circle was uneven, too small and had an abrupt edge. It also affected season pages but is one correction, charged once. |
| 10 | Show page | Correction asked for: the artwork's fade animation closed the app when a series was opened. |
| 10 | Show page | Shipped, a recorded known limit: in two themes the plate behind captions stays faintly visible after the artwork has scrolled away. |
| 10 | Show page | Shipped alignment fault: a season tile with a one-line name sits 1 px lower than its neighbours. Tiny, but visible in the README picture. |
| 5 | Show page | Caught first: the moving artwork landed in the wrong place. |
| 5 | Season page and cast | Caught first: the cast was drawn on top of an error message. |
| 5 | Season page and cast | Caught first: the cast area did not grow with text size. |
| 5 | Season page and cast | Caught first: hovered tabs were hard to read in High Contrast. |
| 5 | Season page and cast | Caught first: the stock grid froze on a cast of 109 people. |
| 10 | Film page | Correction asked for: film folders opened as a bare tile while series had full pages. |
| 5 | Film page | Caught first: the cast would have been missing in the release build. |
| 10 | Settings, Appearance | Shipped: the Accent colour choices start about 57 px further right than the other rows. |
| 5 | Settings, Appearance | Caught first: Bar size choices squeezed the header until the card was hundreds of pixels tall. |
| 5 | Settings, Appearance | Caught first: the Bar size choices had uneven gaps. |
| 5 | Settings, Appearance | Caught first: rows below the window showed no chosen option. |
| 5 | First run and dialogs | Caught first: first run buttons were cut off with large text. |
| 5 | First run and dialogs | Caught first: dialogs faced the wrong way in right-to-left languages. |
| 5 | First run and dialogs | Caught first: posters and the logo were mirrored in right-to-left languages. |
| 5 | First run and dialogs | Caught first: the key box label did not fit on one line. |
| 5 | Play bars | Caught first: at 125% the buttons overflowed and covered the time below 750 px. |
| 5 | Play bars | Caught first: Play's icon did not follow the bar size. |
| 5 | Play bars | Caught first: the time was cut off in a narrow mini player. |
| 10 | Sidebar scan card | Correction asked for: the card did not show until about folder 68 of 87. |
| 5 | Hide from library | Caught first: hiding something far down the page threw the user back to the top. |
| 5 | Colour themes and menus | Caught first: light menus took dark colours when Windows was dark. |
| 5 | Colour themes and menus | Caught first: row hover in light themes was about 1.1:1. |
| 5 | Colour themes and menus | Caught first: one theme's menu hover mixed to grey. |
| 10 | Button shapes | Correction asked for: Rounder buttons were uneven at their ends. |
| 5 | Button shapes | Caught first: an earlier version of Rounder drew pointed ovals. |

</details>

## Accessibility: 31

Starts at 100. Known gaps count until they are fixed, and anything untested costs the same as a fault of its kind. Of the 69 points lost, 30 are for things not fully tested: the screen reader, High Contrast, large text in the player, gamepad and touch, and one contrast case. Several other gaps were found by reading the code.

<details>
<summary>Every point lost on accessibility</summary>

| Points | Area | Why |
|---:|---|---|
| 10 | Screen reader (untested) | Narrator has not been run on this version. The rules price a screen reader failure at 10 and give untested items the full price. Names do exist in the code and in the Settings check, so a real test may win this back. |
| 5 | High Contrast (partly untested) | Checked on 22 December on Home and the main pages, but not in this run, and no check of the later film page was found. Charged as a possible contrast or layout fault, not as unreadable. |
| 5 | Text size | At 200% text the captions of seasons and episodes are cut, so seasons of one show all read the same and cannot be told apart by sight. |
| 5 | Text size (untested) | The player, its panels and the dialogs were not in the live check at 200% text, and some text sits in fixed heights. |
| 5 | Gamepad and touch (untested) | Neither way of controlling the app has been tried. |
| 5 | Keyboard | No key for next audio track, subtitle size, subtitle or audio delay, chapters or Skip opening. |
| 5 | Keyboard | Every poster on Videos is its own Tab stop, so leaving a category of 14 folders takes 14 presses. |
| 5 | Screen reader | The on-screen message for volume, speed, seek and similar changes has no announcement, so a screen reader user is not told the result. |
| 5 | Colour contrast | In light mode the accent on a hovered or pressed surface falls to between 3.62:1 and 4.21:1 in four themes. The code uses accent text on the playing row in lists; whether it meets that surface was not seen live, so it is charged as untested. |
| 5 | Captions | No setting for subtitle colour, font, background or position, and the size of picture-based subtitles cannot be changed. |
| 2 | Keyboard | Plain C does nothing, with no message, when a video has more than one subtitle track. |
| 2 | Keyboard | No full list of shortcuts in the app, and keys cannot be changed. Keys do show in tooltips and menus. |
| 2 | Keyboard | New category, Show and the view buttons have no access key, although Sort beside them does. |
| 2 | Screen reader | No landmarks, so nobody can jump by region. |
| 2 | Screen reader | The Continue watching and Recent lists have no name of their own. |
| 2 | Hearing | No mono audio, left and right balance or audio description option in the app. |
| 2 | Touch targets | Shelf arrows and view buttons are 36 px and the timing buttons 32 px wide, below the 44 px often advised. |

</details>

**Checked and fine:** the main pages at 200% text apart from the captions above, a window 520 pixels wide, control names in Settings, tab order, reduced motion, and colour never being the only signal.

## User experience: 60.3

### Clicks: 39.9 of 50

Counted from Home with the app just opened. This list of ten tasks is new and stays the same for later versions.

| Task | Clicks | Fewest reasonable | Points |
|---|---:|---:|---:|
| Resume what I was watching | 1 | 1 | 5.00 |
| Play a chosen episode of another show | 4 | 3 | 3.75 |
| Open a file from disk | 3 | 3 | 5.00 |
| Switch audio track while watching | 3 | 3 | 5.00 |
| Change subtitle size while watching | 4 | 3 | 3.75 |
| Save a clip | 7 | 6 | 4.29 |
| Mark a season of 12 episodes as watched | 27 | 4 | 0.74 |
| Move three folders into a category | 6 | 6 | 5.00 |
| Fix a show matched to the wrong title | 5 | 4 | 4.00 |
| Change the colour theme | 3 | 2 | 3.33 |

### Wishes: 20.5 of 50

9 of 22 are dealt with. Ideas are welcome in [Issues](https://github.com/KayTwoOne/ScreenboxEnhanced/issues) and [Discussions](https://github.com/KayTwoOne/ScreenboxEnhanced/discussions).

**Dealt with in 1.5.0:** portrait posters, hiding from the library, pages for shows and films, browsing by genre, play bar size, colour themes and shapes, scan progress on every page, update notices with a guided first run, and audio conversion on any clip.

**Asked for, still open:** Trakt, scores from OMDb, subtitles from OpenSubtitles, equaliser and loudness, choosing the language of summaries and titles, and playing YouTube and Twitch links.

**Found by comparing similar apps, still open:** opening a show from search, skipping end credits, a sleep timer, remembering playback speed after a restart, subtitle colour and position, a list of shortcuts, and casting to DLNA devices.

## Reliability: 15

Starts at 100, and loses 85 points for faults that are in 1.5.0. The assessment first gave 0, because it also counted 70 points of faults from 1.2.0 that 1.5.0 had already fixed. The rule now counts only faults in the version being scored, and this will apply to every later version.

| Points | Kind | Why |
|---:|---|---|
| 25 | Lost user data | Confirmed live: saving a clip under the original video's own name, and accepting the replace question, permanently deletes the original. No clip is saved and no message was seen. |
| 15 | Crash | Confirmed live: Clip a section closes the app at once on an MP4 with a damaged timing table that still plays. |
| 10 | Main feature | A scan that failed part way replaced the saved library with a short one. Fixed for the main scan, still open for removable storage. |
| 10 | Playback | Changing subtitle size while paused made the line vanish. The fix can move the picture back a few frames, which is the published known issue. |
| 5 | Smaller fault | Recovery from a damaged database saves only playlists, and damage outside the pages read at start-up is not noticed. No case of real loss was found, so it is counted as a partial safeguard and not as lost data. |
| 5 | Smaller fault | Two library refreshes can run together and the older result can land last. Read from code, not reproduced. |
| 5 | Smaller fault | A film opened from File Explorer can show its file name in place of its title. |
| 5 | Smaller fault | Updating from 1.0.0 or 1.1.0 empties the Recent list. Published in the release notes; the list rebuilds itself with use. |
| 5 | Tests | One test can still hang on a busy PC and one image test fails now and then. All test faults are grouped into one. |

<details>
<summary>Faults of 1.2.0 that 1.5.0 fixed (not counted)</summary>

| Points | Kind | Why |
|---:|---|---|
| 15 | Freeze | Opening Videos on a new library with no saved posters froze the window for 2.7 to 8.4 seconds. Timed on a later development build; the same code is in 1.2.0. |
| 10 | Main feature | Folders not indexed by Windows showed as Empty and their page loaded for ever. |
| 10 | Main feature | Starting a clip on a large film could leave the button greyed out for about 20 seconds. |
| 10 | Playback | The picture was drawn at the wrong size after the display scale changed in full screen. |
| 10 | Main feature | Films could not be matched through TMDB, and films sharing a folder all took the folder's name. |
| 5 | Smaller fault | Mark out before Mark in gave a clip with a negative length. |
| 5 | Smaller fault | A folder read only part way looked like a short, complete folder. |
| 5 | Smaller fault | The clip audio notice did not follow a change of track, and a cancelled clip could start again. |

</details>

**In its favour:** 1,511 of 1,512 automatic tests passed on the released code and one was skipped, and an update from 1.2.0 kept every row of sample data that has to be kept.

## Not checked

- Starting the app straight after Windows starts, slower PCs, and 4K or HDR playback.
- Narrator, gamepad and touch.
- High Contrast on the film page, and on this exact build.
- The player and dialogs at 200% text.
- Click counts in the running app: they were read from the code.
- Casting to a real device, installing on a second PC, long playback sessions, sleep and resume, and network drives.
- Most screens against their drawings pixel by pixel.
