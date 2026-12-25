# Changelog

What changed in each version of Screenbox Enhanced, newest first. Downloads are on the [releases page](https://github.com/KayTwoOne/ScreenboxEnhanced/releases).

## [1.5.6](https://github.com/KayTwoOne/ScreenboxEnhanced/releases/tag/v1.5.6), 2026-12-25

MP4 clips now start and end where you mark them, and you can save a clip as a GIF.

### Added

- **Save a clip as a GIF.** Choose GIF as the file type when you save a clip. It loops for ever, is up to 480 pixels on its longer side and can be up to 15 seconds long. Subtitles that are on in an MKV are drawn into the picture.

### Improved

- **Exact marks.** Mark in and Mark out now use the picture on screen when you press them. MP4 clips and GIFs start and end there, so you don't need to leave a second either side.
- **MP4 is the first choice when you save a clip,** whenever it can hold the video. Discord and many other chats show no preview for MKV files.
- **MKV clips** keep the original quality and can still start a few seconds early. The save window now says so.

### Fixed

- Marking after stepping through frames uses the frame you stepped to.
- A clip keeps saving when the next video starts. Before, the save stopped and the clip was deleted without a message.
- Setting the end mark after a video has finished uses its real end. It could fall a quarter of a second short.
- The app now asks Windows to keep it running while a clip saves, so minimising it should not pause the save.

### Good to know

- An MP4 clip's picture is usually re-encoded so that it can start on your mark, which loses a little quality. Choose MKV to keep the original.
- HDR video becomes standard colour in a GIF, and in an MP4 clip that is re-encoded.
- If you jump to another spot while paused and mark straight away, the mark can be a frame or two out.

## [1.5.5](https://github.com/KayTwoOne/ScreenboxEnhanced/releases/tag/v1.5.5), 2026-12-23

Screenbox can now update itself, and it installs with one setup file instead of a script. You can also put the parts of a show in your own order.

### Added

- **Arrange a show's parts.** Inside a show, drag its parts into the order you want. The order is remembered, a rescan doesn't undo it, and Play all follows it. Move earlier, Move later and Back to name order are in the right-click menu too.
- **Updates inside the app.** Settings > Updates can now download a new version, check it and install it. Screenbox closes and opens again, and your library, settings and place in every video stay.
- **A setup file.** `ScreenboxEnhancedSetup.exe` replaces the zip and its PowerShell script.

## [1.5.1](https://github.com/KayTwoOne/ScreenboxEnhanced/releases/tag/v1.5.1), 2026-12-23

This version fixes a serious clipping fault in 1.5.0 that could delete a video. If you save clips, please update.

### Added

- **What's new.** The star above Settings opens the patch notes for your version, without leaving the app. They come from GitHub when you open them, and stay available without a connection.
- **Mark as watched for whole folders.** Right-click a show, season or film folder to mark everything in it as watched or unwatched. Undo puts back the old state, including your place in half-watched episodes.

### Fixed

- **Saving a clip over its own video no longer deletes the video.** The app now asks for another name. When you replace a different file, that file is only changed once the whole clip is written.
- **Clipping a damaged MP4 no longer closes the app.** It says that the file can't be cut.
- **Clips keep their own sound** when the next video starts while the save window is open.
- **Fewer wrong posters.** While busy, Windows sometimes lists the files of a different folder, so a show could get another show's picture. The app now checks for this. A wrong poster that was already saved stays until you replace it with Edit folder.
- **Scans.** An older refresh can no longer replace a newer one, a removable drive that fails keeps its saved library, and renamed files are not missed when reading changes fails.
- **Names.** A video opened from File Explorer is named as it is in your library, and films are counted as films, not episodes.
- **Accessibility.** Volume, speed and track messages are read aloud, the Home shelves have names for screen readers, and the keyboard keeps its place when folders are filtered or sorted again.

## [1.5.0](https://github.com/KayTwoOne/ScreenboxEnhanced/releases/tag/v1.5.0), 2026-12-22

Your library now looks like one: tall posters, pages for your shows and films with their casts, and six colour themes. The pages, genres and online posters need online metadata, which is still off until you turn it on.

### Added

- **Show, season and film pages.** Artwork, a summary and the full cast, with the Japanese and English voices for anime. Logos come from TMDB, when it has one. A film needs a folder to itself to have a page.
- **More on Home.** What you were last watching now has wide artwork, its logo and a summary. Below it, genre cards open your library at that genre, once three genres have two titles each.
- **Posters or a list.** Tall posters are the new default. Wide tiles are still there, and a list shows what is left to watch.
- **Filter and sort folders.** Show all, unwatched or in progress. Sort by name, date added or most left to watch.
- **Colour themes.** Ember, Matinee, Silver Screen, Tidepool, Mosslight and Afterglow, each in light, dark and Ultra dark. You can also choose the accent colour, button shape and poster corners.
- **Expressive play bar.** Larger, rounder controls. Both play bars can be set from 75% to 125%.
- **Hide from library.** Right-click a folder or video to keep it out of sight. Your files are not touched, and Settings lists everything hidden.
- **Film posters.** Films are looked up by their own title and year, using your own TMDB key.
- **First run and update check.** A short setup for a new library, and a button in Settings that looks for a newer version. Nothing is downloaded, and daily checks are off by default.

### Improved

- **Better matches.** Each season is matched on its own, and shorter folder names, named parts and films kept in one folder are found more often.
- **Clipping starts quickly.** On a large file it could take up to 20 seconds. In tests on 4 to 12 GB files it now takes under a tenth of a second.
- **Convert audio for sharing** is offered on every clip that has sound.
- **Pages open faster**, and the window no longer freezes while a new library's posters are made.
- **Accessibility.** More controls have names for screen readers, and High Contrast, large text and right-to-left layouts are corrected.

### Fixed

- Folders that Windows Search doesn't index no longer show as Empty.
- A failed scan no longer replaces your saved library.
- Setting the end of a clip before its start no longer gives a negative length.
- The picture is the right size after the display scale changes in full screen.
- Subtitles stay on screen when you change their size while paused.

### Known issue

The first subtitle size change while a video is paused can move the picture back a few frames.

## [1.2.0](https://github.com/KayTwoOne/ScreenboxEnhanced/releases/tag/v1.2.0), 2026-12-16

Cut clips without losing quality, choose the right online match for a folder, and see proper names instead of file names. This release also brings in the original Screenbox project's work up to 15 December 2026.

### Added

- **Clip a section.** Mark the start and end while a video plays, then save that part as its own file. The picture is copied, not re-encoded, and the original file is never changed. It works on MKV and MP4 files, and most MKV clips can also be saved as MP4. Open it from the player's More menu, or press `[`. A clip can start slightly before your mark.
- **Convert audio for sharing.** Some apps and chats play Dolby and DTS sound silent. The player warns you when a clip has it, and can convert just the sound to stereo AAC.
- **Find match.** Right-click a video folder to search your online sources and choose the right show or film. Scans never change a match you've chosen. Online metadata is still off until you turn it on.
- **Genre filter** for songs and albums.
- **Playlists in search results**, and playlist covers made from the artwork inside them.
- **Add to playlist** from the player's menu.
- **Swipe gestures** can now change track or chapter.
- **Play queue total.** The queue shows how many items it holds and how long they run.

### Improved

- **Names, not file names.** Shows and films appear by name on every screen, such as "Show, S1 E3". Films keep their year, so remakes are easy to tell apart.
- **Playback speed** has step buttons beside the slider.
- **Recent** on Home now remembers up to 100 entries, and includes the folders, playlists, albums and artists you play as well as single files.
- **Videos and Music** in the side menu take you back to the top when you click them again.
- **An empty queue, or a search with no results,** now says so and suggests what to do.
- **Large libraries and long queues** now have the original project's speed and memory improvements.
- **Updated video engine**, LibVLC 3.0.24.
- **No crash reporting code.** The unused Sentry component is gone. Earlier releases never sent reports.

### Fixed

- Files opened from File Explorer, and folders you drop in or add to the queue, now play in episode order, so 2 follows 1, not 10.
- Continue watching lists every partly watched video. It used to stop at 25.
- Selecting folders no longer shifts the grid under your pointer.
- The picture in the mini player stays visible when you hover over it.
- Opening a file while the app is closed no longer starts it paused.
- Playlists are kept if the app's database is damaged and has to be rebuilt.
- Touchpad scrolling changes the volume in the right direction.

### Known issue

Folders that Windows Search doesn't index show as Empty. Keep your media folders in indexed locations (Settings > Privacy & security > Searching Windows).

## [1.1.0](https://github.com/KayTwoOne/ScreenboxEnhanced/releases/tag/v1.1.0), 2026-12-04

A new look for the whole app, categories for your folders, Discord, and a player that knows more about series.

### What's new

- **Ember theme.** A warmer, darker look throughout. Settings > Appearance lets you choose dark, light or Ultra dark, an accent colour (Ember orange, your Windows accent, or your own), the tile size and the background glow, with a live preview.
- **Home picks up where you left off.** It opens on the episode you were last watching, with a Resume button, then Continue watching and Recent. Recent can be cleared.
- **Categories.** Sort folders into sections of your own. Collapse, rename, reorder or delete a section, and drag a folder from one to another. To move several at once, Ctrl+click them (or right-click one and choose Select folders), then use Move to category. Music has a Folders tab with its own categories.
- **Season pages** show the poster in a column beside the episodes, with Resume and Edit folder.
- **Skip opening.** When an episode has a chapter called Opening, OP or Intro, a Skip opening button appears for the first half of it.
- **Audio and subtitles that stay put.** The audio language you choose carries over to the next video. Right-click or middle-click a track to make it the default for every episode of a show, including seasons in other folders. A small ! on the button tells you when an episode doesn't have that track.
- **Discord activity**, off by default. See [the privacy policy](https://github.com/KayTwoOne/ScreenboxEnhanced/blob/main/PRIVACY.md) for exactly what is shared.
- **Better names** for release-group, dotted and unpadded file names.

### Fixes

- A file whose chapters run past its end no longer closes the app.
- An episode played from Home queues the rest of its folder.
- Resume starts at the saved position.
- A poster you chose, or a poster.jpg or folder.jpg in the folder, is never replaced by an online match, including in Discord.
- Songs no longer appear in Continue watching.
- Subtitles stay readable while the player controls are showing.
- The audio and subtitles menu no longer shows a one-row Video section, and a track named only "und" reads "Track 1".
- UK spelling throughout.

### Known issue

Folders that Windows Search doesn't index show as Empty. Keep your media folders in indexed locations (Settings > Privacy & security > Searching Windows).

## [1.0.0](https://github.com/KayTwoOne/ScreenboxEnhanced/releases/tag/v1.0.0), 2026-11-01

The first release of **Screenbox Enhanced**, a personal media centre built on [Screenbox](https://github.com/huynhsontung/Screenbox) v0.22.0 by Tung Huynh. It keeps everything Screenbox does and adds a library that recognises your series and remembers what you've watched.

### What's new

- **Series posters.** Every folder gets artwork. It can come from a `poster.jpg` or `folder.jpg`, an image you pick, a pasted image link, a frame from the first episode, or optionally an online lookup. Portrait posters are shown whole on a blurred wide card, so every show is easy to recognise.
- **Watched tracking.** Episodes show a progress bar while you're partway through and a tick once finished. You can mark any episode watched or unwatched from its menu.
- **Continue Watching** on Home picks up where you left off.
- **Smarter folders.** Captions show the episode count, total runtime and how many episodes are unwatched. Episodes are sorted by episode number and shown with clean titles.
- **Edit folder.** Rename a folder, choose a poster from a file, or paste a link to an image or to a page that shows one. Remove a custom poster to go back to automatic artwork.
- **Optional online posters** from AniList, Jikan and TMDB (with your own key). This is off by default and sends nothing until you turn it on. Your folder names are never changed.
- **A new name and icon**, with credit to the original project in Settings > About.
