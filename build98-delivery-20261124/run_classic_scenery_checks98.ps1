param(
    [Parameter(Mandatory)] [string]$Runtime,
    [Parameter(Mandatory)] [string]$Assets,
    [Parameter(Mandatory)] [string]$Output,
    [ValidateSet('baseline','inbox','visible','prepared-visible','remove-ui')] [string]$Case = 'baseline',
    [string]$Fixture = '',
    [string]$Refusals = ''
)

$ErrorActionPreference = 'Stop'
$runtimeRoot = (Resolve-Path -LiteralPath $Runtime).Path
$assetRoot = (Resolve-Path -LiteralPath $Assets).Path
if (Test-Path -LiteralPath $Output) { throw "Use a fresh scenery test directory: $Output" }
$receipts = (New-Item -ItemType Directory -Path $Output).FullName
$runner = Join-Path $receipts 'probe.dll'
$visible = $Case -in 'visible','prepared-visible','remove-ui'
if (!$Fixture) { $Fixture = Join-Path $PSScriptRoot 'raw-static-scenery-fixture98-r2' }
if (!$Refusals) { $Refusals = Join-Path $PSScriptRoot 'raw-static-scenery-fixture98-r2-refusals' }
$Fixture = (Resolve-Path -LiteralPath $Fixture).Path
$source = Join-Path $PSScriptRoot $(if ($visible) { 'raw-static-scenery-window.generated.cs' } else { 'Build98ClassicSceneryInboxProbe.cs' })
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
    fixture = Get-FileHash (Join-Path $Fixture 'fixture.json')
    assets = $assetRoot
    case = $Case
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $receipts 'candidate.json')
& $dotnet $compiler -nologo -noconfig -target:exe -langversion:12.0 -nullable:enable "-out:$runner" $references $source *> (Join-Path $receipts 'build.log')
if ($LASTEXITCODE -ne 0) { throw "Scenery test compile failed. See $receipts/build.log" }
$env:PATH = "$(Join-Path $runtimeRoot 'runtimes/win-x64/native');$env:PATH"
$env:BUILD93_PAYLOAD = $runtimeRoot
$env:B98_SCENERY_ASSETS = $assetRoot
$env:B98_SCENERY_FIXTURE = $Fixture
$env:B98_SCENERY_REFUSALS = $Refusals
$env:B98_SCENERY_PROVIDER = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'r710-raw-classic-consist-fixture/8123456-403171-2.tlkuid')).Path
$env:B98_SCENERY_CASE = $Case
$env:B98_FUNCTIONAL_WINDOW_SLOT = 'right'
$env:TRAINZLAB_GAMEPLAY_BACKEND = 'csharp'
$env:ALSOFT_DRIVERS = 'null'
$run = @('exec', '--runtimeconfig', (Join-Path $runtimeRoot 'TrainzLab.runtimeconfig.json'),
    '--depsfile', (Join-Path $runtimeRoot 'TrainzLab.deps.json'), $runner, $runtimeRoot)
if ($Case -eq 'remove-ui') {
    $env:B98_SCENERY_STATE = Join-Path $receipts 'state'
    foreach ($phase in 'remove-ui','remove-restart') {
        $env:B98_SCENERY_CASE = $phase
        $receipt = (New-Item -ItemType Directory -Path (Join-Path $receipts $phase)).FullName
        & $dotnet @run $receipt *> (Join-Path $receipt 'run.log')
        if ($LASTEXITCODE -ne 0) { throw "Scenery check $phase failed. See $receipt/run.log" }
        Write-Output "PASS $phase"
    }
} else {
    $env:B98_SCENERY_STATE = $null
    & $dotnet @run $receipts *> (Join-Path $receipts 'run.log')
    if ($LASTEXITCODE -ne 0) { throw "Scenery check $Case failed. See $receipts/run.log" }
    Write-Output "PASS $Case"
}
