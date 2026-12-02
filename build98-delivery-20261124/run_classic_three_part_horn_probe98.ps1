param(
    [Parameter(Mandatory)] [string]$Runtime,
    [Parameter(Mandatory)] [string]$Assets,
    [Parameter(Mandatory)] [string]$Payload,
    [Parameter(Mandatory)] [string]$Fixture,
    [Parameter(Mandatory)] [string]$Output,
    [switch]$Baseline,
    [switch]$Existing
)

$ErrorActionPreference = 'Stop'
$runtimeRoot = (Resolve-Path -LiteralPath $Runtime).Path
$assetRoot = (Resolve-Path -LiteralPath $Assets).Path
$payloadRoot = (Resolve-Path -LiteralPath $Payload).Path
$fixtureRoot = (Resolve-Path -LiteralPath $Fixture).Path
if (Test-Path -LiteralPath $Output) { throw "Use a fresh probe output: $Output" }
$result = (New-Item -ItemType Directory -Path $Output).FullName
$dotnet = Join-Path $env:ProgramFiles 'dotnet/dotnet.exe'
$compiler = Join-Path $env:ProgramFiles 'dotnet/sdk/8.0.412/Roslyn/bincore/csc.dll'
$refPack = Join-Path $env:ProgramFiles 'dotnet/packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0'
$references = @(
    Get-ChildItem -LiteralPath $refPack -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
    Get-ChildItem -LiteralPath $runtimeRoot -Filter '*.dll' | Where-Object {
        try { [void][Reflection.AssemblyName]::GetAssemblyName($_.FullName); $true } catch { $false }
    } | ForEach-Object { "-reference:$($_.FullName)" }
)
$env:BUILD93_PAYLOAD = $payloadRoot
$env:PATH = "$(Join-Path $payloadRoot 'runtimes/win-x64/native');$env:PATH"
$env:ALSOFT_DRIVERS = 'null'
$runner = Join-Path $result 'horn-probe.dll'
$arguments = @($assetRoot, $fixtureRoot, $result)
$probe = Join-Path $PSScriptRoot 'Build98ClassicThreePartHornProbe.cs'
$sources = @($probe)
if ($Baseline) { $arguments += '--baseline' }
if ($Existing) {
    $existingProbe = Join-Path $PSScriptRoot 'Build98ClassicHornAdmissionProbe.cs'
    $globals = Join-Path $result 'globals.cs'
    'global using System; global using System.Collections.Generic; global using System.IO; global using System.Linq;' |
        Set-Content -LiteralPath $globals -Encoding ascii
    $sources = @($existingProbe, $globals)
    $env:B98_DIESEL_ASSETS = $assetRoot
    $env:B98_HORN_PREPARED = Join-Path $fixtureRoot 'prepared'
    $env:B98_DIESEL_SILENT_FIXTURE = (Resolve-Path -LiteralPath $env:B98_DIESEL_SILENT_FIXTURE).Path
    $arguments = @($assetRoot, $result)
}
& $dotnet $compiler -nologo -noconfig -target:exe -langversion:12.0 -nullable:enable "-out:$runner" $references $sources `
    *> (Join-Path $result 'compile.log')
if ($LASTEXITCODE -ne 0) { Get-Content (Join-Path $result 'compile.log') -Tail 15; exit $LASTEXITCODE }
& $dotnet exec --runtimeconfig (Join-Path $runtimeRoot 'TrainzLab.runtimeconfig.json') `
    --depsfile (Join-Path $runtimeRoot 'TrainzLab.deps.json') $runner @arguments *> (Join-Path $result 'run.log')
$status = $LASTEXITCODE
Get-Content (Join-Path $result 'run.log') -Tail 18
exit $status
