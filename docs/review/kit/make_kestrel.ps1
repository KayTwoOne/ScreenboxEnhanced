# One invented show for the usability tasks: Kestrel Road, 2 seasons x 6 episodes of 8 minutes, two audio languages
# and two subtitle tracks, chapters with an Opening.
param([string] $Media = 'D:\ScreenboxReviewMedia')
$ErrorActionPreference = 'Continue'
$w = "$Media\_work"; New-Item -ItemType Directory -Force $w | Out-Null
$dest = "$Media\large\Shows\Kestrel Road"
function Srt($name, $text) {
    $lines = for ($i = 0; $i -lt 48; $i++) {
        $s = [TimeSpan]::FromSeconds($i * 10); $e = [TimeSpan]::FromSeconds($i * 10 + 7)
        "$($i + 1)`n{0:hh\:mm\:ss\,fff} --> {1:hh\:mm\:ss\,fff}`n$text $($i + 1)`n" -f $s, $e
    }
    Set-Content -Path "$w\$name" -Value ($lines -join "`n") -Encoding utf8
}
Srt 'kr-en.srt' 'Line'
Srt 'kr-signs.srt' 'SIGN'
Set-Content "$w\kr-ch.txt" ";FFMETADATA1`n[CHAPTER]`nTIMEBASE=1/1000`nSTART=0`nEND=60000`ntitle=Opening`n[CHAPTER]`nTIMEBASE=1/1000`nSTART=60000`nEND=420000`ntitle=Part A`n[CHAPTER]`nTIMEBASE=1/1000`nSTART=420000`nEND=480000`ntitle=Ending" -Encoding ascii
$base = "$w\kestrel.mkv"
ffmpeg -y -loglevel error -f lavfi -i "testsrc2=size=640x360:rate=24:duration=480" -f lavfi -i "sine=frequency=440:duration=480" -f lavfi -i "sine=frequency=660:duration=480" `
    -i "$w\kr-en.srt" -i "$w\kr-signs.srt" -i "$w\kr-ch.txt" -map 0:v -map 1:a -map 2:a -map 3:s -map 4:s -map_metadata 5 -map_chapters 5 `
    -c:v libx264 -preset veryfast -crf 34 -pix_fmt yuv420p -c:a aac -b:a 32k -c:s srt `
    -metadata:s:a:0 language=jpn -metadata:s:a:0 title="Japanese" -metadata:s:a:1 language=eng -metadata:s:a:1 title="English" `
    -metadata:s:s:0 language=eng -metadata:s:s:0 title="Full" -metadata:s:s:1 language=eng -metadata:s:s:1 title="Signs" $base
foreach ($season in 1, 2) {
    New-Item -ItemType Directory -Force "$dest\Season $season" | Out-Null
    foreach ($ep in 1..6) { Copy-Item $base "$dest\Season $season\Kestrel Road - S0$($season)E0$ep.mkv" -Force }
}
"made " + (Get-ChildItem $dest -Recurse -File).Count + " episodes, " + ('{0:n1}' -f ((Get-Item $base).Length / 1MB)) + " MB each"
