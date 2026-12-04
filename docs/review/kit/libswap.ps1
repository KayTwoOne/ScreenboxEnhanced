# Points the Windows Videos and Music libraries at an invented test library, or puts the owner's own files back exactly.
# The owner's two library files are backed up once, outside the repository, with their hashes, before anything changes.
param(
    [Parameter(Mandatory)] [ValidateSet('large', 'empty', 'mixed', 'restore', 'status')] [string] $Shape,
    [string] $Media = 'D:\ScreenboxReviewMedia')
$ErrorActionPreference = 'Stop'
$libs = "$env:APPDATA\Microsoft\Windows\Libraries"
$backup = "$env:LOCALAPPDATA\ScreenboxReview\lib-backup"
$layouts = @{
    large = @{ Videos = @("$Media\large\Shows", "$Media\large\Films"); Music = @("$Media\large\Music") }
    empty = @{ Videos = @("$Media\empty\Videos"); Music = @("$Media\empty\Music") }
    mixed = @{ Videos = @("$Media\mixed\Media"); Music = @("$Media\mixed\Media") }
}
$names = 'Videos.library-ms', 'Music.library-ms'

if (-not (Test-Path "$backup\hashes.txt")) {
    New-Item -ItemType Directory -Force $backup | Out-Null
    foreach ($n in $names) { Copy-Item "$libs\$n" "$backup\$n" }
    $names | ForEach-Object { "$_ " + (Get-FileHash "$backup\$_").Hash } | Set-Content "$backup\hashes.txt"
    "backed up both library files to $backup"
}
$expected = @{}; Get-Content "$backup\hashes.txt" | ForEach-Object { $p = $_ -split ' '; $expected[$p[0]] = $p[1] }

if ($Shape -eq 'status') {
    foreach ($n in $names) { "$n matches the owner's original: " + ((Get-FileHash "$libs\$n").Hash -eq $expected[$n]) }
    return
}
# Any running Screenbox would otherwise rescan its library against the test folders.
Get-Process Screenbox -EA 0 | Stop-Process -Force

if ($Shape -eq 'restore') {
    foreach ($n in $names) {
        Copy-Item "$backup\$n" "$libs\$n" -Force
        $ok = (Get-FileHash "$libs\$n").Hash -eq $expected[$n]
        "$n restored, identical to the original: $ok"
        if (-not $ok) { throw "$n does not match its backup" }
    }
    return
}
foreach ($kind in 'Videos', 'Music') {
    $n = "$kind.library-ms"
    $xml = [System.IO.File]::ReadAllText("$backup\$n")
    $first = $true
    $entries = ($layouts[$Shape][$kind] | ForEach-Object {
        $default = if ($first) { '<isDefaultSaveLocation>true</isDefaultSaveLocation><isDefaultNonOwnerSaveLocation>true</isDefaultNonOwnerSaveLocation>' } else { '' }
        $first = $false
        "<searchConnectorDescription>$default<isSupported>true</isSupported><simpleLocation><url>$_</url></simpleLocation></searchConnectorDescription>"
    }) -join ''
    $xml = [regex]::Replace($xml, '(?s)<searchConnectorDescriptionList>.*</searchConnectorDescriptionList>', "<searchConnectorDescriptionList>$entries</searchConnectorDescriptionList>")
    [System.IO.File]::WriteAllText("$libs\$n", $xml, (New-Object System.Text.UTF8Encoding $false))
    "$kind -> $Shape ($($layouts[$Shape][$kind].Count) location(s))"
}
