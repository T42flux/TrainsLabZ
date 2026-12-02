param(
    [Parameter(Mandatory)] [string]$Runtime,
    [Parameter(Mandatory)] [string]$Fixture,
    [Parameter(Mandatory)] [string]$Output,
    [string]$Assets,
    [string]$ProbeSource = "$PSScriptRoot/Build98ClassicRawAnimatedBogieProbe.cs",
    [string]$SourceOverlay,
    [switch]$Baseline,
    [switch]$ReceiverIncludesReversal
)

$ErrorActionPreference = 'Stop'
$runtimeRoot = (Resolve-Path -LiteralPath $Runtime).Path
$fixtureRoot = (Resolve-Path -LiteralPath $Fixture).Path
if (Test-Path -LiteralPath $Output) { throw "Use a fresh result directory: $Output" }
$results = (New-Item -ItemType Directory -Path $Output).FullName
$runner = Join-Path $results 'animated-bogie-proof.dll'
$dotnet = Join-Path $env:ProgramFiles 'dotnet/dotnet.exe'
$roslyn = Join-Path $env:ProgramFiles 'dotnet/sdk/8.0.412/Roslyn/bincore'
$referencePack = Join-Path $env:ProgramFiles 'dotnet/packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0'
if ($SourceOverlay) {
    $testCompiler = Join-Path $PSScriptRoot 'classic-passive-source-isolated/Compiler.dll'
    $sources = (Resolve-Path -LiteralPath $SourceOverlay).Path
    & $dotnet exec --runtimeconfig (Join-Path $roslyn 'csc.runtimeconfig.json') $testCompiler $sources $referencePack $runtimeRoot $runner $roslyn *> (Join-Path $results 'build.log')
} else {
    $references = @(
        Get-ChildItem -LiteralPath $referencePack -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
        Get-ChildItem -LiteralPath $runtimeRoot -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
    )
    $probe = (Resolve-Path -LiteralPath $ProbeSource).Path
    & $dotnet (Join-Path $roslyn 'csc.dll') -nologo -noconfig -target:exe -langversion:12.0 -nullable:enable "-out:$runner" $references $probe *> (Join-Path $results 'build.log')
}
if ($LASTEXITCODE -ne 0) { throw "Isolated bogie proof compile failed. See $results/build.log" }
$flags = @()
if ($Baseline) { $flags += '--baseline' }
if ($ReceiverIncludesReversal) { $flags += '--receiver-includes-reversal' }
$assetRoot = if ($Assets) { (Resolve-Path -LiteralPath $Assets).Path } else { Join-Path $runtimeRoot 'TrainzResources' }
& $dotnet exec --runtimeconfig (Join-Path $runtimeRoot 'TrainzLab.runtimeconfig.json') --depsfile (Join-Path $runtimeRoot 'TrainzLab.deps.json') $runner $fixtureRoot $results $assetRoot $flags *> (Join-Path $results 'run.log')
if ($LASTEXITCODE -ne 0) { throw "Animated bogie proof failed. See $results/run.log" }
Get-Content -LiteralPath (Join-Path $results 'run.log') -Tail 10
