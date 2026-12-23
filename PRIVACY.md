# Screenbox Enhanced - Privacy Policy

Screenbox Enhanced is a fork of [Screenbox](https://github.com/huynhsontung/Screenbox) by Tung Huynh. This policy covers builds published from this repository.

## Your media stays on your device
Your library, watch history, playback positions, custom titles and custom posters are stored locally on your device. None of it is uploaded anywhere.

## Telemetry
Screenbox Enhanced sends no crash reports, usage data or telemetry of any kind.

## Optional online metadata
Screenbox Enhanced can look up series titles, synopses, release years, genres, casts, logos and artwork online. **This is off by default, and the app makes no request to any metadata service until you turn on Settings > Libraries > Online metadata.**

When it is on, a lookup works as follows:

- **What is sent:** a search term built from a folder's name, cleaned of things like "Season 2" and release tags. For a bare season folder such as `Season 1`, the parent folder's name is used instead. A film that shares its folder with other films is searched for by its own title and year, taken from its file name and cleaned the same way. TMDB is also sent the app's language, so that it can answer in it. Full file names, folder paths, file contents and watch history are never sent.
- **Who receives it:** only the services you enable:
  - [AniList](https://anilist.co) (`graphql.anilist.co`)
  - [Jikan](https://jikan.moe), an unofficial MyAnimeList API (`api.jikan.moe`)
  - [TMDB](https://www.themoviedb.org) (`api.themoviedb.org`), which needs your own API key
- **Show and season pages** ask for the matched show by its number at AniList or TMDB when you open its folder, for its summary, seasons, cast, logo and artwork. For a show matched at AniList, TMDB is also searched by its name when you have TMDB on, as only TMDB has logos. The pictures load from the service's own image servers (`anilist.co` and `image.tmdb.org`). Details are kept on your device for up to 180 days, so a page opens without asking again each time.
- **Poster images** are downloaded over HTTPS from the address the service returns, and saved locally.
- **Your TMDB API key** is stored in the app's local settings on your device. It is sent only to TMDB, with a search or lookup or when you choose Test, and it is never logged.

Each service's own privacy policy governs what it does with the requests it receives. You can turn the feature off at any time. Already-downloaded posters, synopses, release years and genres stay on your device until you change or remove them. A lookup never renames your folders: the names you see are always your own.

## Optional Discord activity
Screenbox Enhanced can show what you are playing on Discord. **This is off by default, and nothing is sent until you turn on Settings > Discord > Show what I'm playing on Discord.**

When it is on, a small helper inside the app passes the activity to the Discord app running on your PC, and Discord shows it to your Discord friends:

- **What is shared:** the name of the show, film or song, the episode number, the episode title (you can hide it), whether it is playing or paused, and that you are browsing when nothing plays.
- **Artwork:** only a poster that came from AniList, Jikan, TMDB or an image link you pasted, and only while Show artwork is on. Your own files are never uploaded. Otherwise the Screenbox Enhanced icon shows.
- **Never shared:** file paths, your library and your watch history.

Discord's own privacy policy governs what Discord does with your activity. Turning the setting off clears it.

## Optional update check
**Settings > About > Check now** asks GitHub for the number of the newest version. **Check once a day does the same by itself, and is off by default.** The request goes to `api.github.com` and says only which app is asking. Nothing is downloaded until you press **Download and install**, which fetches the new version from `github.com` and checks it against the fingerprint GitHub lists before Windows installs it. GitHub's own privacy policy governs what it does with the request.

**What's new** in the side menu asks `api.github.com` for the release notes of the version you have, or of the newer one when you ask for them in Settings, so that request also says which version it is. The notes are kept on your device and asked for again after a day. Nothing is asked until you open it.

## Pasted image links
When you paste an image link into Edit folder, the app downloads the image from that address over HTTPS (and, if the link is a web page, the image that page points to) and saves it on your device as the folder's poster.

This product uses the TMDB API but is not endorsed or certified by TMDB.
