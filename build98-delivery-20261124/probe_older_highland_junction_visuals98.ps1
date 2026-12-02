param(
    [Parameter(Mandatory)][string] $PortDll,
    [Parameter(Mandatory)][string] $AssetRoot,
    [Parameter(Mandatory)][string] $Output,
    [single] $StockOffset,
    [switch] $Verify,
    [string] $MapId = 'highland-valley-industries-legacy',
    [string] $ResourceKuid,
    [switch] $Project,
    [ValidateSet('bOnj', 'bOgs', '2Ost')][string] $AttachmentTag = 'bOnj',
    [ValidatePattern('^[0-9a-f]{64}$')][string] $ConfigSha256
)
$ErrorActionPreference = 'Stop'
if ($AttachmentTag -ne 'bOnj' -and (-not $Project -or -not $ConfigSha256)) {
    throw 'Physical attachments require a source config digest and projection mode.'
}
$dll = (Resolve-Path -LiteralPath $PortDll).Path
$assets = (Resolve-Path -LiteralPath $AssetRoot).Path
$id = $MapId
$map = Join-Path $assets "maps/$id"
$assembly = [System.Reflection.Assembly]::LoadFrom($dll)
$loader = $assembly.GetType('TrainzLab.Assets.AssetLoader', $true)
$load = $loader.GetMethod('Load', [type[]] @([string], [string], [bool], [string]))
$state = Join-Path (Split-Path -Parent $Output) ('probe-state-' + [System.IO.Path]::GetFileNameWithoutExtension($Output))
$scene = $load.Invoke($null, [object[]] @("$assets", "$id", $false, "$state"))
$scenery = (Get-Content -LiteralPath (Join-Path $map 'source_scenery.json') -Raw | ConvertFrom-Json).records
$attachments = (Get-Content -LiteralPath (Join-Path $map 'source_attachments.json') -Raw | ConvertFrom-Json).instances
$levers = @{}
foreach ($row in ($attachments | Where-Object tag -eq $AttachmentTag)) { $levers[[int] $row.recordOffset] = $row }
$acquisition = $assembly.GetType('TrainzLab.Engine.NativeRouteResourceAcquisition', $true)
$resources = [Activator]::CreateInstance($assembly.GetType('TrainzLab.Engine.NativeRouteResourceOwner', $true),
    [object[]] (,$scene.AuthoredRoute))
$acquired = $acquisition.GetMethod('Initialize').Invoke($null, @($resources, $scene))
if (-not $acquired.Complete) { throw 'An established route resource is unacquired' }
$result = [ordered] @{
    dllSha256 = (Get-FileHash -LiteralPath $dll).Hash.ToLowerInvariant()
    acquiredLinks = $acquired.Acquired
}

if ($Verify) {
    $type = $assembly.GetType('TrainzLab.Engine.NativeJunctionVisualCatalogue89', $true)
    $visuals = $type.GetMethod('Load', [type[]] (,$scene.GetType())).Invoke($null, (,$scene))
    if ($visuals.Count -ne 71 -or $scene.Placements.Count -ne 1527) {
        throw 'Original visual catalogue did not enumerate all junction mounts'
    }
    foreach ($row in ($scenery | Where-Object tag -eq 'bOnj')) {
        $placementIndex = [int] $row.placementIndices[0]
        $definition = $visuals[$placementIndex]
        $placement = $scene.Placements[$placementIndex]
        $mount = $levers[[int] $row.recordOffset]
        if ($row.placementIndices.Count -ne 1 -or $definition.RecordId -ne $row.recordId -or
            $definition.Handle -ne $mount.handle -or $definition.Distance -ne [single] $mount.distance -or
            $definition.Forward -ne $mount.forward -or ($definition.ModeMeshes -join ',') -ne '292,967' -or
            $placement.MeshId -ne $definition.ModeMeshes[0] -or -not $placement.SourceAttached -or
            $placement.Position.X -ne [single] $mount.resolvedPosition[0] -or
            $placement.Position.Y -ne [single] $mount.resolvedPosition[1] -or
            $placement.Position.Z -ne [single] $mount.resolvedPosition[2]) {
            throw "Compiled visual differs from original mode or attachment of actor $($row.recordId)"
        }
    }
    $result['passed'] = $true
    $result['visualDefinitions'] = $visuals.Count
    $result['placements'] = $scene.Placements.Count
} else {
    if ($Project) {
        if (-not $ResourceKuid) { throw 'Project requires the exact source resource KUID' }
        $result['schema'] = if ($AttachmentTag -eq 'bOnj') { 'trainzlab-classic-junction-projection/1' }
                            else { 'trainzlab-classic-attachment-projection/1' }
        $result['trackSha256'] = (Get-FileHash -LiteralPath (Join-Path $map 'authored_route.trk')).Hash.ToLowerInvariant()
        $result['obsSha256'] = (Get-FileHash -LiteralPath (Join-Path $map 'native-source/route/mapfile.obs')).Hash.ToLowerInvariant()
        $result['kuid'] = $ResourceKuid
        $result['trackside'] = $StockOffset
        if ($AttachmentTag -ne 'bOnj') {
            $result['tag'] = $AttachmentTag
            $result['configSha256'] = $ConfigSha256
        }
    } else {
        $type = $assembly.GetType('TrainzLab.Engine.NativeJunctionVisualCatalogue89', $true)
        try { $null = $type.GetMethod('Load', [type[]] (,$scene.GetType())).Invoke($null, (,$scene)) }
        catch {
            for ($failure = $_.Exception; $null -ne $failure.InnerException; $failure = $failure.InnerException) {}
            if ($failure.GetType().Name -cne 'KeyNotFoundException') { throw }
            $result['baselineVisualRefusal'] = $failure.GetType().Name
        }
        if (-not $result['baselineVisualRefusal']) { throw 'Unamended private scene unexpectedly binds lever visuals' }
    }
    $sectors = [Activator]::CreateInstance($assembly.GetType('TrainzLab.Engine.NativeRouteSectorOwner', $true),
        [object[]] @($scene.AuthoredRoute, $scene.AuthoredTerrain))
    $admission = $assembly.GetType('TrainzLab.Engine.NativeRouteSectorAdmission', $true)
    if (-not $admission.GetMethod('AdmitAll').Invoke($null, @($sectors, $scene.AuthoredTerrain)).Complete) {
        throw 'Native terrain admission is incomplete'
    }
    $mapTrack = [System.IO.File]::ReadAllBytes((Join-Path $map 'authored_route.trk'))
    $preferred = [System.Collections.Generic.HashSet[uint32]]::new()
    $observe = [Action[uint32,sbyte]] { param($knot, $branch) throw 'Unexpected source switch mutation' }
    $factory = $assembly.GetType('TrainzLab.Engine.NativeAuthoredRouteBinding', $true)
    $binding = $factory.GetMethod('FromLiveScene').Invoke($null, @($scene, $mapTrack, $resources, $sectors, $preferred, $observe))
    $route = $binding.Route
    $traversalType = $assembly.GetType('TrainzLab.Engine.NativeTrackTraversal', $true)
    $traversal = $traversalType.GetMethod('Advance')
    $clamp = $traversalType.GetMethod('ClampAttachmentSectionEnd98', [System.Reflection.BindingFlags] 'NonPublic,Static')
    $coordinateType = $assembly.GetType('TrainzLab.Engine.NativeTrackCoordinate', $true)
    $rows = @()
    foreach ($entry in ($scenery | Where-Object { $_.tag -eq $AttachmentTag -and $_.placementIndices.Count -eq 0 })) {
        $row = $levers[[int] $entry.recordOffset]
        if ($Project -and $row.sourceKuid -ne $ResourceKuid) { continue }
        $source = [Activator]::CreateInstance($coordinateType,
            [object[]] @([int] $row.handle, [single] $row.distance, [bool] $row.forward))
        if ($AttachmentTag -ne 'bOnj') {
            $source = $clamp.Invoke($null, @($route, $source))
        }
        $advance = $traversal.Invoke($null, @($route, $source, [single] 0))
        if (-not $advance.Completed -or (-not $Project -and $advance.Coordinate.Edge -eq $row.handle)) {
            throw "The native route could not continue original attachment contact $($entry.recordId)"
        }
        $centre = $route.Position($advance.Coordinate)
        $tangent = $route.Tangent($advance.Coordinate)
        $planar = [Math]::Sqrt($tangent.X * $tangent.X + $tangent.Y * $tangent.Y)
        if ($planar -le 1e-8) { throw 'Native rail tangent is degenerate' }
        $rows += [ordered] @{
            actor = $entry.recordId; recordOffset = $entry.recordOffset
            sourceHandle = $row.handle; sourceDistance = $row.distance; sourceForward = $row.forward
            displayHandle = $advance.Coordinate.Edge; displayDistance = $advance.Coordinate.Distance
            displayForward = $advance.Coordinate.Flipped
            centre = @($centre.X, $centre.Y, $centre.Z)
            position = @([single] ($centre.X + $StockOffset * $tangent.Y / $planar), $centre.Y,
                         [single] ($centre.Z + $StockOffset * $tangent.X / $planar))
            yaw = [single] ([Math]::Atan2(-$tangent.X, $tangent.Y) * (180.0 / [Math]::PI))
        }
    }
    if (-not $Project -and ($rows.Count -ne 2 -or ($rows.actor -join ',') -ne '57,3706')) { throw 'Unexpected unplaced lever population' }
    if ($Project -and $rows.Count -eq 0) { throw 'No unplaced attachment uses the selected original resource.' }
    $result['mounts'] = $rows
}
$result | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $Output
