[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Candidate,
    [Parameter(Mandatory)] [string] $Fixture,
    [Parameter(Mandatory)] [string] $Output,
    [switch] $FolderOnly,
    [switch] $LegacyPendingRecovery,
    [switch] $InstalledBuckets,
    [string] $PlayerInbox,
    [switch] $PositiveOnly,
    [switch] $StageOnly,
    [switch] $RecoverStale,
    [switch] $IsolateStockDuplicates
)

$ErrorActionPreference = 'Stop'
if ($LegacyPendingRecovery -and -not $FolderOnly) { throw 'Legacy pending recovery requires -FolderOnly.' }
if ($InstalledBuckets -and $FolderOnly) { throw 'Choose one probe mode.' }
if ($InstalledBuckets -and -not $PlayerInbox) { throw 'Provide the read-only player inbox path.' }
if (($PositiveOnly -or $StageOnly -or $RecoverStale -or $IsolateStockDuplicates) -and -not $InstalledBuckets) {
    throw 'The selected controls require -InstalledBuckets.'
}
$workspace = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$py = 'C:/Users/tracy/AppData/Local/Programs/Python/Python310/python.exe'
$runner = Join-Path $workspace 'TrainsLabZ/tools/migration/run_native_check83.py'
$sourceName = if ($InstalledBuckets) { 'Build98WindowsInstalledBucketProbe.cs' }
    elseif ($FolderOnly) { 'Build98WindowsKuidFolderSelectionProbe.cs' } else { 'Build98WindowsImportSelectionProbe.cs' }
$source = Join-Path $PSScriptRoot $sourceName
$stage = (Resolve-Path -LiteralPath $Candidate).Path
$env:B98_WIN_SELECTION_FIXTURE = (Resolve-Path -LiteralPath $Fixture).Path
$env:B98_WIN_SELECTION_ASSETS = (Resolve-Path -LiteralPath (Join-Path $stage 'TrainzResources')).Path
if (Test-Path -LiteralPath $Output) { throw 'Choose a fresh output directory.' }
$proof = (New-Item -Path $Output -ItemType Directory).FullName
if ($IsolateStockDuplicates) {
    $stockPath = Join-Path $env:B98_WIN_SELECTION_ASSETS 'prebuilt/assets-index.json'
    $stock = Get-Content -Raw -LiteralPath $stockPath | ConvertFrom-Json -NoEnumerate
    $fixtureStock = Join-Path $proof 'private-stock'
    $fixturePrebuilt = New-Item -ItemType Directory -Path (Join-Path $fixtureStock 'prebuilt')
    $excludeSpeedboard = { $_[0] -eq -1 -and $_[1] -eq 101003 -and $_[2] -eq 127 }
    $excluded = @($stock.assets | Where-Object -FilterScript $excludeSpeedboard)
    if ($excluded.Count -ne 1) { throw 'Expected an exact stock speedboard duplicate.' }
    $stock.assets = @($stock.assets | Where-Object { -not (& $excludeSpeedboard) })
    $stock | ConvertTo-Json -Depth 6 -Compress | Set-Content -LiteralPath (Join-Path $fixturePrebuilt.FullName 'assets-index.json')
    [pscustomobject]@{ source = (Get-FileHash -LiteralPath $stockPath).Hash; excluded = $excluded } |
        ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $proof 'private-stock-source.json')
    $env:B98_WIN_SELECTION_ASSETS = $fixtureStock
}
$cache = Join-Path $proof 'probe-cache'
$env:B98_WIN_SELECTION_PROOF = $proof
$env:B98_WIN_SELECTION_LEGACY_PENDING = if ($LegacyPendingRecovery) { '1' } else { '0' }
$env:B98_WIN_BUCKET_PLAYER_INBOX = if ($InstalledBuckets) { (Resolve-Path -LiteralPath $PlayerInbox).Path } else { $null }
$env:B98_WIN_BUCKET_POSITIVE_ONLY = if ($PositiveOnly) { '1' } else { '0' }
$env:B98_WIN_BUCKET_RECOVER_STALE = if ($RecoverStale) { '1' } else { '0' }
$env:BUILD93_PAYLOAD = $stage
$env:DOTNET_CLI_HOME = Join-Path $proof 'dotnet-home'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:PATH = (Join-Path $stage 'runtimes/win-x64/native') + ';' + $env:PATH

$launch = @'
from pathlib import Path
import importlib.util
import sys
spec = importlib.util.spec_from_file_location("verified_native_check83", Path(sys.argv[1]))
runner = importlib.util.module_from_spec(spec)
spec.loader.exec_module(runner)
runner.CACHE = Path(sys.argv[2])
runner.REPRO_ENV = (*runner.REPRO_ENV, "B98_WIN_SELECTION_PHASE", "B98_WIN_SELECTION_PROOF",
                    "B98_WIN_SELECTION_FIXTURE", "B98_WIN_SELECTION_ASSETS", "B98_WIN_SELECTION_LEGACY_PENDING",
                    "B98_WIN_BUCKET_PLAYER_INBOX", "B98_WIN_BUCKET_POSITIVE_ONLY", "B98_WIN_BUCKET_RECOVER_STALE")
raise SystemExit(runner.main(sys.argv[3:]))
'@

$flags = @('--source', $source, '--candidate', $stage, '--compiler-mode', 'sdk', '--cache-wait-seconds', '10')
$phases = if ($StageOnly) { @('stage') } else { @('stage', 'publish', 'cold') }
if ($RecoverStale) { $phases = @('seed') + $phases }
foreach ($phase in $phases) {
    $env:B98_WIN_SELECTION_PHASE = $phase
    $result = Join-Path $proof $phase
    $launch | & $py -B - $runner $cache @flags --out $result
    if ($LASTEXITCODE -ne 0) { throw "Windows import selection $phase failed. See $result." }
    Get-Content -LiteralPath (Join-Path $result 'run.log') -Tail 1
}
