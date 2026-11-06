# Ember theme: implementation plan

Mockup approved by the owner: https://claude.ai/artifact/GwYHKaf8ZpjAghuLSPD34e

The canvas holds every board, note, token and measured contrast pair.

## Decisions carried into the build

- **Small text stays at weight 400.** Display text is 200 or 800, small text is 400 or 800, and 500 and 600 do not appear.
- **Ember is the default accent.** The Windows accent and a custom colour are options in Settings.
- **All three additions stay:** the Home hero, the poster column on season pages, and the Appearance settings.
- **No theme picker now.** Further themes come later, so all colours live in one resource file and a future theme is another copy of that file.

## Where the mockup and the real app conflict

These are raised with the owner before building:

1. **Hero artwork.** The mockup shows a wide scene behind the title. The app has no wide art for a series: it has portrait posters, the wide card made from them, and small episode thumbnails. Stretching a thumbnail to 1176 px would look soft. So the hero uses the poster, fitted to the hero's height at the right, on the same blurred wash the wide cards use, under the same scrims. If a series has no poster, the episode thumbnail is used, blurred, with no sharp layer on top.
2. **Tile size applies on the next page open.** Tile sizes are static resources read when a page is built, so a page already open keeps its size until it is reopened. The Settings preview still updates at once.
3. **Grain is stretched, not tiled.** UWP XAML has no tiled image brush without adding a new dependency. A 1024 px noise image stretched over the page gives the same effect at this low opacity.
4. **Glow ignores the Windows transparency setting.** The mockup said it would be skipped with transparency off. The owner's PC has transparency off, so they would never see the design they approved.

## Tokens: `Screenbox/Styles/Ember.xaml` (new)

A `ResourceDictionary` with `Default` (dark), `Light` and `HighContrast` theme dictionaries, merged from `App.xaml`.

| Token | Dark | Light | Native resource overridden |
|---|---|---|---|
| page | #15100D | #F6EFE6 | SolidBackgroundFillColorBase |
| page-top | #1C1511 | #FBF5EC | NavigationView pane background |
| surface | #1F1814 | #FFFAF4 | CardBackgroundFillColorDefault |
| surface-hover | #2B221D | #EFE6DA | SubtleFillColorSecondary |
| surface-pressed | #382C25 | #E5DACB | SubtleFillColorTertiary |
| overlay | #2B221D | #FFFAF4 | FlyoutPresenterBackground, ContentDialogBackground |
| stroke-subtle | #3D3129 | #DCCFBF | CardStrokeColorDefault, DividerStrokeColorDefault |
| stroke-control | #9A8778 | #7E6C5D | ControlStrongStrokeColorDefault |
| text | #F8F0E7 | #1B1411 | TextFillColorPrimary |
| text-muted | #C2B4A8 | #5C4E44 | TextFillColorSecondary, TextFillColorTertiary |
| accent | #FF6D45 | #BF3517 | AccentFillColorDefault |
| accent-hover | #FF8560 | #A92C11 | AccentFillColorSecondary |
| accent-pressed | #E8542C | #8F240C | AccentFillColorTertiary |
| on-accent | #1A0B05 | #FFF8F1 | TextOnAccentFillColorPrimary, TextOnAccentFillColorSecondary |
| danger | #FF9C8A | #A31B0A | SystemFillColorCritical |
| focus-outer | #F8F0E7 | #1B1411 | FocusStrokeColorOuter |
| focus-inner | #15100D | #FFFAF4 | FocusStrokeColorInner |

Fixed in both themes, because they sit on artwork rather than the page: `EmberInk` #15100D, `EmberOnArt` #F8F0E7, `EmberProgressOnArt` #FF6D45, `EmberScrim` built from ink.

High Contrast: every token maps to a Windows system colour brush. Glow, grain and shadows are off, and fonts are Segoe UI Variable.

## Fonts

- Build two font collections from the static Google Fonts files, using fontTools: `Screenbox/Assets/Fonts/Onest.ttc` (400, 800) and `Screenbox/Assets/Fonts/BigShouldersDisplay.ttc` (200, 800).
- Ship both families' SIL Open Font Licence text beside them, and credit them in the Settings About section and the README.
- A collection lets `FontWeight` choose the face. A request for 500 or 600 resolves to 400 or 800 with no synthetic emboldening, so native controls follow the rule without being restyled.
- **Verify in the running app first.** If `#Family` plus `FontWeight` does not select faces from a `.ttc`, tell the coordinator before working around it.
- `ContentControlThemeFontFamily` becomes `ms-appx:///Assets/Fonts/Onest.ttc#Onest, Segoe UI Variable Text`.
- `EmberDisplayFontFamily` becomes `ms-appx:///Assets/Fonts/BigShouldersDisplay.ttc#Big Shoulders Display, Segoe UI Variable Display`.

| Style | Font | Weight | Size / line height |
|---|---|---|---|
| Hero title | Display | 800 | 104 / 92, 72 / 66 once wrapped past two lines |
| `TitleMediumTextBlockStyle` (page titles) | Display | 800 | 88 / 84, 64 / 62 at minimal width |
| Section headers, dialog titles, `SettingsSectionHeaderTextBlockStyle` | Display | 800 | 42 / 44 |
| Figures such as counts | Display | 200 | 42 / 44, 32 / 36 in small spaces |
| Body | Onest | 400 | 14 / 20 |
| Titles on tiles, labels on accent | Onest | 800 | 14 / 20 |
| Captions | Onest | 400 | 12 / 16 |

Do not change `SubtitleTextBlockStyle` globally: it is not only used for section headers. Add a section header style and apply it where a heading really is a section heading.

## Screens

Follow each board. Where a board and this plan disagree, the board wins unless listed under conflicts.

1. **Window background (`MainPage`).** Remove `BackdropMaterial`. The content area is the page colour with a `RadialGradientBrush` glow at 12% across and just above the top, accent at 17% opacity dark or 10% light, plus the grain at 5.5% dark or 3.5% light. The glow and grain are off when the Background glow setting is off and in High Contrast. They ignore the Windows transparency setting: they are opaque colour rather than a see-through material, and the owner's PC has transparency off, so honouring it would hide the approved design.
2. **Navigation pane.** Still `NavigationView`. Pane uses page-top with a 1 px stroke-subtle edge. Selected item shows a 4 px accent bar and weight 800. Set the weight from the selection change in `MainPage`.
3. **Tiles (`CommonGridViewItem`, `ItemContainer.xaml`).**
   - Hover: 2 px accent outline, art scales to 1.03 over 140 ms, play button appears.
   - Pressed: art scale 1.01.
   - Keyboard focus: two-part ring (2 px focus-outer, then 2 px focus-inner) distinct from hover.
   - Watched: solid ink chip with a tick and the word "Watched", 13 px icon, 12 px weight 800 text. On tiles under 200 px wide the chip shrinks to the tick and keeps its automation name.
   - Progress: 6 px bar, `EmberProgressOnArt` on an opaque `EmberInk` track.
   - Empty folder: plain surface panel, folder icon and "Empty".
   - No shimmer while artwork loads.
4. **Tile size.** Setting with Small, Medium, Large. Medium keeps today's sizes. Small is 0.85 times, Large is 1.25 times, on both the common and wide item sizes.
5. **Home.** Hero as in the first conflict above, shown when `ContinueWatching` has an item.
   - Title is the series folder's display name (custom title respected), else the file's title.
   - Figure line is season and episode at Display 200, then episode title. Use the existing episode parser. If nothing parses, leave the figure out.
   - Resume is the page's only filled accent button. All episodes is outlined and opens the folder.
   - Progress bar and "12:04 left" are in the hero. Reuse the app's existing remaining-time formatting.
   - Text stays on the part of the scrim that is at least 92% opaque. Scrim colours are fixed, so the hero looks the same in light theme.
   - With nothing in progress, the hero shows the newest item of `Recent` with Play in place of Resume and no progress bar. With an empty library, the current welcome screen stays.
   - Continue watching and Recently added become horizontal shelves under 42 px headers.
6. **Videos.** Page title 88 px with the folder count at Display 200 beside it. Tabs 16 px, selected tab weight 800 plus a 3 px accent underline.
7. **Season pages (`FolderViewPage`).** Page structure and navigation unchanged. When the folder or its parent has a poster, a fixed 240 by 339 px left column shows it with a structural shadow, then Resume (only when an episode in the folder is in progress) and Edit folder. With no poster the column closes up. Episode captions show the parsed number at Display 200, 42 px, then the title with an ellipsis and the full title in the automation name. Hide the column below 900 px wide.
8. **Player.** Always the dark token set, whatever the app theme. Pause and play is the only filled control, a 52 px accent circle. Top scrim runs 92% to 80% over the first 44%, then to 0. Bottom scrim is at least 72% behind the controls. Elapsed time at Display 200. Chapters stay as gaps in the seek bar. Controls fade over 150 ms, instantly with reduced motion. Options flyouts gain a 42 px heading and Display 200 value.
9. **Dialogs.** A style based on `DefaultContentDialogStyle` gives every dialog a 42 px title. `EditFolderDialog` keeps its 400 px content width and the footer becomes a surface band with a 1 px stroke-subtle top edge.
10. **Settings, Appearance section.** App theme (moved, unchanged), Accent colour, Tile size, Background glow, Reset appearance, and a live preview with measured figures, as on board 6. Custom opens the native `ColorPicker` in a flyout. App theme keeps its existing setting key.
11. **Light, High Contrast, smallest window.** As boards 7, 9 and 10.

## Accent: `Screenbox.Core/Helpers/AccentPalette.cs` (new, pure, unit-tested)

`AccentPalette.Create(Color requested, bool isDarkTheme)` returns accent, hover, pressed, label colour and whether the colour was adjusted.

- Ember in each theme returns exactly the token values.
- Otherwise, lighten on dark or darken on light in small HSL steps until the accent is at least 3:1 on the page **and** the better of ink or paper is at least 4.5:1 on it. Mid-tone colours can fail the second test even when they pass the first, because neither label reaches 4.5:1 near 4.24:1.
- Hover and pressed shift lightness and both must keep the label at 4.5:1 and the accent at 3:1, stepping further if needed.
- Windows accent reads `UISettings.GetColorValue(UIColorType.Accent)` and follows `ColorValuesChanged`, which arrives off the UI thread.
- Apply by updating the `Color` of the shared accent brushes in the theme dictionaries, so open pages update without reloading. Never replace the brush objects.
- A corrupt stored colour falls back to Ember.

Settings keys: `Appearance/AccentMode` (Ember, Windows, Custom), `Appearance/CustomAccent`, `Appearance/TileSize`, `Appearance/BackgroundGlow`.

## Tests (`Screenbox.Core.Tests`, TDD, prove each one discriminates)

- `AccentPalette`: exact Ember values, navy lifted, yellow on light theme darkened, every result passes both thresholds across a sweep of hues and lightness in both themes, hover and pressed too, no infinite loop on black or white.
- Contrast guard: a test reads `Screenbox/Styles/Ember.xaml` from the repository and fails if any pair in the System board's table drops below its threshold. A token edit that breaks contrast then fails the build.
- Settings defaults, a corrupt custom colour, and tile size scaling.
- The hero's choice of item, in a pure helper: in progress, newest recent, nothing.
- Start from the current test count. Five clean runs.

## Failure cases most likely to hit a real user

| Case | What must happen |
|---|---|
| Font file fails to load | Fallback chain gives Segoe UI Variable at the same size, layout holds |
| Japanese, Chinese or Korean names | Per-character Windows fallback, no missing-glyph boxes. Test with a Japanese file name |
| Russian or Ukrainian interface | Onest covers body, headings fall back to Segoe UI Variable Display |
| Long series name | Tiles ellipsis plus automation name. Hero two lines, then 72 px |
| 88 px titles on Album, Artist and details pages | Must not collide with their art or buttons. Check every page using `TitleMediumTextBlockStyle` |
| Windows text size 225% | Text grows, page scrolls, nothing clips. Hero height is a minimum, not fixed |
| Windows accent is unreadable | Adjusted by `AccentPalette`, and Settings says so |
| Accent changes while the app is open | Brushes update on the UI thread without a crash |
| High Contrast on or off while running | Colours follow, glow and grain stop |
| Transparency effects off | Glow and grain stay on, see the window background above. The mockup said they would turn off, and this is a deliberate departure |
| Reduced motion | No scale, no fades, everything still reachable |
| Missing or damaged artwork | Plain panel with icon, title and details stay |
| Native AOT | Everything must work in the Release build. No `{Binding}` in new markup, no `{strings:Resources Key=...}` |
| Theme change while the player is open | Player stays dark |

## Constraints

- UK English and no em or en dashes in anything written: strings, comments, docs, commits.
- Strings in `Screenbox/Strings/en-US/Resources.resw` only. ViewModels never reference localised strings.
- Commits carry no AI attribution. Conventional Commits, one per task. Stage with explicit paths.
- Build with VS 2026 MSBuild only, with the vswhere folder on PATH. Never `dotnet build` for the app.
- Motion only as listed, and everything checks `UISettings.AnimationsEnabled`.
- The hand-written mockup copy is the reference for wording. Showcases must match the build.

## Order

1. Fonts and tokens, proved in the running app.
2. Window background, navigation, type styles.
3. Tiles and tile size.
4. Home, Videos, season pages.
5. Player and dialogs.
6. Appearance settings and `AccentPalette`.
7. Light, High Contrast, narrow window, every failure case.
8. README and screenshots, checked against the build.
