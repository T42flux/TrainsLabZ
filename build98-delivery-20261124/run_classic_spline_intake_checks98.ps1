param(
    [Parameter(Mandatory)] [string]$Runtime,
    [Parameter(Mandatory)] [string]$Assets,
    [Parameter(Mandatory)] [string]$Output,
    [ValidateSet('baseline','inbox','visible','prepared-visible','original-folders','typeahead-baseline','typeahead-identity-before','typeahead')] [string]$Case = 'baseline',
    [ValidateSet('center','left','right')] [string]$Slot = 'left',
    [string]$Fixture = "$PSScriptRoot/raw-classic-spline-fixture98-r3",
    [string]$ColdFrom,
    [switch]$CompileOnly
)

$ErrorActionPreference = 'Stop'
$runtimeRoot = (Resolve-Path -LiteralPath $Runtime).Path
$assetRoot = (Resolve-Path -LiteralPath $Assets).Path
$fixtureRoot = (Resolve-Path -LiteralPath $Fixture).Path
if (Test-Path -LiteralPath $Output) { throw "Use a fresh spline intake test directory: $Output" }
$receipts = (New-Item -ItemType Directory -Path $Output).FullName
$runner = Join-Path $receipts 'spline-probe.dll'
$warm = if ($ColdFrom) { (Resolve-Path -LiteralPath $ColdFrom).Path }
if ($warm -and ($Case -ne 'original-folders' -or -not (Test-Path -LiteralPath "$warm/surveyor-track.trk"))) {
    throw 'Cold reopen requires a warm original-folder fixture with a saved track bank.'
}
$source = if ($warm) {
    Join-Path $fixtureRoot 'Build98OriginalSplineColdWindow.generated.cs'
} elseif ($Case -eq 'original-folders') {
    Join-Path $fixtureRoot 'Build98OriginalSplineWindow.generated.cs'
} elseif ($Case -in 'visible','prepared-visible') {
    Join-Path $PSScriptRoot 'classic-spline-intake-window.generated.cs'
} elseif ($Case.StartsWith('typeahead')) {
    Join-Path $PSScriptRoot 'spline-palette-typeahead-window.generated.cs'
} else {
    Join-Path $PSScriptRoot 'Build98ClassicSplineInboxProbe.cs'
}
$dotnet = Join-Path $env:ProgramFiles 'dotnet/dotnet.exe'
$compiler = Join-Path $env:ProgramFiles 'dotnet/sdk/8.0.412/Roslyn/bincore/csc.dll'
$referencePack = Join-Path $env:ProgramFiles 'dotnet/packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0'
$references = @(
    Get-ChildItem -LiteralPath $referencePack -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
    Get-ChildItem -LiteralPath $runtimeRoot -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
)
[pscustomobject]@{
    runtime = Get-FileHash (Join-Path $runtimeRoot 'TrainzLab.dll')
    source = Get-FileHash $source
    fixture = Get-FileHash (Join-Path $fixtureRoot 'fixture.json')
    assets = $assetRoot
    case = $Case
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $receipts 'candidate.json')
& $dotnet $compiler -nologo -noconfig -target:exe -langversion:12.0 -nullable:enable "-out:$runner" $references $source *> (Join-Path $receipts 'build.log')
if ($LASTEXITCODE -ne 0) { throw "Spline intake test compile failed. See $receipts/build.log" }
if ($CompileOnly) {
    Write-Output "PASS $Case compile"
    return
}
$env:PATH = "$(Join-Path $runtimeRoot 'runtimes/win-x64/native');$env:PATH"
$env:BUILD93_PAYLOAD = $runtimeRoot
$env:B98_SPLINE_STOCK = $assetRoot
$env:B98_SPLINE_FIXTURE = $fixtureRoot
$env:B98_SPLINE_CASE = $Case
$env:B98_SPLINE_PREPARED_CONTROL = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'r705-public-vehicle-source-cli/mixed-folder')).Path
$env:B98_SCENERY_ASSETS = $assetRoot
$env:B98_SCENERY_FIXTURE = $fixtureRoot
$env:B98_SCENERY_CASE = $Case
$env:B98_SCENERY_STATE = if ($warm) { (Resolve-Path -LiteralPath "$warm/state").Path } else { $null }
$env:B98_SPLINE_COLD_FROM = $warm
$env:B98_FUNCTIONAL_WINDOW_SLOT = $Slot
$env:TRAINZLAB_GAMEPLAY_BACKEND = 'csharp'
$env:ALSOFT_DRIVERS = 'null'
$run = @('exec', '--runtimeconfig', (Join-Path $runtimeRoot 'TrainzLab.runtimeconfig.json'),
    '--depsfile', (Join-Path $runtimeRoot 'TrainzLab.deps.json'), $runner, $runtimeRoot, $receipts)
& $dotnet @run *> (Join-Path $receipts 'run.log')
if ($LASTEXITCODE -ne 0) { throw "Spline intake check $Case failed. See $receipts/run.log" }
Write-Output "PASS $Case"
