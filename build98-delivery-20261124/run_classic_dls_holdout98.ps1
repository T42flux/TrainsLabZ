param(
    [Parameter(Mandatory)] [string] $Selection,
    [Parameter(Mandatory)] [string] $Candidate,
    [Parameter(Mandatory)] [string] $Assets,
    [Parameter(Mandatory)] [string] $Output,
    [string] $Cache
)

$ErrorActionPreference = 'Stop'
$workspace = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$py = 'C:/Users/tracy/AppData/Local/Programs/Python/Python310/python.exe'
$nativeRunner = Join-Path $workspace 'TrainsLabZ/tools/migration/run_native_check83.py'
$source = Join-Path $PSScriptRoot 'Build98ClassicCompiledCensusProbe.cs'
if (Test-Path -LiteralPath $Output) { throw 'Choose a fresh output directory.' }
$Output = (New-Item -Path $Output -ItemType Directory).FullName
if ([string]::IsNullOrWhiteSpace($Cache)) { $Cache = Join-Path $Output 'probe-cache' }
$native = @'
from pathlib import Path
import importlib.util
import sys
spec = importlib.util.spec_from_file_location("verified_native_check83", Path(sys.argv[1]).resolve())
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)
module.CACHE = Path(sys.argv[2]).resolve()
raise SystemExit(module.main(sys.argv[3:]))
'@

$env:B98_COMPILED_CENSUS_CASES = (Resolve-Path -LiteralPath $Selection).Path
$env:B98_COMPILED_CENSUS_ASSETS = (Resolve-Path -LiteralPath $Assets).Path
$env:B98_COMPILED_CENSUS_STATE = Join-Path $Output 'state'
$env:DOTNET_CLI_HOME = Join-Path $Output 'dotnet-home'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$flags = @('--source', $source, '--candidate', (Resolve-Path -LiteralPath $Candidate).Path,
    '--compiler-mode', 'sdk', '--cache-wait-seconds', '10')
foreach ($phase in @('intake', 'cold')) {
    $env:B98_COMPILED_CENSUS_COLD_READ = if ($phase -eq 'cold') { '1' } else { '0' }
    $env:B98_COMPILED_CENSUS_RESULT = Join-Path $Output "$phase.jsonl"
    $native | & $py -B - $nativeRunner $Cache @flags --out (Join-Path $Output $phase)
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Get-Content -LiteralPath $env:B98_COMPILED_CENSUS_RESULT -Tail 1
}
