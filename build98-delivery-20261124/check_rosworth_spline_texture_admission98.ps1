param(
    [Parameter(Mandatory)][string]$PortDll,
    [Parameter(Mandatory)][string]$Assets,
    [Parameter(Mandatory)][string]$Receipt,
    [switch]$Baseline
)

$ErrorActionPreference = 'Stop'
$PortDll = (Resolve-Path -LiteralPath $PortDll).Path
$Assets = (Resolve-Path -LiteralPath $Assets).Path
$Receipt = [IO.Path]::GetFullPath($Receipt)
$state = [IO.Path]::Combine([IO.Path]::GetDirectoryName($Receipt), 'state')
[void][IO.Directory]::CreateDirectory($state)
$assembly = [Reflection.Assembly]::LoadFrom($PortDll)
$loader = $assembly.GetType('TrainzLab.Assets.AssetLoader', $true)
$load = $loader.GetMethod('Load', [type[]]@([string], [string], [bool], [string]))
$preparation = $assembly.GetType('TrainzLab.Engine.RoutePreparation926', $true)
$scopeMethod = $preparation.GetMethod('Scope', [Reflection.BindingFlags]'Static,NonPublic')

function HashBytes([byte[]]$Bytes) {
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($Bytes)).ToLowerInvariant()
}

$profiles = (Get-Content -Raw -LiteralPath "$Assets/catalog/source_chunky_track.v1.json" |
    ConvertFrom-Json -AsHashtable).assets
$cases = @(
    @{Name = 'Rosworth-Driver-early-worker'; Map = 'rosworth-vale-sp2'; Driver = $true; Overlap = $true; Serial = $true}
    @{Name = 'Rosworth-Driver-parallel-worker'; Map = 'rosworth-vale-sp2'; Driver = $true; Overlap = $true; Serial = $false}
    @{Name = 'Rosworth-Surveyor'; Map = 'rosworth-vale-sp2'; Driver = $false; Overlap = $false; Serial = $false}
    @{Name = 'Outback-Driver'; Map = 'outback-australia'; Driver = $true; Overlap = $true; Serial = $false}
)
$priorSerial = $env:TRAINZLAB_LOAD_SERIAL926
$rows = foreach ($case in $cases) {
    $env:TRAINZLAB_LOAD_SERIAL926 = if ($case.Serial) { '1' } else { $null }
    $scope = $scopeMethod.Invoke($null, [object[]]@($state, $case.Overlap))
    try {
        $view = $load.Invoke($null, [object[]]@($Assets, $case.Map, $case.Driver, $null))
        $atlases = foreach ($entry in $profiles.GetEnumerator()) {
            $profile = $view.SplineAssets[$entry.Key].ChunkyTrack
            if ($null -eq $profile) { throw "Missing installed stock track profile $($entry.Key)." }
            $rail = $view.Materials[$profile.RailMaterialId]
            $ballast = $view.Materials[$profile.BallastMaterialId]
            $source = $entry.Value
            if ($rail.Texture -cne $source.texture -or $ballast.Texture -cne $source.texture) {
                throw "Both procedural surfaces must use the original atlas for $($entry.Key)."
            }
            $image = if ($view.Textures.ContainsKey($rail.Texture)) { $view.Textures[$rail.Texture] }
            $pixels = if ($null -ne $image) { HashBytes $image.Rgba }
            if ($null -ne $image -and $pixels -cne $source.texturePixelSha256) {
                throw "Decoded pixels differ from the original $($entry.Key) atlas."
            }
            [ordered]@{
                kuid = $entry.Key
                materialIds = @($rail.Id, $ballast.Id)
                texture = $rail.Texture
                pngSha256 = $source.texturePngSha256
                originalTextureSha256 = $source.textureSha256
                expectedRgbaSha256 = $source.texturePixelSha256
                actualRgbaSha256 = $pixels
            }
        }
        $tunnels = foreach ($link in $view.AuthoredRoute.Links.Values | Sort-Object Id) {
            if ($link.Kuid -cne '44482:22010') { continue }
            $lanes = foreach ($child in $link.Children) { $view.AuthoredRoute.Links[$child.Link] }
            if ($link.Kind -cne 'rBkt' -or @($lanes).Count -ne 2 -or
                @($lanes | Where-Object { $_.Kind -cne 'tSkt' -or $_.Kuid -cne '-1:15' }).Count -ne 0) {
                throw "Tunnel $($link.Id) differs from the original two-lane owner graph."
            }
            [ordered]@{ parent = $link.Id; lanes = @($lanes.Id) }
        }
        if ($case.Map -ceq 'rosworth-vale-sp2' -and @($tunnels).Count -ne 9) {
            throw 'Expected all nine authored Rosworth Tunnel_Euro records.'
        }
        [ordered]@{ name = $case.Name; atlases = @($atlases); tunnels = @($tunnels) }
    } finally {
        $scope.Dispose()
        $env:TRAINZLAB_LOAD_SERIAL926 = $priorSerial
    }
}

$checks = foreach ($row in $rows) {
    $missing = @($row.atlases | Where-Object { $null -eq $_.actualRgbaSha256 })
    $expectedReproduction = $Baseline -and $row.name -like 'Rosworth-Driver-*'
    $ok = if ($expectedReproduction) { @($missing | Where-Object kuid -CEQ '-1:15').Count -eq 1 }
        else { $missing.Count -eq 0 }
    [ordered]@{ name = $row.name; ok = $ok; missing = @($missing.kuid) }
}
[ordered]@{
    schema = 'trainzlab-rosworth-spline-texture-admission/1'
    dll = $PortDll
    dllSha256 = (Get-FileHash -LiteralPath $PortDll).Hash.ToLowerInvariant()
    assets = $Assets
    catalogueSha256 = (Get-FileHash -LiteralPath "$Assets/catalog/source_chunky_track.v1.json").Hash.ToLowerInvariant()
    baselineReproduction = [bool]$Baseline
    checks = @($checks)
    cases = @($rows)
} | ConvertTo-Json -Depth 9 | Set-Content -LiteralPath $Receipt -Encoding utf8
if (@($checks | Where-Object { -not $_.ok }).Count -ne 0) {
    throw "Unexpected spline texture admission result. See $Receipt."
}
