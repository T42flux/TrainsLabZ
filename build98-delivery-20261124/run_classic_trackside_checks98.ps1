param(
    [Parameter(Mandatory)] [string]$Runtime,
    [Parameter(Mandatory)] [string]$Assets,
    [Parameter(Mandatory)] [string]$Output,
    [ValidateSet('baseline','native')] [string]$Mode = 'native',
    [string]$Fixture = ''
)

$ErrorActionPreference = 'Stop'
$runtimeRoot = (Resolve-Path -LiteralPath $Runtime).Path
$assetRoot = (Resolve-Path -LiteralPath $Assets).Path
if (! $Fixture) { $Fixture = Join-Path $PSScriptRoot 'raw-classic-trackside-fixture98-r3' }
$fixtureRoot = (Resolve-Path -LiteralPath $Fixture).Path
if (Test-Path -LiteralPath $Output) { throw "Use a fresh trackside receipt directory: $Output" }
$receipt = (New-Item -ItemType Directory -Path $Output).FullName

$source = Join-Path $PSScriptRoot 'Build98ClassicTracksideInboxProbe.cs'
$dotnet = Join-Path $env:ProgramFiles 'dotnet/dotnet.exe'
$compiler = Join-Path $env:ProgramFiles 'dotnet/sdk/8.0.412/Roslyn/bincore/csc.dll'
$referencePack = Join-Path $env:ProgramFiles 'dotnet/packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0'
$references = @(Get-ChildItem -LiteralPath $referencePack,$runtimeRoot -Filter '*.dll' |
    ForEach-Object { "-reference:$($_.FullName)" })
$probe = Join-Path $receipt 'probe.dll'

[pscustomobject]@{
    runtime = $runtimeRoot
    assets = $assetRoot
    mode = $Mode
    assembly = Get-FileHash (Join-Path $runtimeRoot 'TrainzLab.dll')
    source = Get-FileHash $source
    cdp2 = Get-FileHash (Join-Path $fixtureRoot 'trackside.cdp2')
    invalidCdp2 = Get-FileHash (Join-Path $fixtureRoot 'invalid.cdp2')
    oracle = Get-FileHash (Join-Path $fixtureRoot 'oracle.json')
} | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $receipt 'candidate.json')

& $dotnet $compiler -nologo -noconfig -target:exe -langversion:12.0 -nullable:enable "-out:$probe" $references $source *> (Join-Path $receipt 'build.log')
if ($LASTEXITCODE -ne 0) { throw "Trackside probe compilation failed. See $receipt/build.log" }
& $dotnet exec --runtimeconfig (Join-Path $runtimeRoot 'TrainzLab.runtimeconfig.json') --depsfile (Join-Path $runtimeRoot 'TrainzLab.deps.json') $probe $assetRoot $fixtureRoot $receipt $Mode *> (Join-Path $receipt 'run.log')
if ($LASTEXITCODE -ne 0) { throw "Trackside probe failed. See $receipt/run.log" }
Get-Content -LiteralPath (Join-Path $receipt 'run.log')
if ($Mode -eq 'native') {
    python -B (Join-Path $PSScriptRoot 'compare_classic_trackside_native98.py') $fixtureRoot $receipt
    if ($LASTEXITCODE -ne 0) { throw "Trackside native byte comparison failed for $receipt" }
}
