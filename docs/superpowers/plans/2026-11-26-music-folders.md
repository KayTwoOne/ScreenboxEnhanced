# Music Folders Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Folders tab on Music that lists the music library's folders in the owner's own categories, as Video folders does (board 23, approved 2026-11-26).

**Architecture:** Reuse `FolderViewPage` and `FolderViewPageViewModel` with a `Library` value (Video or Music) picked from the navigation parameter. Music categories live in their own two durable tables, so they never mix with video categories and one folder can be in both. Music page gets the Videos header row (count, New category, Add folder).

**Tech Stack:** UWP, .NET 10, WinUI 2.8, CommunityToolkit.Mvvm, SQLite, ReswPlus, TUnit.

**Spec:** board 23 `MusicFolders` on https://claude.ai/artifact/GwYHKaf8ZpjAghuLSPD34e and its notes 1 to 5 and i.

## Global Constraints

- UK English, no em or en dashes in copy or comments.
- New durable tables go through `EnsureDurableTable` and `RecreateDatabaseFile`, and are listed in `.github/copilot-instructions.md`.
- XAML-bound collection classes stay `partial` (AOT).
- No new colours. Tab, header and section styles are the Videos ones.
- Strings only from the View layer (ReswPlus).

## Review Focus

1. A folder that is in both the Videos and Music libraries: putting it in a music category must not take it out of its video category. Test in Task 1.
2. Upgrading with video categories already saved: they must still show on Videos, untouched, and Music starts with none. Test in Task 1 (existing rows read through the Video library).
3. Collapsing Other folders on Music must not collapse it on Videos. Test in Task 2.
4. A music folder with no cover anywhere: tile shows a music note, not a broken image or a folder. Checked live.
5. Leaving Music while the Folders tab is still reading folders: no half count shown, and no stale page active. Same guard as Videos (`OnNavigatedFrom`). Checked live.

---

### Task 1: Category store per library

**Files:**
- Modify: `Screenbox.Core/Services/IFolderCategoryStore.cs`, `Screenbox.Core/Services/DatabaseService.FolderCategories.cs`, `Screenbox.Core/Services/DatabaseService.Schema.cs`, `.github/copilot-instructions.md`
- Test: `Screenbox.Core.Tests/Database/FolderCategoryStoreTests.cs`

**Interfaces:**
- Produces: every store method takes `MediaPlaybackType library` first. `Music` uses `music_folder_categories` and `music_folder_category_members`; anything else uses the existing video tables. Columns are the same arrays (`FolderCategoriesColumns`, `FolderCategoryMembersColumns`).

- [ ] Test `MusicAndVideoCategories_AreSeparate`: save "a" Anime [Clips] to Video and "m" Soundtracks [Clips] to Music; Video list is only Anime with Clips, Music list is only Soundtracks with Clips.
- [ ] Existing tests pass `MediaPlaybackType.Video`.
- [ ] Implement, register the two tables in `EnsureSchemaAsync` and `RecreateDatabaseFile`, list them as durable in the instructions file.

### Task 2: View model knows its library

**Files:**
- Modify: `Screenbox.Core/ViewModels/FolderViewPageViewModel.cs`, `Screenbox.Core/Services/ISettingsService.cs`, `SettingsService.cs`, `Screenbox.Core.Tests/Helpers/TestSettingsService.cs`, `Screenbox.Core/ViewModels/StorageItemViewModel.cs`
- Test: `Screenbox.Core.Tests/ViewModels/FolderViewPageCategoryTests.cs`

**Interfaces:**
- Produces: `public MediaPlaybackType Library { get; internal set; }` (Video by default). `"MusicLibrary"` parameter: root is `KnownFolders.MusicLibrary` (RemovableDevices on Xbox, as Videos), `NavData` root type `MusicPageViewModel`, `IsCategoryRoot` true. Breadcrumbs whose `NavData.RootViewModelType` is `MusicPageViewModel` are Music too.
- `StorageItemViewModel.IsInMusicLibrary` (plain bool), set on every item the page lists while `Library` is Music.
- `ISettingsService.MusicOtherFoldersCollapsed`, key `Music/OtherFoldersCollapsed`, default false.

- [ ] Test `OnMusic_CollapsingOtherFolders_LeavesVideosAlone`: with Library Music and one category, toggle Other; `MusicOtherFoldersCollapsed` true, `VideosOtherFoldersCollapsed` false.
- [ ] Test `OnMusic_OnlyMusicCategoriesShow`: a video category saved, Library Music, a music category saved through the VM; Groups show only the music one.
- [ ] Implement. Log wording drops "video".

### Task 3: Tiles say songs and show covers

**Files:**
- Modify: `Screenbox/Helpers/ItemLabelHelper.cs`, `Screenbox/Converters/GlyphConverter.cs`, `Screenbox/Pages/FolderViewPage.xaml(.cs)`, `Screenbox.Core/Services/ArtworkService.cs`

- [ ] Caption: music folder with stats shows `SongsCount(n) · duration`, never an unwatched count. Without stats, the item count as now.
- [ ] Accessible name of a music folder: `"{name}, {n songs}"` once counted.
- [ ] Placeholder glyph: `AudioGlyph` (E8D6) for folders in the music library, the folder glyph elsewhere.
- [ ] Art: when a folder has no manual, scraped, convention or video frame poster, use the folder thumbnail Windows gives (`ThumbnailMode.MusicView`) if it is a real image, stored as the generated frame is. Square art already gets the blurred card (threshold 1.4).
- [ ] `FolderViewPage` hides its own title and breadcrumb for `"MusicLibrary"` as it does for `"VideosLibrary"`.

### Task 4: Music page Folders tab and header

**Files:**
- Modify: `Screenbox/Pages/MusicPage.xaml(.cs)`, `Screenbox/Strings/en-US/Resources.resw`

- [ ] Header row as Videos: title, folder count (Folders tab only), New category (Folders tab root only, and only with music), Add folder. Add folder moves out of the pane footer. Minimal state drops button text, as Videos.
- [ ] Tab `folders` after Artists: text and name `FoldersTab` = "Folders", access key `TopNavigationItemFoldersKey` (TO, unused on Music). Navigates with `"MusicLibrary"`.
- [ ] NoMusic state also hides the Folders tab, New category and the count.
- [ ] `OnNavigatedFrom` calls the folder page's `OnNavigatedFrom`, as Videos.

### Task 5: Verify

- [ ] `dotnet run --project Screenbox.Core.Tests/Screenbox.Core.Tests.csproj` all pass.
- [ ] Release QA build: Folders tab, sections, New category, drag, Other collapse kept apart from Videos, music note tile, cover tile, opening a folder plays.
- [ ] Dev install updated with data intact. Board 23 checked against the build.
