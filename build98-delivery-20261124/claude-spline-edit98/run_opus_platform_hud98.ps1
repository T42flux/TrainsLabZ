param(
    [Parameter(Mandatory)] [string]$Runtime,
    [Parameter(Mandatory)] [string]$RouteAssets,
    [Parameter(Mandatory)] [string]$GarrattPackage,
    [Parameter(Mandatory)] [string]$Output,
    [ValidateSet('left','center','right')] [string]$Slot = 'center',
    [ValidateSet('platform-highland','platform-northbay','get-highland','get-northbay','hud-northbay')]
    [string[]]$Cases = @('platform-highland', 'platform-northbay', 'get-highland', 'get-northbay', 'hud-northbay'),
    [switch]$CompileOnly
)

$ErrorActionPreference = 'Stop'
$runtimeRoot = (Resolve-Path -LiteralPath $Runtime).Path
$routeRoot = (Resolve-Path -LiteralPath $RouteAssets).Path
$garrattRoot = (Resolve-Path -LiteralPath $GarrattPackage).Path
if (Test-Path -LiteralPath $Output) { throw "Use a fresh functional probe directory: $Output" }
$receipts = (New-Item -ItemType Directory -Path $Output).FullName
$python310 = 'C:/Users/tracy/AppData/Local/Programs/Python/Python310/python.exe'
& $python310 -B (Join-Path $PSScriptRoot 'prepare_opus_platform_hud98.py') $receipts
if ($LASTEXITCODE -ne 0) { throw 'Could not derive the visible probes from their retained sources.' }

$dotnet = Join-Path $env:ProgramFiles 'dotnet/dotnet.exe'
$compiler = Join-Path $env:ProgramFiles 'dotnet/sdk/8.0.412/Roslyn/bincore/csc.dll'
$referencePack = Join-Path $env:ProgramFiles 'dotnet/packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0'
$references = @(
    Get-ChildItem -LiteralPath $referencePack -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
    Get-ChildItem -LiteralPath $runtimeRoot -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" }
)
$dll = Get-FileHash -LiteralPath (Join-Path $runtimeRoot 'TrainzLab.dll')
$staged = Get-FileHash -LiteralPath (Join-Path $runtimeRoot 'package-manifest.json')
$manifest = Get-Content -LiteralPath $staged.Path -Raw | ConvertFrom-Json
if ($dll.Hash.ToLowerInvariant() -ne $manifest.gameSha256) { throw 'The runtime DLL differs from the candidate manifest.' }
$compiled = @{}
foreach ($case in $Cases) {
    $kind = ($case -split '-')[0]
    if ($compiled.ContainsKey($kind)) { continue }
    $source = Join-Path $receipts "$kind.cs"
    $runner = Join-Path $receipts "$kind.dll"
    & $dotnet $compiler -nologo -noconfig -target:exe -langversion:12.0 -nullable:enable "-out:$runner" $references $source *> (Join-Path $receipts "$kind-build.log")
    if ($LASTEXITCODE -ne 0) { throw "Probe $kind failed to compile. See $receipts/$kind-build.log" }
    $compiled[$kind] = Get-FileHash -LiteralPath $source
}
[pscustomobject]@{
    revision = $manifest.compiledCandidate
    runtime = $dll
    manifest = $staged
    routeAssets = $routeRoot
    garratt = Get-FileHash -LiteralPath (Join-Path $garrattRoot 'vehicle.json')
    source = $compiled
    cases = $Cases
    slot = $Slot
    compileOnly = [bool]$CompileOnly
} | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $receipts 'candidate.json')
if ($CompileOnly) { return }

$env:PATH = "$(Join-Path $runtimeRoot 'runtimes/win-x64/native');$env:PATH"
$env:BUILD93_PAYLOAD = $runtimeRoot
$env:B98_SPLINE_ASSETS = $routeRoot
$env:B98_GARRATT_PACKAGE = $garrattRoot
$env:B98_FUNCTIONAL_WINDOW_SLOT = $Slot
$env:TRAINZLAB_GAMEPLAY_BACKEND = 'csharp'
$env:ALSOFT_DRIVERS = 'null'
$results = foreach ($case in $Cases) {
    $kind, $route = $case -split '-'
    $caseOutput = (New-Item -ItemType Directory -Path (Join-Path $receipts $case)).FullName
    $env:B98_SPLINE_STATE = Join-Path $caseOutput 'state'
    $env:B98_SPLINE_MAP = if ($route -eq 'highland') { 'highland-valley-industries-legacy' } else { 'northbay-county-ts10' }
    $env:B98_GARRATT_PACKAGE = if ($kind -eq 'hud') { $garrattRoot } else { $null }
    $start = [System.Diagnostics.ProcessStartInfo]::new($dotnet)
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    foreach ($argument in @('exec', '--runtimeconfig', (Join-Path $runtimeRoot 'TrainzLab.runtimeconfig.json'),
                            '--depsfile', (Join-Path $runtimeRoot 'TrainzLab.deps.json'),
                            (Join-Path $receipts "$kind.dll"), $runtimeRoot, $caseOutput)) {
        $start.ArgumentList.Add($argument)
    }
    $process = [System.Diagnostics.Process]::Start($start)
    $stdout = $process.StandardOutput.ReadToEndAsync()
    $stderr = $process.StandardError.ReadToEndAsync()
    if (-not $process.WaitForExit(180000)) {
        $process.Kill()
        $process.WaitForExit()
    }
    ($stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult()) | Set-Content (Join-Path $caseOutput 'run.log')
    $resultPath = Join-Path $caseOutput 'result.json'
    $report = if (Test-Path -LiteralPath $resultPath) { Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json }
    $assemblyHash = if ($report.assembly -and (Test-Path -LiteralPath $report.assembly)) {
        (Get-FileHash -LiteralPath $report.assembly).Hash.ToLowerInvariant()
    }
    $passed = $process.ExitCode -eq 0 -and $report.passed -and $assemblyHash -eq $dll.Hash.ToLowerInvariant()
    [pscustomobject]@{ case = $case; passed = $passed; exit = $process.ExitCode; pid = $process.Id; assemblySha256 = $assemblyHash; result = $resultPath }
    $process.Dispose()
}
$results | ConvertTo-Json -Depth 4 -AsArray | Set-Content (Join-Path $receipts 'result.json')
$results | Format-Table case, passed, exit, pid
if ($results | Where-Object { -not $_.passed }) { throw "At least one visible probe failed. See $receipts" }
