param(
    [Parameter(Mandatory)] [string]$Stage,
    [Parameter(Mandatory)] [string]$Fixture,
    [Parameter(Mandatory)] [string]$Output,
    [string]$Managed,
    [string]$ColdState,
    [switch]$Prepared,
    [switch]$CompileOnly,
    [ValidateSet('left', 'center', 'right')] [string]$Slot = 'center'
)

$ErrorActionPreference = 'Stop'
$stageRoot = (Resolve-Path -LiteralPath $Stage).Path
$fixtureRoot = (Resolve-Path -LiteralPath $Fixture).Path
$runtime = if ($Managed) { (Resolve-Path -LiteralPath $Managed).Path } else { $stageRoot }
$coldSource = if ($ColdState) { (Resolve-Path -LiteralPath $ColdState).Path } else { $null }
if (Test-Path -LiteralPath $Output) { throw "Use a fresh window receipt directory: $Output" }
$receipt = (New-Item -ItemType Directory -Path $Output).FullName
$package = if ($Prepared) { 'fixed-plate-signal.tlkuid' } else { 'fixed-plate-signal' }
$packagePath = Join-Path $fixtureRoot $package
$oracle = Join-Path $fixtureRoot 'oracle.json'
$source = Join-Path $fixtureRoot 'Probe.cs'
$context = Join-Path $runtime 'TrainzLab.runtimeconfig.json'
$dependencies = Join-Path $runtime 'TrainzLab.deps.json'
$dotnet = Join-Path $env:ProgramFiles 'dotnet/dotnet.exe'
$compiler = Join-Path $env:ProgramFiles 'dotnet/sdk/8.0.412/Roslyn/bincore/csc.dll'
$ref = Join-Path $env:ProgramFiles 'dotnet/packs/Microsoft.NETCore.App.Ref/8.0.18/ref/net8.0'
$references = @(Get-ChildItem -LiteralPath $ref,$runtime -Filter '*.dll' | ForEach-Object { "-reference:$($_.FullName)" })
$probe = Join-Path $receipt 'probe.dll'

$inputs = if ($Prepared) { $packagePath } else { @(Get-ChildItem -LiteralPath $packagePath -File -Recurse | ForEach-Object FullName) }
$assembly = Join-Path $runtime 'TrainzLab.dll'
$hashedFiles = @($assembly, $oracle, $source) + $inputs
[pscustomobject]@{
    stage = $stageRoot
    managed = $runtime
    prepared = [bool]$Prepared
    slot = $Slot
    coldFrom = $coldSource
    hashes = Get-FileHash -LiteralPath $hashedFiles
} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $receipt 'pins.json')

& $dotnet $compiler -nologo -noconfig -target:exe -langversion:12.0 '-nullable:enable' "-out:$probe" $references $source *> (Join-Path $receipt 'compile.log')
if ($LASTEXITCODE -ne 0) { throw "Fixed-plate probe compilation failed. See $receipt/compile.log" }
if ($CompileOnly) { exit 0 }

$start = [System.Diagnostics.ProcessStartInfo]::new($dotnet)
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.WorkingDirectory = $stageRoot
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.Environment['BUILD93_PAYLOAD'] = $stageRoot
$start.Environment['PATH'] = (Join-Path $stageRoot 'runtimes/win-x64/native') + [IO.Path]::PathSeparator + $env:PATH
$start.Environment['B98_STOCK_ONLY'] = '1'
$start.Environment['B98_FUNCTIONAL_WINDOW_SLOT'] = $Slot
$start.Environment['B98_RAW_TRACKSIDE_PACKAGE'] = $packagePath
$start.Environment['B98_RAW_TRACKSIDE_ORACLE'] = $oracle
$start.Environment['B98_RAW_TRACKSIDE_ASSETS'] = Join-Path $stageRoot 'TrainzResources'
$start.Environment['B98_FIXED_PLATE_DLL_SHA'] = (Get-FileHash -LiteralPath $assembly).Hash
if ($coldSource) { $start.Environment['B98_WORLD_SIGNAL_COLD_STATE'] = $coldSource }
foreach ($item in @('exec', '--runtimeconfig', $context, '--depsfile', $dependencies, $probe, '--out', $receipt)) {
    $start.ArgumentList.Add($item)
}
$oracleData = Get-Content -Raw -LiteralPath $oracle | ConvertFrom-Json
if ($oracleData.PSObject.Properties['swissSignals']) {
    $start.Environment['B98_WORLD_SWISS_STAGE_ONLY'] = '1'
    $stager = [System.Diagnostics.Process]::Start($start)
    $stageOut = $stager.StandardOutput.ReadToEndAsync()
    $stageError = $stager.StandardError.ReadToEndAsync()
    if (!$stager.WaitForExit(60000)) {
        $stager.Kill($true)
        $stager.WaitForExit()
        throw 'Loose Swiss signal folder staging timed out'
    }
    $stageOut.Result | Set-Content -LiteralPath (Join-Path $receipt 'staging.log')
    $stageError.Result | Set-Content -LiteralPath (Join-Path $receipt 'staging-stderr.log')
    if ($stager.ExitCode -ne 0) { throw "Loose Swiss signal folder staging failed. See $receipt/staging.log" }
    $null = $start.Environment.Remove('B98_WORLD_SWISS_STAGE_ONLY')
}
$process = [System.Diagnostics.Process]::Start($start)
$stdout = $process.StandardOutput.ReadToEndAsync()
$stderr = $process.StandardError.ReadToEndAsync()
if (!$process.WaitForExit(225000)) {
    $process.Kill($true)
    $process.WaitForExit()
    'Timeout at 225 seconds' | Set-Content -LiteralPath (Join-Path $receipt 'timeout.txt')
}
$stdout.Result | Set-Content -LiteralPath (Join-Path $receipt 'run.log')
$stderr.Result | Set-Content -LiteralPath (Join-Path $receipt 'stderr.log')
Get-Content -LiteralPath (Join-Path $receipt 'run.log') -Tail 24
exit $process.ExitCode
