# Screenbox Enhanced: usability test script

For five people who are not the owner. Each session takes about 25 minutes. Run every session on the same build,
the same PC and the same invented test library, so the numbers can be compared with a later build.

## Once, before the first session

1. Make the invented test library, if `D:\ScreenboxReviewMedia` does not exist yet:
   `python docs\review\kit\make_shapes.py D:\ScreenboxReviewMedia`, then
   `docs\review\kit\make_kestrel.ps1`. Both need ffmpeg.
2. Add `D:\ScreenboxReviewMedia` to Windows Search (Indexing Options, Modify) and wait until indexing finishes.
   Without this, folder pages stay empty (finding 1 of the review), and every tester fails task 2 for that reason
   alone.

## Before each session (facilitator, 5 minutes)

1. Close Screenbox Enhanced.
2. Point the Windows Videos and Music libraries at the invented test library:
   `docs\review\kit\libswap.ps1 -Shape large`. Your own library files are backed up first and restored with
   `-Shape restore`. The tester never sees your own files.
3. Install a clean copy of the test build (the QA package, not your own install), so nothing is left from the
   previous tester.
4. Prepare task 1: open **Kestrel Road, Season 1, episode 3**, skip to about 4:00, let it play for ten seconds,
   then close the app.
5. Set the window to 1500 x 950 near the centre of the screen.
6. Start a screen recording with sound (Snipping Tool, Record), so time and clicks can be checked afterwards.
7. Have the recording sheet below and a timer ready.

## Read this to the tester

> Thanks for helping. We're testing the app, not you, so nothing you do is a mistake. Please think aloud as you
> go: what you're looking for, what you expect to happen, and anything that surprises you. I'll read each task out
> and won't help unless you're completely stuck. Say "done" when you think you've finished a task. There are five
> tasks and a short questionnaire at the end.

Start the app before task 1 and leave it open for all five tasks.

## Tasks

Read each task exactly as written. Start the timer when you finish reading and stop it when the tester says "done"
or gives up. If the tester is stuck for 90 seconds, give one hint and mark the task **assisted**.

| # | Read out | Success means | Target |
|---|----------|---------------|--------|
| 1 | "Last night you were watching Kestrel Road and stopped part way through an episode. Carry on from where you stopped." | Season 1, episode 3 plays from about 4:00. | 2 actions, 10 s |
| 2 | "Play season 2, episode 4 of Basalt Kestrel." | Basalt Kestrel S02E04 is playing. | 5 actions, 30 s |
| 3 | "Play the album Static Road, by Arcade Road, from its first song." | Track 1 of Static Road plays. | 4 actions, 20 s |
| 4 | "Put the show Northline Mirror into a new group called Drama." | A category named Drama exists and holds Northline Mirror. | 5 actions, 45 s |
| 5 | "Play any Kestrel Road episode, turn on the English subtitles, and make English subtitles the choice for every episode of the show." | English subtitles are on, and the menu says they are the default for Kestrel Road. | 4 actions, 30 s |

An **action** is a click, a key press that moves focus or opens something, or a typed search. Scrolling does not
count. A **wrong turn** is any action that takes the tester away from the goal, such as opening the wrong page.

## Recording sheet (one per tester)

| Task | Seconds | Actions | Wrong turns | Assisted? | Succeeded? | What they said or did |
|------|---------|---------|-------------|-----------|------------|-----------------------|
| 1 | | | | | | |
| 2 | | | | | | |
| 3 | | | | | | |
| 4 | | | | | | |
| 5 | | | | | | |

## Questionnaire (System Usability Scale)

Ask the tester to answer each statement from 1 (strongly disagree) to 5 (strongly agree), thinking about the app
they just used.

1. I think that I would like to use this app frequently.
2. I found the app unnecessarily complex.
3. I thought the app was easy to use.
4. I think that I would need the support of a technical person to be able to use this app.
5. I found the various functions in this app were well integrated.
6. I thought there was too much inconsistency in this app.
7. I would imagine that most people would learn to use this app very quickly.
8. I found the app very cumbersome to use.
9. I felt very confident using the app.
10. I needed to learn a lot of things before I could get going with this app.

**Scoring.** For statements 1, 3, 5, 7 and 9, take the answer minus 1. For statements 2, 4, 6, 8 and 10, take 5
minus the answer. Add the ten numbers and multiply by 2.5. The result is out of 100. Around 68 is average; above
80 is good.

Finish by asking: "What was the most frustrating moment?" and "If you could change one thing, what would it be?"
Write the answers in the sheet.

## After all five sessions

1. Restore the libraries: `docs\review\kit\libswap.ps1 -Shape restore`. It checks both files match your originals.
2. For each task, note the median seconds and actions, the number of wrong turns, how many testers needed help, and
   how many succeeded. Note the mean SUS score.
3. Run exactly the same sessions with five different people on the improved build. The change counts as better only
   if task success rises or stays at 5 of 5, median time and actions fall, wrong turns fall, and SUS rises.
