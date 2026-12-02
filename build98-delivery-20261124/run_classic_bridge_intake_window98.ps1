param(
    [Parameter(Mandatory)] [string]$Runtime,
    [Parameter(Mandatory)] [string]$Assets,
    [Parameter(Mandatory)] [string]$Output,
    [Parameter(Mandatory)] [string]$Source,
    [ValidateSet('loose', 'cdp2', 'inbox')] [string]$Case = 'loose',
    [ValidateSet('left', 'center', 'right')] [string]$Slot = 'left',
    [string]$Fixture = "$PSScriptRoot/r722-authored-classic-bridge-fixture",
    [switch]$CompileOnly
)

$ErrorActionPreference = 'Stop'
$runtimeRoot = (Resolve-Path -LiteralPath $Runtime).Path
$assetRoot = (Resolve-Path -LiteralPath $Assets).Path
$fixtureRoot = (Resolve-Path -LiteralPath $Fixture).Path
$probeSource = (Resolve-Path -LiteralPath $Source).Path
if (Test-Path -LiteralPath $Output) { throw "Use a fresh bridge intake test directory: $Output" }
$receipt = (New-Item -ItemType Directory -Path $Output).FullName
$runner = Join-Path $receipt 'bridge-probe.dll'
$dotnet = Join-Path $env:ProgramFiles 'dotnet/dotnet.exe'
$compiler = Join-Path $env:ProgramFiles 'dotnet/sdk/8.0.412/Roslyn/bincore/csc.dll'
$referencePack = Join-Path $env:ProgramFiles 'dotnet/packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0'
$references = @(
    Get-ChildItem -LiteralPath $referencePack -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
    Get-ChildItem -LiteralPath $runtimeRoot -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
)
[pscustomobject]@{
    runtime = Get-FileHash (Join-Path $runtimeRoot 'TrainzLab.dll')
    source = Get-FileHash $probeSource
    fixture = Get-FileHash (Join-Path $fixtureRoot 'fixture.json')
    assets = $assetRoot
    case = $Case
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $receipt 'candidate.json')
& $dotnet $compiler -nologo -noconfig -target:exe -langversion:12.0 -nullable:enable "-out:$runner" $references $probeSource *> (Join-Path $receipt 'build.log')
if ($LASTEXITCODE -ne 0) { throw "Bridge intake check failed to compile. See $receipt/build.log" }
if ($CompileOnly) { Write-Output "PASS $Case compile"; return }

$env:PATH = "$(Join-Path $runtimeRoot 'runtimes/win-x64/native');$env:PATH"
$env:BUILD93_PAYLOAD = $runtimeRoot
$env:B98_SCENERY_ASSETS = $assetRoot
$env:B98_SCENERY_FIXTURE = $fixtureRoot
$env:B98_SCENERY_CASE = $Case
$env:B98_SCENERY_STATE = $null
$env:B98_FUNCTIONAL_WINDOW_SLOT = $Slot
$env:TRAINZLAB_GAMEPLAY_BACKEND = 'csharp'
$env:ALSOFT_DRIVERS = 'null'
& $dotnet exec --runtimeconfig (Join-Path $runtimeRoot 'TrainzLab.runtimeconfig.json') --depsfile (Join-Path $runtimeRoot 'TrainzLab.deps.json') $runner $runtimeRoot $receipt *> (Join-Path $receipt 'run.log')
if ($LASTEXITCODE -ne 0) { throw "Bridge intake check $Case failed. See $receipt/run.log" }
Write-Output "PASS $Case"
