# Draft issue for huynhsontung/Screenbox

**Title:** App closes about 2 s after opening an MKV whose chapters start after the end of the media

## What happens

Opening an MKV whose chapter table has a chapter starting after the media's end closes Screenbox about 0.5 to 2.5 s later. There is no error message. The process exits with `0xC000027B` (a stowed exception).

Tested on Screenbox 0.22.0.0 from the Microsoft Store, on Windows 11 (build 26200). Removing the chapters with `ffmpeg -map_chapters -1` makes the same file play normally.

## Steps to reproduce

1. Save this as `ch.txt`:

   ```
   ;FFMETADATA1
   [CHAPTER]
   TIMEBASE=1/1000
   START=0
   END=100000
   title=Scene 1
   [CHAPTER]
   TIMEBASE=1/1000
   START=100000
   END=440000
   title=Scene 2
   [CHAPTER]
   TIMEBASE=1/1000
   START=440000
   END=780000
   title=Scene 3
   [CHAPTER]
   TIMEBASE=1/1000
   START=780000
   END=780000
   title=Scene 4
   ```

2. Make a 5 s test file with those chapters:

   ```
   ffmpeg -f lavfi -i testsrc2=size=640x360:rate=24:d=5 -i ch.txt -map 0 -map_chapters 1 -c:v libx264 test.mkv
   ```

3. Open `test.mkv` in Screenbox. It closes within about 2.5 s.

## Cause

Found in a fork with the same code path, by logging the stack at the moment the exception is thrown:

```
ABI.Windows.Media.Core.IMediaCueMethods.set_Duration(IObjectReference, TimeSpan)
Screenbox.Core.Playback.PlaybackChapterList.<>c.<Load>b__4_0(ChapterDescription c)
Screenbox.Core.Playback.PlaybackChapterList.Load(IMediaPlayer)
Screenbox.Core.ViewModels.SeekBarViewModel.UpdateChapters(PlaybackChapterList)
Screenbox.Core.ViewModels.SeekBarViewModel.<>c__DisplayClass71_0.<OnNaturalDurationChanged>b__0()
ABI.Windows.System.DispatcherQueueHandler.Do_Abi_Invoke(IntPtr)
System.ArgumentException: The parameter is incorrect. (0x80070057)
```

The steps:
1. LibVLC gives each chapter the next chapter's start minus its own start, and gives the last chapter the media's length minus its start. When the last chapter starts after the end, its duration is negative.
2. `PlaybackChapterList.Load` copies that into `ChapterCue.Duration`, and Windows rejects a negative `TimeSpan` with `E_INVALIDARG`.
3. The exception escapes a `DispatcherQueue` callback, so the process fails fast. Neither `Application.UnhandledException` nor `CoreApplication.UnhandledErrorDetected` is raised, which is why nothing is logged.

## Suggested fix

Clean the table in `PlaybackChapterList.Load` before creating any `ChapterCue`:
- Sort by start.
- Drop chapters that start at or after the media length.
- End each chapter at the next chapter's start or at the media length, whichever comes first.
- Drop any chapter left with no length.

`VlcMediaPlayer` looks up the current chapter by LibVLC's index into the list, so it then needs to map that index to the kept chapter. Storing LibVLC's index in `ChapterCue.Id` works. Guarding `ChapterProgressBar` against negative widths is also worth doing.

The fork's fix and its tests, including a randomised test over 20,000 chapter tables, are in [the fork's fix commit, link to add].
