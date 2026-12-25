<p align="center">
  <img width="128" align="center" src="Screenbox/Assets/StoreLogo.scale-400.png" alt="Screenbox Enhanced logo">
</p>
<h1 align="center">
  Screenbox Enhanced
</h1>
<p align="center">
  A personal media centre for Windows, built on Screenbox
</p>

https://github.com/user-attachments/assets/9d6087ac-e408-4f12-9505-868bbde79ce2

<p align="center">
  <sub>Three minutes, with sound. It opens on the original Screenbox, then shows Screenbox Enhanced 1.5.0 with its screens redrawn for the video. The part marked Coming in 2.0 is planned and not in the app yet. It contains flashing images and very fast cuts.</sub>
</p>

Screenbox Enhanced is a fork of [Screenbox](https://github.com/huynhsontung/Screenbox), the modern media player by [Tung Huynh](https://github.com/huynhsontung). Everything that makes Screenbox a fast, friendly player is still here. This fork adds a library layer on top, for people who keep a collection of series and films on their own drives.

Screenbox is licensed under GPL-3.0, and so is this fork. Credit for the player belongs to the original project. If you just want a great player, [get Screenbox from the Microsoft Store](https://www.microsoft.com/store/apps/9NTSNMSVCB5L).

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="/assets/images/docs/PC-HeroVideosPage-Dark.png?raw=true">
  <source media="(prefers-color-scheme: light)" srcset="/assets/images/docs/PC-HeroVideosPage-Light.png?raw=true">
  <img alt="Screenshot of the Screenbox Enhanced video library, with series posters grouped into categories and how much is left to watch under each." src="/assets/images/docs/PC-HeroVideosPage-Dark.png?raw=true" width="1248">
</picture>

## Scores for 1.5.0

| Performance | Design | Accessibility | User experience | Reliability |
|:---:|:---:|:---:|:---:|:---:|
| 19 | 91 | 31 | 60 | 15 |

Each is out of 100, and low scores stay in. [SCORES.md](SCORES.md) lists the evidence, every point lost and what hasn't been tested. Newer versions have not been scored yet. Version 1.5.1 fixed the 1.5.0 clipping fault that could delete a video, so update if you still use 1.5.0.

## What this fork adds

### A library that knows your series

Every folder shows how many episodes it holds and how many you haven't watched yet. View them as posters, wide tiles or a list, filter by unwatched or in progress, and sort by name, when they were added or what has the most left to watch. Episode numbers and titles are read from file names, so a season reads as an ordered list rather than a pile of files.

Artwork comes from a `poster.jpg` or `folder.jpg` in the folder, an image you pick yourself, or a frame from the first episode. With [online metadata](#optional-online-posters) switched on, it can also come from AniList, Jikan or TMDB.

### Pages for your shows and films

Open a show and you get its artwork, a summary and its seasons. Each season has its episodes and its full cast, with the Japanese and English voices for anime. A film in its own folder has a page too, with its story, length and cast. The details come from [online metadata](#optional-online-posters), and the pages stay plain while it is off.

![Screenshot of a show page, with its logo, summary and seasons, and artwork fading in from the top right.](/assets/images/docs/PC-ShowPage-Dark.png)

![Screenshot of the Cast tab on a season page, listing main and supporting voices, with a switch between Japanese and English.](/assets/images/docs/PC-SeasonCast-Dark.png)

![Screenshot of a film page, with its poster, summary, cast and the film itself.](/assets/images/docs/PC-FilmPage-Dark.png)

If the wrong title was found, right-click the folder and choose Find match to pick the right one. Later scans keep your choice.

### Categories

Sort your folders into categories of your own, such as Anime and Films. Each category is a section you can collapse, rename, reorder or delete, and you can drag a folder from one to another. To move several at once, Ctrl+click them (or right-click one and choose Select folders), then use Move to category. Folders you haven't sorted wait under Other folders. Music has a Folders tab of its own, with its own categories.

Inside a show, drag its parts into the order you want to watch them in. The order is remembered, survives a rescan, and is the one the show plays in. Move earlier, Move later and Back to name order are in the right-click menu too.

Right-click a folder and choose Hide from library to keep it out of sight. The files are not touched, and Settings lists everything you have hidden.

### Watched tracking

Episodes are marked watched as you finish them, and partly watched ones show how far you got. Right-click any episode, or a whole show, season or film folder, to mark it watched or unwatched yourself, for something you watched elsewhere or skipped through.

![Screenshot of a season, with a Watched mark on each finished episode and a button to resume the one in progress.](/assets/images/docs/PC-WatchedTracking-Dark.png)

### Pick up where you left off

Home opens on the episode you were last watching, with a Resume button, followed by a Continue watching row, your genres and your recent media.

![Screenshot of the Home page, with the logo of the show last watched, its Resume button, a Continue watching row, and genre cards below.](/assets/images/docs/PC-HomeContinueWatching-Dark.png)

### Skip the opening

When an episode has a chapter called Opening, OP or Intro, a Skip opening button appears in the corner for the first half of it, then fades away.

### Clip a section

Mark the start and end of a section while a video plays, and save it as its own MP4 or MKV file, or as a looping GIF of up to 15 seconds. The original file is never changed. You can convert just the audio for sharing, which helps with Dolby and DTS sound that some apps and chats play silent. Clipping works on MKV and MP4 files. MP4 clips and GIFs start and end on your marks, and an MP4's picture is usually re-encoded to do that. An MKV clip keeps the original quality, but can start a few seconds before your mark.

### Audio and subtitles that stay put

The audio language you choose carries over to the next video. Right-click a track in the audio and subtitles menu, or middle-click it, to use it for every episode of that show, including seasons kept in other folders. If an episode doesn't have that track, a small ! on the button tells you.

### Make each folder your own

Give any folder a display name and poster of your choosing, and remove a custom poster to go back to automatic artwork. Pick a poster from a file, or paste a link to an image hosted anywhere and it is fetched for you. A link to a page that shows the image, such as a MyAnimeList page, works too. Your choices always take priority over anything found online.

![Screenshot of the Edit folder dialog with an image link pasted in and a preview of the poster it fetched.](/assets/images/docs/PC-EditFolder-Dark.png)

### Subtitle size

Make subtitles larger or smaller, from 50% to 250%, while a video plays. Use the size control under Options in the subtitle menu, or in Settings. It works on SRT and ASS subtitles inside MKV files. In ASS subtitles only the dialogue changes size, so signs and song lyrics stay where the file put them. Image subtitles such as PGS can't be resized.

The first size change on a file reads its subtitle track, which can take up to a minute for a large film on a hard drive. The video keeps playing at the original subtitle size until then.

### Your colours

Pick one of six colour themes: Ember, Matinee, Silver Screen, Tidepool, Mosslight or Afterglow. Each works in light, dark or Ultra dark. Use the theme's own accent colour, your Windows accent or one you choose. Buttons can be standard, rounder or square, posters tall or wide with rounded or square corners, and tiles come in three sizes. The soft glow behind each page can be turned off.

![Screenshot of the Home page in the Tidepool colour theme.](/assets/images/docs/PC-ThemeTidepool-Dark.png)

![Screenshot of the Appearance settings, with the colour themes, accent colour, background glow, button shape, poster corners and play bar, and a live preview.](/assets/images/docs/PC-Appearance-Dark.png)

### Two play bars

Keep the standard play bar, or switch to the Expressive one, with larger rounded controls. Either can be set from 75% to 125% of its normal size.

![Screenshot of the video player, paused, with the Expressive play bar.](/assets/images/docs/PC-ExpressiveBar-Dark.png)

### Discord

Show what you're watching or listening to on Discord, with the show and episode, or the song and artist. It is off by default. See the [privacy policy](PRIVACY.md) for exactly what is shared.

### Optional online posters

Turn on online metadata in Settings to fetch posters from AniList, Jikan (an unofficial MyAnimeList API) and TMDB, using your own TMDB key. Summaries, casts and artwork come from AniList and TMDB, and logos from TMDB. It is off by default and sends nothing until you switch it on. A cleaned-up folder or film name is sent, with a film's year and the app's language for TMDB, but never your files or their paths. Nothing is ever renamed. TMDB is the source for films. See the [privacy policy](PRIVACY.md).

![Screenshot of the Online metadata settings with AniList turned on.](/assets/images/docs/PC-OnlineMetadata-Dark.png)

## Everything from Screenbox

![Screenshot of the Screenbox Enhanced video player, paused, with its controls showing.](/assets/images/docs/PC-HeroPlayerPageVideo_Dark.png)

- Plays almost any format, through VLC
- Gesture support for seeking and changing volume
- Window resize hotkeys (number row `1`-`4`)
- YouTube-inspired hotkey layout
- Picture-in-picture mode
- Save the video frame as an image
- Chromecast support
- Browse and play media over the network

## Install

Screenbox Enhanced is not on the Microsoft Store. Install it from the [latest release](https://github.com/KayTwoOne/ScreenboxEnhanced/releases/latest) instead:

1. Under **Assets**, download `ScreenboxEnhancedSetup.exe` and open it.
2. If Windows says that it protected your PC, choose **More info**, then **Run anyway**. It says this about any program from a publisher it does not know yet.
3. Press **Install**. The first time, Windows asks for permission to run its own certificate tool, `certutil`.

From then on, new versions install from inside the app, in **Settings** under **Updates**. Version 1.5.1 and older cannot do that yet, so run the setup once to move up from them. [CHANGELOG.md](CHANGELOG.md) lists what changed in each version.

Setup needs a 64-bit PC with Windows 10 version 1903 or newer. Smart App Control on Windows 11 blocks programs like this one, with no way to allow a single app. Each file's SHA-256 is listed beside it on the release page, and you can also build the app from source, as described below.

### About the certificate

The app is signed with this project's own certificate rather than one from a certificate authority, which costs money every year. Windows has to be told once to trust it, and that is the only thing setup needs permission for. It goes under **Trusted People**, which lets Windows install apps signed with it and nothing else.

To remove the app, use **Settings > Apps** in Windows. To remove the certificate as well, open `certlm.msc`, go to **Trusted People > Certificates** and delete **KayTwoOne**.

## Contribute

Feel free to open an issue if you want to report a bug, give feedback, or ask a question. PRs are very welcome!

### For Contributors

- 📖 **[Contributing Guide](CONTRIBUTING.md)** - Complete guide for new contributors
- 🏗️ **[Project Structure](docs/PROJECT_STRUCTURE.md)** - Detailed codebase architecture overview

### Quick Start for Developers

1. **Prerequisites**: Visual Studio 2026 with UWP development workload
2. **Clone**: `git clone https://github.com/KayTwoOne/ScreenboxEnhanced.git`
3. **Build**: Open `Screenbox.slnx` and build the solution (Ctrl+Shift+B)
4. **Run**: Set platform to x64 and start debugging (F5)

See the [Contributing Guide](CONTRIBUTING.md) for detailed setup instructions.

## Translation

[![Crowdin](https://badges.crowdin.net/screenbox/localized.svg)](https://crowdin.com/project/screenbox)

Translations come from the original Screenbox project. Help translate it on [Crowdin](https://crowdin.com/project/screenbox)! Crowdin offers an intuitive UX for you to get started and is the recommended tool for localization. Translations are automatically synced to GitHub and published in the next minor update.

You can also translate the app locally without Crowdin. The project source language is English, United States. All localizable source files are in the `Screenbox\Strings\en-US` directory. Localizable file types are `.resw` and `.md`.

Make sure you have your translations in the appropriate folder under the `Screenbox\Strings` directory. We use a [IETF language tag](https://www.venea.net/web/culture_code) to name the folder that contains resources for that language (e.g. `fr-FR` for French (France), `es-ES` for Spanish (Spain)). Files in these folders are translated copies of the original resource files in `Screenbox\Strings\en-US`.

A typical workflow for translating resources:

1. Fork and clone this repo.
1. Create a folder for your language under `Screenbox\Strings` if there isn't one already.
1. Copy over any missing files from the `en-US` folder. 
1. Translate the `.resw` and `.md` files in the directory.
1. Once you're done, commit your changes, push to GitHub, and make a pull request.

---

<p align="center">
  <strong>Development Transparency</strong>
  <br><br>
  The player underneath is the work of Tung Huynh and the Screenbox contributors. Most of the code this fork adds was written with AI, under the direction of its maintainer, who decides what gets built, approves the designs and uses the app day to day.
  <br><br>
  <em>Each scored version has its results and known faults listed in <a href="SCORES.md">SCORES.md</a>.</em>
</p>
