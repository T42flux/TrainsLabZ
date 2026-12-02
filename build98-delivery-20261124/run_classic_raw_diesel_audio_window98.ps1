param(
    [Parameter(Mandatory)] [string]$Runtime,
    [Parameter(Mandatory)] [string]$Output,
    [ValidateSet('center','left','right')] [string]$Slot = 'left',
    [string]$Fixture = "$PSScriptRoot/r734-authored-raw-diesel-audio-playback-fixture",
    [string]$Probe = "$PSScriptRoot/classic-raw-diesel-audio-window.generated.cs",
    [switch]$CompileOnly
)

$ErrorActionPreference = 'Stop'
$runtimeRoot = (Resolve-Path -LiteralPath $Runtime).Path
$assetRoot = Join-Path $runtimeRoot 'TrainzResources'
$fixtureRoot = (Resolve-Path -LiteralPath $Fixture).Path
if (Test-Path -LiteralPath $Output) { throw "Use a fresh diesel audio test directory: $Output" }
$receipts = (New-Item -ItemType Directory -Path $Output).FullName
$runner = Join-Path $receipts 'diesel-audio-probe.dll'
$dotnet = Join-Path $env:ProgramFiles 'dotnet/dotnet.exe'
$compiler = Join-Path $env:ProgramFiles 'dotnet/sdk/8.0.412/Roslyn/bincore/csc.dll'
$referencePack = Join-Path $env:ProgramFiles 'dotnet/packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0'
$references = @(
    Get-ChildItem -LiteralPath $referencePack -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
    Get-ChildItem -LiteralPath $runtimeRoot -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
)
[pscustomobject]@{
    runtime = Get-FileHash -LiteralPath (Join-Path $runtimeRoot 'TrainzLab.dll')
    stage = Get-FileHash -LiteralPath (Join-Path $runtimeRoot 'package-manifest.json')
    source = Get-FileHash -LiteralPath $Probe
    fixture = Get-FileHash -LiteralPath (Join-Path $fixtureRoot 'fixture.json')
    assets = $assetRoot
    slot = $Slot
    audioDriver = 'null'
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $receipts 'candidate.json')
& $dotnet $compiler -nologo -noconfig -target:exe -langversion:12.0 -nullable:enable "-out:$runner" $references $Probe *> (Join-Path $receipts 'build.log')
if ($LASTEXITCODE -ne 0) { throw "Diesel audio test compile failed. See $receipts/build.log" }
if ($CompileOnly) { return }

$env:PATH = "$(Join-Path $runtimeRoot 'runtimes/win-x64/native');$env:PATH"
$env:BUILD93_PAYLOAD = $runtimeRoot
$env:B98_SCENERY_ASSETS = $assetRoot
$env:B98_DIESEL_AUDIO_RAW_FIXTURE = $fixtureRoot
$env:B98_SCENERY_CASE = 'diesel-cdp2'
$env:B98_SCENERY_STATE = $null
$env:B98_FUNCTIONAL_WINDOW_SLOT = $Slot
$env:TRAINZLAB_GAMEPLAY_BACKEND = 'csharp'
$env:ALSOFT_DRIVERS = 'null'
& $dotnet exec --runtimeconfig (Join-Path $runtimeRoot 'TrainzLab.runtimeconfig.json') --depsfile (Join-Path $runtimeRoot 'TrainzLab.deps.json') $runner $runtimeRoot $receipts *> (Join-Path $receipts 'run.log')
if ($LASTEXITCODE -ne 0) { throw "Diesel audio window failed. See $receipts/run.log" }
Write-Output 'PASS diesel audio window'
