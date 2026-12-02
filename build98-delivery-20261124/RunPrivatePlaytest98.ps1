[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RuntimeDir,
    [Parameter(Mandatory)][string]$DataDir,
    [string]$StateDir,
    [switch]$Hidden
)

$ErrorActionPreference = 'Stop'
$runtime = Get-Item -LiteralPath $RuntimeDir
$data = Get-Item -LiteralPath $DataDir
if (-not $runtime.PSIsContainer -or -not $data.PSIsContainer) {
    throw 'RuntimeDir and DataDir must be directories.'
}

$game = Join-Path $runtime.FullName 'TrainzLab.exe'
$assets = Join-Path $data.FullName 'TrainzResources'
foreach ($member in @('TrainzLab.exe', 'TrainzLab.dll', 'ui/loading_steam93_0.png')) {
    if (-not (Test-Path -LiteralPath (Join-Path $runtime.FullName $member) -PathType Leaf)) {
        throw "Use a staged TrainzLab runtime. $member is missing from $($runtime.FullName)."
    }
}
if (-not (Test-Path -LiteralPath (Join-Path $assets 'manifest.json') -PathType Leaf)) {
    throw "TrainzResources/manifest.json was not found in $($data.FullName). Use the existing physical data directory."
}
if (-not $StateDir) {
    $StateDir = Join-Path $data.FullName 'playtest-state'
}
$state = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($StateDir)

$native = Join-Path $runtime.FullName 'runtimes/win-x64/native'
if (-not (Test-Path -LiteralPath (Join-Path $native 'glfw3.dll') -PathType Leaf)) {
    $native = Join-Path $data.FullName 'runtimes/win-x64/native'
}
if (-not (Test-Path -LiteralPath (Join-Path $native 'glfw3.dll') -PathType Leaf)) {
    throw 'glfw3.dll was not found under runtimes/win-x64/native in either directory.'
}

# Start-Process takes a raw Windows command line. Quote each path and double a trailing backslash.
function Quote-Directory([string]$directory) {
    '"' + ($directory -replace '(\\+)$', '$1$1') + '"'
}

$arguments = '--shell --assets ' + (Quote-Directory $assets) + ' --state-dir ' + (Quote-Directory $state)
$windowStyle = 'Normal'
if ($Hidden) {
    $arguments += ' --hidden'
    $windowStyle = 'Hidden'
}

# Scope the game backend and native library lookup to the child process.
$previousPath = $env:PATH
$previousBackend = $env:TRAINZLAB_GAMEPLAY_BACKEND
try {
    $env:PATH = "$native;$previousPath"
    $env:TRAINZLAB_GAMEPLAY_BACKEND = 'csharp'
    $process = Start-Process -FilePath $game -ArgumentList $arguments -WorkingDirectory $data.FullName `
        -WindowStyle $windowStyle -PassThru
    $process.Id
} finally {
    $env:PATH = $previousPath
    $env:TRAINZLAB_GAMEPLAY_BACKEND = $previousBackend
}
