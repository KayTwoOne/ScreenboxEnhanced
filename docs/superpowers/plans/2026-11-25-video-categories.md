# Video Folder Categories Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let the owner sort the Videos library's top-level folders into named, ordered, collapsible categories that are shown as sections on Video folders and saved across sessions.

**Architecture:** Two new durable SQLite tables, behind a small `IFolderCategoryStore` that `DatabaseService` implements, hold categories and folder membership. A pure helper groups the root folder list. `FolderViewPageViewModel` exposes groups for the library root only, and `FolderViewPage` shows them through a grouped `CollectionViewSource` with a header per section. A new dialog creates and edits categories.

**Tech Stack:** UWP, WinUI 2.8, CommunityToolkit.Mvvm, Microsoft.Data.Sqlite, ReswPlus, TUnit.

**Spec:** Boards 17 and 18 of https://claude.ai/artifact/GwYHKaf8ZpjAghuLSPD34e (approved 2026-11-25), plus the owner's addition: every section collapses.

## Global Constraints

- Sections, not tabs. Only on the Videos library root (Video folders tab, top level). Subfolders, All videos, Music and Home are unchanged.
- No categories means no headings: the page is exactly as today.
- Order: categories in the owner's order, then **Other folders** last, hidden when empty. Folders inside a section keep today's library order.
- A folder is in at most one category. Categories never touch files on disk.
- Section heading: `SectionHeaderTextBlockStyle` (42 px, weight 800) and the count in the display font at weight 200, 28 px, beside it. A 1 px hairline in `EmberStrokeSubtleBrush` fades to transparent towards the right. First heading 28 px below the breadcrumb, later ones 56 px below the previous section, 20 px above their tiles.
- Collapse: a chevron (down when open, right when collapsed) before the name. The name, count and chevron form one button. Collapsed state is saved: per category in the database; for Other folders in settings.
- Names: trimmed, 1 to 60 characters, unique without regard to capitals.
- Strings in `Screenbox/Strings/en-US/Resources.resw` only, read only from the View layer. UK English, no em or en dashes.
- Durable data: never drop the new tables on drift (see `.github/copilot-instructions.md`, Persistence boundaries).
- No new animation. Builds with VS 2026 MSBuild only, tests with `dotnet run --project Screenbox.Core.Tests/Screenbox.Core.Tests.csproj`.
- Commits carry no AI attribution.

## Review Focus

1. A folder removed from the library, or on a drive that is not plugged in, still has a membership row: it must not appear, and counts must not include it. (Task 2 test)
2. The same folder path in different capitals (`D:\Media\Anime` against `d:\media\anime`) must match its category. (Task 2 test)
3. An upgrade of an existing database must create the tables without touching `folder_metadata`, and a second start, or a table with an extra unknown column, must keep every category row. (Task 1 tests)
4. "  films " must count as in use when Films exists, and renaming a category to its own name in other capitals must be allowed. (Task 2 test)
5. A failed database write must leave the page usable and say so, not crash the app. (Task 3 test)

---

### Task 1: Durable category tables and store

**Files:**
- Create: `Screenbox.Core/Models/FolderCategoryDto.cs`, `Screenbox.Core/Services/IFolderCategoryStore.cs`, `Screenbox.Core/Services/DatabaseService.FolderCategories.cs`
- Modify: `Screenbox.Core/Services/DatabaseService.Schema.cs` (fold `EnsureFolderMetadataTable`/`EnsureWatchStateTable` and their rebuilds into one `EnsureDurableTable(connection, tableName, columns)` and call it for the two new tables), `Screenbox.Core/Services/DatabaseService.cs` (class also implements `IFolderCategoryStore`), `Screenbox.Core/Common/ServiceHelpers.cs`
- Test: `Screenbox.Core.Tests/Database/FolderCategoryStoreTests.cs`

**Interfaces:**
- Produces: `public sealed record FolderCategoryDto(string Id, string Name, int Position, bool IsCollapsed, IReadOnlyList<string> FolderPaths);`
- Produces `IFolderCategoryStore`:
  - `Task<List<FolderCategoryDto>> ListFolderCategoriesAsync()`, ordered by position, then name
  - `Task SaveFolderCategoryAsync(FolderCategoryDto category)`: upserts the row and makes its members exactly `FolderPaths`, taking those paths out of any other category, in one transaction
  - `Task SetFolderCategoryAsync(string folderPath, string? categoryId)`: null takes the folder out
  - `Task DeleteFolderCategoryAsync(string id)`: removes the row and its members
  - `Task SetFolderCategoryOrderAsync(IReadOnlyList<string> idsInOrder)`
  - `Task SetFolderCategoryCollapsedAsync(string id, bool isCollapsed)`
- Tables: `folder_categories(id TEXT PRIMARY KEY NOT NULL, name TEXT NOT NULL, position INTEGER NOT NULL DEFAULT 0, is_collapsed INTEGER NOT NULL DEFAULT 0)` and `folder_category_members(folder_path TEXT PRIMARY KEY NOT NULL, category_id TEXT NOT NULL)`. Membership is its own table, because `SaveFolderMetadataAsync` rewrites whole `folder_metadata` rows and would wipe a new column there.
- DI: `services.AddSingleton<IFolderCategoryStore>(sp => (DatabaseService)sp.GetRequiredService<IDatabaseService>());`

- [ ] **Step 1: Write the failing tests** in the style of `DatabaseServiceTests` (temporary folder fixture):
  - `SaveThenList_ReturnsCategoriesInPositionOrderWithMembers`
  - `Save_MovesAFolderOutOfItsOldCategory` (path in A, saved into B: A loses it)
  - `Save_DropsMembersNoLongerListed`
  - `SetFolderCategory_Null_TakesTheFolderOut`
  - `Delete_RemovesTheCategoryAndItsMembersOnly`
  - `SetOrder_And_SetCollapsed_AreKeptAfterReopening` (new `DatabaseService` on the same folder)
  - `ExistingDatabase_GainsTablesAndKeepsFolderMetadata` (a database holding a `folder_metadata` row before init)
  - `UnknownColumn_RebuildKeepsCategoryRows` (add `extra TEXT` to `folder_categories`, reinitialise, rows still there)
- [ ] **Step 2: Run and see them fail** (compile errors count).
- [ ] **Step 3: Implement** as above. `EnsureDurableTable` keeps today's behaviour exactly for `folder_metadata` and `watch_state`.
- [ ] **Step 4: Run every test.** Expected: all pass, including the existing database tests.
- [ ] **Step 5: Commit** `feat(library): store video folder categories`

### Task 2: Grouping and name rules

**Files:**
- Create: `Screenbox.Core/Helpers/FolderCategories.cs`
- Test: `Screenbox.Core.Tests/Helpers/FolderCategoriesTests.cs`

**Interfaces:**
- Produces `public sealed record FolderCategoryGrouping<T>(FolderCategoryDto? Category, IReadOnlyList<T> Folders);` (Category null is Other folders)
- Produces `public static IReadOnlyList<FolderCategoryGrouping<T>> FolderCategories.Group<T>(IReadOnlyList<T> folders, Func<T, string> pathOf, IReadOnlyList<FolderCategoryDto> categories)`: every category in the given order, empty ones included, then Other when it has folders. Paths compare with `StringComparer.OrdinalIgnoreCase`. Folder order follows `folders`.
- Produces `public static bool FolderCategories.IsNameInUse(string name, IEnumerable<FolderCategoryDto> categories, string? exceptId)` and `public static string FolderCategories.CleanName(string name)` (trims and collapses inner runs of spaces).

- [ ] **Step 1: Write failing tests:** `Group_OrdersCategoriesThenOther`, `Group_KeepsLibraryOrderInsideASection`, `Group_LeavesOutOtherWhenEmpty`, `Group_KeepsEmptyCategories`, `Group_IgnoresMembersNotInTheLibrary` (Review Focus 1), `Group_MatchesPathsWithoutRegardToCapitals` (Review Focus 2), `Group_SendsMembersOfAMissingCategoryToOther`, `IsNameInUse_IgnoresCapitalsAndSpaces` ("  films " against Films is true), `IsNameInUse_AllowsTheSameCategory` (Films renamed "FILMS" with its own id is false) (Review Focus 4). Invented names only.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run every test.** Expected: all pass.
- [ ] **Step 5: Commit** `feat(library): group folders by category`

### Task 3: View model

**Files:**
- Create: `Screenbox.Core/ViewModels/FolderCategoryGroup.cs`
- Modify: `Screenbox.Core/ViewModels/FolderViewPageViewModel.cs`, `Screenbox.Core/Services/ISettingsService.cs`, `Screenbox.Core/Services/SettingsService.cs`, `Screenbox.Core.Tests/Helpers/TestSettingsService.cs`, `Screenbox.Core.Tests/ViewModels/FolderViewPageViewModelTests.cs` (constructor calls)
- Test: `Screenbox.Core.Tests/ViewModels/FolderViewPageViewModelTests.cs`

**Interfaces:**
- Consumes Tasks 1 and 2.
- Produces `FolderCategoryGroup : ObservableCollection<StorageItemViewModel>` with `string? Id`, `string Name`, `bool IsOther`, `int FolderCount`, `bool IsCollapsed`, `bool IsFirst`, `bool IsLast`, `IReadOnlyList<StorageItemViewModel> Folders`. While collapsed the collection itself is empty, so the grid shows only the header.
- Produces on `FolderViewPageViewModel`: `ObservableCollection<FolderCategoryGroup> Groups`, `[ObservableProperty] bool IsCategoryRoot`, `[ObservableProperty] bool IsGrouped`, `IReadOnlyList<FolderCategoryDto> Categories`, `string? GetCategoryId(StorageItemViewModel folder)`, and the async methods `SaveCategoryAsync(string? id, string name, IReadOnlyList<string> folderPaths)`, `MoveFolderToCategoryAsync(StorageItemViewModel folder, string? categoryId)`, `DeleteCategoryAsync(string id)`, `MoveCategoryAsync(string id, int offset)`, `ToggleCollapsedAsync(FolderCategoryGroup group)`. Each returns `Task<bool>`, false when the write failed, after logging it and sending `ErrorMessage`.
- `IsCategoryRoot` is true only for the `"VideosLibrary"` root listing. New constructor parameters: `IFolderCategoryStore folderCategoryStore`, `ISettingsService settingsService`.
- Produces setting `bool VideosOtherFoldersCollapsed` (key `Videos/OtherFoldersCollapsed`, default false).

- [ ] **Step 1: Write failing tests** with a fake store: `ToggleCollapsed_EmptiesTheGroupAndSavesIt`, `Expand_RestoresFoldersInOrder`, `SaveCategory_RegroupsAfterwards`, `FailedWrite_ReturnsFalseAndKeepsGroups` (fake throws; Review Focus 5).
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** After every write, reload the categories and regroup the items already listed. Never rescan the disk.
- [ ] **Step 4: Run every test.** Expected: all pass.
- [ ] **Step 5: Commit** `feat(library): show video folders in categories`

### Task 4: Interface

**Files:**
- Create: `Screenbox/Dialogs/FolderCategoryDialog.xaml` and `.xaml.cs`
- Modify: `Screenbox/Pages/FolderViewPage.xaml` and `.xaml.cs`, `Screenbox/Pages/VideosPage.xaml` and `.xaml.cs`, `Screenbox/Strings/en-US/Resources.resw`

**Interfaces:**
- Consumes Task 3.
- Produces `FolderCategoryDialog(string? categoryId, string name, IReadOnlyList<StorageItemViewModel> folders, IReadOnlyList<FolderCategoryDto> categories, IReadOnlySet<string> tickedPaths)` and `Task<FolderCategoryDialogResult?> GetResultAsync()`, with `record FolderCategoryDialogResult(string Name, IReadOnlyList<string> FolderPaths)`.
- Produces `public Task ShowNewCategoryDialogAsync()` on `FolderViewPage`, called by VideosPage's button.

Copy, exactly:
`NewCategory` "New category", `EditCategory` "Edit category", `MoveToCategory` "Move to category", `TakeOutOfCategory` "Take out of {0}", `MoveUp` "Move up", `MoveDown` "Move down", `DeleteCategory` "Delete category", `DeleteCategoryTitle` "Delete {0}?", `DeleteCategoryMessage_One` "Its {0} folder goes back to Other folders. Nothing on your drive changes.", `DeleteCategoryMessage_Other` "Its {0} folders go back to Other folders. Nothing on your drive changes.", `OtherFolders` "Other folders", `CategoryName` "Name", `CategoryFolders` "Folders", `CategoryTickedCount` "{0} ticked", `CategoryMoveHint` "Ticking a folder from another category moves it here.", `CategoryNameInUse` "You already have a category called {0}.", `InCategory` "In {0}", `InCategoryMovesHere` "In {0}, moves here", `CategoryOptions` "Options for {0}", `CategoryEmpty` "No folders yet. Right-click a folder and choose Move to category.", `CategoryHeaderExpanded` "{0}, {1}, expanded", `CategoryHeaderCollapsed` "{0}, {1}, collapsed".

- [ ] **Step 1: Dialog.** `EmberContentDialogStyle`, the same resource overrides as `EditFolderDialog`, a 440 px wide body: Name `TextBox` (MaxLength 60), the in-use error (icon E783 and the sentence in `EmberDangerBrush` or its equivalent), a "Folders" label with "{0} ticked", a `ListView` with `SelectionMode="Multiple"`, 268 px high, rows of 56×32 artwork, name and note, then the hint. Save is primary and the default. It is off while the name is empty or in use.
- [ ] **Step 2: Sections.** In `FolderViewPage.xaml`, a `CollectionViewSource` with `IsSourceGrouped="True"` over `ViewModel.Groups`. Code-behind swaps `FolderView.ItemsSource` between it and `ViewModel.Items` when `IsGrouped` changes. `GroupStyle` uses `HidesIfEmpty="False"`, a plain header container (no fill, border or hover) and the header template from Global Constraints. The heading button carries `AutomationProperties.HeadingLevel="Level3"` and the expanded or collapsed name. The options button appears only on real categories.
- [ ] **Step 3: Menus.** The section menu offers Edit category, Move up (off on the first), Move down (off on the last), a separator and Delete category. Delete asks in a `ContentDialog` whose default button is Cancel. The folder menu gains a "Move to category" submenu, on the root only: one `ToggleMenuFlyoutItem` per category (checked and weight 800 for its own), a separator, New category (opens the dialog with this folder ticked), and "Take out of {0}" when it is in one.
- [ ] **Step 4: Header button.** In `VideosPage.xaml`, "New category" (glyph E8EC) goes before Add folder in an outline style. It is visible only while the frame shows the root (`IsCategoryRoot`), and shows only its icon in the Minimal state, like Add folder.
- [ ] **Step 5: Build** the Debug package with MSBuild and run every test.
- [ ] **Step 6: Commit** `feat(library): make, edit and collapse video categories`

### Task 5: Prove it live

- [ ] Install the QA copy (`qa_build.ps1 -Version 1.1.N`), seed it, and through UI Automation make two categories, move a folder, collapse one, restart the app and confirm everything held, including the collapsed state. Check that Tab and the arrow keys reach the heading and options buttons; if `GridViewHeaderItem` keeps them out of keyboard reach, say so and fix it before going on. Screenshot it against board 17 at the same size.
- [ ] Check the name errors, delete, and High Contrast.
- [ ] Update the dev install with `deploy_dev.ps1`, report against the plan, and remove the QA copy.
