<#
.SYNOPSIS
    Builds ScreenboxEnhancedSetup.exe around a finished release package.

.PARAMETER PayloadDir
    The folder a release build makes: one .msix, one .cer and Dependencies\x64.

.PARAMETER Out
    Where the file goes. The working files go in a folder named work beside it.

.PARAMETER Thumbprint
    Signs the file with this certificate, with a timestamp. Left out, the file is not signed.
#>
[CmdletBinding()]
param (
    [Parameter(Mandatory = $true)][string]$PayloadDir,
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Thumbprint
)

$ErrorActionPreference = 'Stop'
$PayloadDir = (Resolve-Path -LiteralPath $PayloadDir).ProviderPath
$Out = (New-Item -ItemType Directory -Force -Path $Out).FullName
$kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'MSBuild was not found.' }

# The file's own version is the package's.
$package = Get-ChildItem -LiteralPath $PayloadDir -Filter *.msix | Select-Object -First 1
if (-not $package) { throw "There is no .msix in $PayloadDir" }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($package.FullName)
try {
    $reader = New-Object IO.StreamReader $zip.GetEntry('AppxManifest.xml').Open()
    $version = ([xml]$reader.ReadToEnd()).Package.Identity.Version
}
finally { $zip.Dispose() }

function Invoke-SetupBuild([string]$To, [string]$Name, [string]$Tests) {
    $work = (Join-Path $Out "work\$Name").Replace('\', '/') + '/'
    & $msbuild (Join-Path $PSScriptRoot 'Screenbox.Setup.csproj') -restore -nologo -nodeReuse:false -v:minimal -t:Rebuild `
        -p:Configuration=Release -p:Platform=x64 "-p:PayloadDir=$PayloadDir" "-p:Version=$version" "-p:SetupTests=$Tests" `
        "-p:BaseIntermediateOutputPath=$work" "-p:OutDir=$($To.Replace('\', '/'))/" | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "The $Name build failed." }
}

# The same code with the test switches, to prove this payload before it is wrapped.
$testDir = Join-Path $Out 'work\tested'
Invoke-SetupBuild $testDir 'test' 'true'
$test = Start-Process (Join-Path $testDir 'ScreenboxEnhancedSetup.exe') -ArgumentList '--selftest' -Wait -PassThru -RedirectStandardOutput (Join-Path $Out 'work\selftest.txt')
Get-Content (Join-Path $Out 'work\selftest.txt')
if ($test.ExitCode -ne 0) { throw 'The self test failed.' }

Invoke-SetupBuild $Out 'release' 'false'
$file = Get-Item (Join-Path $Out 'ScreenboxEnhancedSetup.exe')

if ($Thumbprint) {
    $signtool = Get-ChildItem $kits -Directory -Filter '10.*' | Sort-Object { [version]$_.Name } -Descending |
        ForEach-Object { Join-Path $_.FullName 'x64\signtool.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $signtool) { throw 'signtool was not found.' }
    & $signtool sign /sha1 $Thumbprint /fd SHA256 /td SHA256 /tr http://timestamp.digicert.com $file.FullName | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Signing failed.' }
    $file.Refresh()
}

"File    $($file.FullName)"
"Bytes   $($file.Length)"
"SHA256  $((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash)"
