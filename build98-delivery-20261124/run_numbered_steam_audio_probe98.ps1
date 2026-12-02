param(
    [Parameter(Mandatory)] [string]$Runtime,
    [Parameter(Mandatory)] [string]$Assets,
    [Parameter(Mandatory)] [string]$Fixture,
    [Parameter(Mandatory)] [string]$Output,
    [string]$Component = '-',
    [string]$Garratt = '-',
    [string]$C41Map = '-'
)

$ErrorActionPreference = 'Stop'
$runtimeRoot = (Resolve-Path -LiteralPath $Runtime).Path
$assetsRoot = (Resolve-Path -LiteralPath $Assets).Path
$fixtureRoot = (Resolve-Path -LiteralPath $Fixture).Path
if (Test-Path -LiteralPath $Output) { throw "Use a fresh result directory: $Output" }
$results = (New-Item -ItemType Directory -Path $Output).FullName
$runner = Join-Path $results 'numbered-steam-proof.dll'
$dotnet = Join-Path $env:ProgramFiles 'dotnet/dotnet.exe'
$sdk = Split-Path -Parent ((& $dotnet --list-sdks | Where-Object {$_ -match '^8.0.412 '}) -replace '^.+\[(.+)\]$', '$1')
$roslyn = Join-Path $sdk 'sdk/8.0.412/Roslyn/bincore'
$referencePack = Join-Path $sdk 'packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0'
$references = @(
    Get-ChildItem -LiteralPath $referencePack -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
    Get-ChildItem -LiteralPath $runtimeRoot -Filter '*.dll' | Where-Object {
        try { [void][Reflection.AssemblyName]::GetAssemblyName($_.FullName); $true } catch { $false }
    } | ForEach-Object { "-reference:$($_.FullName)" }
)
& $dotnet (Join-Path $roslyn 'csc.dll') -nologo -noconfig -target:exe -langversion:12.0 -nullable:enable "-out:$runner" $references (Join-Path $PSScriptRoot 'Build98NumberedSteamAudioProbe.cs') *> (Join-Path $results 'compile.log')
if ($LASTEXITCODE -ne 0) { Get-Content (Join-Path $results 'compile.log') -Tail 12; exit $LASTEXITCODE }
$env:ALSOFT_DRIVERS = 'null'
& $dotnet exec --runtimeconfig (Join-Path $runtimeRoot 'TrainzLab.runtimeconfig.json') --depsfile (Join-Path $runtimeRoot 'TrainzLab.deps.json') $runner $fixtureRoot $results $assetsRoot $Component $Garratt $C41Map *> (Join-Path $results 'run.log')
$status = $LASTEXITCODE
Get-Content (Join-Path $results 'run.log') -Tail 12
exit $status
