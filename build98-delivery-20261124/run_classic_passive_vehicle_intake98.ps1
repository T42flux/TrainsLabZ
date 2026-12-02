param(
    [Parameter(Mandatory)] [string]$Runtime,
    [Parameter(Mandatory)] [string]$Output,
    [ValidateSet('baseline','inbox','visible','prepared-visible','materials-visible','diesel-folder','diesel-cdp2','resource-queue-visible','bulk-product-visible','animated-bogie-visible')] [string]$Case = 'baseline',
    [ValidateSet('center','left','right')] [string]$Slot = 'left',
    [string]$Fixture = "$PSScriptRoot/raw-classic-passive-wagon-fixture98-r5",
    [string]$MaterialsFixture = "$PSScriptRoot/r727-authored-raw-vehicle-material-fixture",
    [string]$DieselFixture = "$PSScriptRoot/r729-authored-raw-basic-diesel-fixture",
    [string]$ResourceQueueFixture = "$PSScriptRoot/r731-authored-raw-resource-queue-fixture",
    [string]$AnimatedBogieFixture = "$PSScriptRoot/animated-bogie-fixture98-powered",
    [switch]$CompileOnly
)

$ErrorActionPreference = 'Stop'
$runtimeRoot = (Resolve-Path -LiteralPath $Runtime).Path
$assetRoot = Join-Path $runtimeRoot 'TrainzResources'
$fixtureRoot = (Resolve-Path -LiteralPath $Fixture).Path
if (Test-Path -LiteralPath $Output) { throw "Use a fresh wagon test directory: $Output" }
$receipts = (New-Item -ItemType Directory -Path $Output).FullName
$runner = Join-Path $receipts 'wagon-probe.dll'
$source = if ($Case -eq 'animated-bogie-visible') {
    Join-Path $PSScriptRoot 'classic-raw-animated-bogie-window.generated.cs'
} elseif ($Case -eq 'resource-queue-visible') {
    Join-Path $PSScriptRoot 'classic-raw-resource-queue-window.generated.cs'
} elseif ($Case -eq 'bulk-product-visible') {
    Join-Path $PSScriptRoot 'classic-bulk-product-window.generated.cs'
} elseif ($Case -in 'diesel-folder','diesel-cdp2') {
    Join-Path $PSScriptRoot 'classic-raw-basic-diesel-window.generated.cs'
} elseif ($Case -eq 'materials-visible') {
    Join-Path $PSScriptRoot 'classic-passive-vehicle-materials-window.generated.cs'
} elseif ($Case -in 'visible','prepared-visible') {
    Join-Path $PSScriptRoot 'classic-passive-vehicle-intake-window.generated.cs'
} else {
    Join-Path $PSScriptRoot 'Build98ClassicPassiveVehicleInboxProbe.cs'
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
    materialsFixture = if ($Case -eq 'materials-visible') { Get-FileHash (Join-Path $MaterialsFixture 'fixture.json') }
    dieselFixture = if ($Case -in 'diesel-folder','diesel-cdp2') { Get-FileHash (Join-Path $DieselFixture 'fixture.json') }
    resourceQueueFixture = if ($Case -in 'resource-queue-visible','bulk-product-visible') { Get-FileHash (Join-Path $ResourceQueueFixture 'fixture.json') }
    animatedBogieFixture = if ($Case -eq 'animated-bogie-visible') { Get-FileHash (Join-Path $AnimatedBogieFixture 'fixture.json') }
    assets = $assetRoot
    case = $Case
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $receipts 'candidate.json')
& $dotnet $compiler -nologo -noconfig -target:exe -langversion:12.0 -nullable:enable "-out:$runner" $references $source *> (Join-Path $receipts 'build.log')
if ($LASTEXITCODE -ne 0) { throw "Wagon intake test compile failed. See $receipts/build.log" }
if ($CompileOnly) { return }

$env:PATH = "$(Join-Path $runtimeRoot 'runtimes/win-x64/native');$env:PATH"
$env:BUILD93_PAYLOAD = $runtimeRoot
$env:B98_WAGON_ASSETS = $assetRoot
$env:B98_WAGON_FIXTURE = $fixtureRoot
$env:B98_WAGON_CASE = $Case
$env:B98_WAGON_MATERIAL_FIXTURE = $MaterialsFixture
$env:B98_DIESEL_RAW_FIXTURE = $DieselFixture
$env:B98_RESOURCE_QUEUE_RAW_FIXTURE = $ResourceQueueFixture
$env:B98_ANIMATED_BOGIE_FIXTURE = $AnimatedBogieFixture
$env:B98_SCENERY_ASSETS = $assetRoot
$env:B98_SCENERY_FIXTURE = $fixtureRoot
$env:B98_SCENERY_CASE = $Case
$env:B98_SCENERY_STATE = $null
$env:B98_FUNCTIONAL_WINDOW_SLOT = $Slot
$env:TRAINZLAB_GAMEPLAY_BACKEND = 'csharp'
$env:ALSOFT_DRIVERS = 'null'
& $dotnet exec --runtimeconfig (Join-Path $runtimeRoot 'TrainzLab.runtimeconfig.json') --depsfile (Join-Path $runtimeRoot 'TrainzLab.deps.json') $runner $runtimeRoot $receipts *> (Join-Path $receipts 'run.log')
if ($LASTEXITCODE -ne 0) { throw "Wagon test $Case failed. See $receipts/run.log" }
Write-Output "PASS $Case"
