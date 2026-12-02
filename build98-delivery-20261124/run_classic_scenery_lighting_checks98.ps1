param(
    [Parameter(Mandatory)] [string]$Runtime,
    [Parameter(Mandatory)] [string]$Assets,
    [Parameter(Mandatory)] [string]$Output,
    [ValidateSet('baseline','inbox','pixels-baseline','pixels','window')] [string]$Case = 'baseline',
    [string]$Fixture = "$PSScriptRoot/raw-classic-scenery-lighting-fixture98-r2",
    [string]$ReferencePixels = "$PSScriptRoot/r721-classic-scenery-lighting-pixels-r2/lighting-pixels.json"
)

$ErrorActionPreference = 'Stop'
$runtimeRoot = (Resolve-Path -LiteralPath $Runtime).Path
$assetRoot = (Resolve-Path -LiteralPath $Assets).Path
$fixtureRoot = (Resolve-Path -LiteralPath $Fixture).Path
if (Test-Path -LiteralPath $Output) { throw "Use a fresh scenery lighting test directory: $Output" }
$receipts = (New-Item -ItemType Directory -Path $Output).FullName
$runner = Join-Path $receipts 'lighting-probe.dll'
$filename = switch ($Case) {
    'pixels-baseline' { 'classic-scenery-lighting-pixels.generated.cs' }
    'pixels' { 'classic-scenery-lighting-pixels.generated.cs' }
    'window' { 'classic-scenery-lighting-window.generated.cs' }
    default { 'Build98ClassicSceneryLightingInboxProbe.cs' }
}
$source = Join-Path $PSScriptRoot $filename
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
if ($LASTEXITCODE -ne 0) { throw "Scenery lighting test compile failed. See $receipts/build.log" }
$env:PATH = "$(Join-Path $runtimeRoot 'runtimes/win-x64/native');$env:PATH"
$env:BUILD93_PAYLOAD = $runtimeRoot
$env:B98_LIGHTING_STOCK = $assetRoot
$env:B98_LIGHTING_FIXTURE = $fixtureRoot
$env:B98_LIGHTING_CASE = $Case
if ($Case -eq 'pixels') { $env:B98_LIGHTING_REFERENCE_PIXELS = (Resolve-Path -LiteralPath $ReferencePixels).Path }
else { $env:B98_LIGHTING_REFERENCE_PIXELS = $null }
$env:B98_SCENERY_ASSETS = $assetRoot
$env:B98_SCENERY_FIXTURE = $fixtureRoot
$env:B98_SCENERY_CASE = $Case
$env:B98_SCENERY_STATE = $null
$env:B98_FUNCTIONAL_WINDOW_SLOT = 'left'
$env:TRAINZLAB_GAMEPLAY_BACKEND = 'csharp'
$env:ALSOFT_DRIVERS = 'null'
$run = @('exec', '--runtimeconfig', (Join-Path $runtimeRoot 'TrainzLab.runtimeconfig.json'),
    '--depsfile', (Join-Path $runtimeRoot 'TrainzLab.deps.json'), $runner, $runtimeRoot, $receipts)
& $dotnet @run *> (Join-Path $receipts 'run.log')
if ($LASTEXITCODE -ne 0) { throw "Scenery lighting check $Case failed. See $receipts/run.log" }
Write-Output "PASS $Case"
