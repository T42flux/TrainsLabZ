"""Claude, 2 December 2026 (user report of the same day): spline editing on the imported routes, the platform end
ramps in the middle of a platform, and the electric icon on the Garratt. Composes over r722, r723 or r724: where a
base already carries an equivalent change, that edit is skipped and the skip is printed.

1. Versioned spline KUIDs. Spline assets and link records are keyed by the wire pair, the signed packed user word
   (with the KUID revision in its top bits) then the content, e.g. "33632005:38241" for <kuid2:77573:38241:1>.
   SplineAsset96 (r722) and the Get palette (all bases) used "User:Content", which drops the revision. Get
   could not find any versioned style (most Northbay and imported Highland splines), the track/object filter
   misfiled them, and two revisions of one asset made the palette throw. A Get on a span whose style is not in the
   palette now returns no style instead of the default KUID 0:0.
2. Surveyor "other" splines (platforms, walls, kerbs). Surveyor emits one link at a time, so every link drew its
   authored initiator and terminator: ramps part-way along a platform and a sunken V where two links meet. A link
   end now draws its cap only where the run is open, matching Driver's BuildOtherSplines over welded chains: a
   knot continues the run when exactly two "other" links meet there and both use this link's style. The cap flags
   are part of the plain-mesh reuse key, so joining or splitting a neighbour rebuilds the affected link.
3. The DCC HUD Pantographs button ignores steam locomotives (TrainzLabWindow.SteamPantographHud98.cs). The
   Garratt's crew slots, their animation and the End/keypad-1 toggle stay.
"""


def current(name):
    return source_path(name).read_text(encoding="utf-8-sig")


def edit_unless(name, done_marker, before, after):
    """Apply the edit unless the base already contains done_marker (an equivalent upstream change)."""
    if done_marker is not None and done_marker in current(name):
        print(f"claude_spline_platform_hud98: {name} already has an equivalent change, skipped")
        return
    edit(name, before, after)


WIRE = 'FormattableString.Invariant($"{unchecked((int)key.PackedUser)}:{key.Content}")'

# ---- 1. Versioned spline KUIDs ----------------------------------------------------------------------------------
PV = "SurveyorEditorSession.Preview96.cs"
edit_unless(PV, "splines.TryGetValue(LocalBridgeDefinition98.Wire(key), out var exact)", '''    internal SplineAssetInfo? SplineAsset96(SurveyorNativeKuid key)
        => _actualScene18.Assets.SplineAssets.TryGetValue(key.User + ":" + key.Content, out var asset) ? asset : null;
''', f'''    // Claude, 2 Dec 2026: spline assets are keyed by the wire pair (signed packed user word with the revision, then
    // content), as RequireSplineResource97f11 reads them. "User:Content" alone lost every versioned style.
    internal SplineAssetInfo? SplineAsset96(SurveyorNativeKuid key)
    {{
        var splines = _actualScene18.Assets.SplineAssets;
        if (splines.TryGetValue({WIRE}, out var exact)) return exact;
        return splines.TryGetValue(key.User + ":" + key.Content, out var asset) ? asset : null;
    }}
''')

TL = "SurveyorEditorSession.Tools96.cs"
edit(TL, '''        .ToDictionary(key => $"{key.User}:{key.Content}", StringComparer.Ordinal);
''', f'''        // Keyed like the link records (signed packed user word with the revision, then content), so a versioned
        // style is found and two revisions of one asset no longer collide (Claude, 2 Dec 2026).
        .ToDictionary(key => {WIRE}, StringComparer.Ordinal);
''')
edit(TL, '''            SplineSpanMatchesScope98(hit,rails) ? palette.GetValueOrDefault(source.Links[hit].Kuid) : null;
''', '''            SplineSpanMatchesScope98(hit,rails) && palette.TryGetValue(source.Links[hit].Kuid, out var picked) ? picked : null;
''')

# ---- 2. Surveyor "other" spline caps only at open run ends ------------------------------------------------------
SB = "SplineBuilder.cs"
edit(SB, '''    private static void BuildOtherSplines(SceneAssets assets,
        List<SplinePlacement> placements, SplineBuildStats stats)
    {
''', '''    // capStart98/capEnd98 (Claude, 2 Dec 2026): Surveyor emits one link per call. A link end that continues into the
    // same "other" style draws no initiator/terminator there, as Driver's welded chains never do.
    private static void BuildOtherSplines(SceneAssets assets,
        List<SplinePlacement> placements, SplineBuildStats stats, bool capStart98 = true, bool capEnd98 = true)
    {
''')
edit(SB, '''                List<Vector3> path = section.Select(spline.Vertex).ToList();
                var owners = assets.LinkHandles.Where(h => h.Class == "other" && h.Kuid == kuid &&
''', '''                List<Vector3> path = section.Select(spline.Vertex).ToList();
                bool reversed98 = false;
                var owners = assets.LinkHandles.Where(h => h.Class == "other" && h.Kuid == kuid &&
''')
edit(SB, '''(new Vector3(h.A[0],h.A[1],h.A[2])-path[^1]).Length < .01f)) {path.Reverse();_sampleIndices20261106?.Remove(path);}
                float length = PolylineLength(path), seat = 0;
''', '''(new Vector3(h.A[0],h.A[1],h.A[2])-path[^1]).Length < .01f)) {path.Reverse();_sampleIndices20261106?.Remove(path);reversed98=true;}
                float length = PolylineLength(path), seat = 0;
''')
edit(SB, '''                List<SplineAssetMeshInfo> body = asset.Roles.GetValueOrDefault("body") ?? new();
                var start = asset.Roles.GetValueOrDefault("initiator");
                var end = asset.Roles.GetValueOrDefault("terminator");
''', '''                List<SplineAssetMeshInfo> body = asset.Roles.GetValueOrDefault("body") ?? new();
                // A style without a repeating body keeps both authored ends.
                bool openStart98 = body.Count == 0 || (reversed98 ? capEnd98 : capStart98);
                bool openEnd98 = body.Count == 0 || (reversed98 ? capStart98 : capEnd98);
                var start = openStart98 ? asset.Roles.GetValueOrDefault("initiator") : null;
                var end = openEnd98 ? asset.Roles.GetValueOrDefault("terminator") : null;
''')

SS = "SplineBuilder.Surveyor20.cs"
edit(SS, '''        AuthoredRouteLink link,List<Vector3> actualCurrentPath,bool preservesCurve,bool? carriedRoad=null)
        => BuildSurveyorSourceWithShades98(view,link,actualCurrentPath,preservesCurve,carriedRoad,null);
''', '''        AuthoredRouteLink link,List<Vector3> actualCurrentPath,bool preservesCurve,bool? carriedRoad=null,
        bool capStart98=true,bool capEnd98=true)
        => BuildSurveyorSourceWithShades98(view,link,actualCurrentPath,preservesCurve,carriedRoad,null,
            capStart98:capStart98,capEnd98:capEnd98);
''')
edit(SS, '''        Func<SourceMaterialEffects96.AuthoredShadeIndex98>? readShades, bool indexPaths98 = false)
    {
        if (!indexPaths98)
            return EmitSurveyorSource98(view,link,actualCurrentPath,preservesCurve,carriedRoad,readShades);
''', '''        Func<SourceMaterialEffects96.AuthoredShadeIndex98>? readShades, bool indexPaths98 = false,
        bool capStart98 = true, bool capEnd98 = true)
    {
        if (!indexPaths98)
            return EmitSurveyorSource98(view,link,actualCurrentPath,preservesCurve,carriedRoad,readShades,capStart98,capEnd98);
''')
edit(SS, '''        try { return EmitSurveyorSource98(view,link,actualCurrentPath,preservesCurve,carriedRoad,readShades); }
''', '''        try { return EmitSurveyorSource98(view,link,actualCurrentPath,preservesCurve,carriedRoad,readShades,capStart98,capEnd98); }
''')
edit(SS, '''        Func<SourceMaterialEffects96.AuthoredShadeIndex98>? readShades)
    {
        if(actualCurrentPath.Count<2||PolylineLength(actualCurrentPath)<=0)''', '''        Func<SourceMaterialEffects96.AuthoredShadeIndex98>? readShades, bool capStart98 = true, bool capEnd98 = true)
    {
        if(actualCurrentPath.Count<2||PolylineLength(actualCurrentPath)<=0)''')
edit(SS, '''        else if(asset.Class=="other")BuildOtherSplines(view,placements,stats);
''', '''        else if(asset.Class=="other")BuildOtherSplines(view,placements,stats,capStart98,capEnd98);
''')

SG = "SurveyorSourceGeometry20.cs"
edit(SG, '''        SectionInfo[]? SampledSections);
    private readonly record struct PlainSplineEmission98(AuthoredRouteLink Link, SplineAssetInfo Asset,
        List<Vector3> Path, NativeRailCurve Curve, uint Sector, bool PreservesCurve, bool Bridge,
        bool RoadDeck, bool Memoize, bool ObserveSections);
''', '''        SectionInfo[]? SampledSections, bool CapStart98 = true, bool CapEnd98 = true);
    private readonly record struct PlainSplineEmission98(AuthoredRouteLink Link, SplineAssetInfo Asset,
        List<Vector3> Path, NativeRailCurve Curve, uint Sector, bool PreservesCurve, bool Bridge,
        bool RoadDeck, bool Memoize, bool ObserveSections, bool CapStart98 = true, bool CapEnd98 = true);
''')
edit(SG, '''                        produced=SplineBuilder.BuildSurveyorSourceWithShades98(view,input.Link,input.Path,
                            input.PreservesCurve,input.RoadDeck,readAuthoredShades,indexPaths98);
''', '''                        produced=SplineBuilder.BuildSurveyorSourceWithShades98(view,input.Link,input.Path,
                            input.PreservesCurve,input.RoadDeck,readAuthoredShades,indexPaths98,
                            input.CapStart98,input.CapEnd98);
''')
edit(SG, '''                    input.Curve,input.Sector,terrain.Grids,input.Bridge,input.RoadDeck,output.Proof!,
                    output.Meshes,output.SampledSections));
''', '''                    input.Curve,input.Sector,terrain.Grids,input.Bridge,input.RoadDeck,output.Proof!,
                    output.Meshes,output.SampledSections,input.CapStart98,input.CapEnd98));
''')
edit(SG, '''            foreach(var link in source.Links.Values.OrderBy(l=>l.Id))
''', '''            // Claude, 2 Dec 2026: an "other" spline (platform, wall, kerb) draws its authored initiator/terminator
            // only where its run is open, as Driver's BuildOtherSplines does over welded chains. A knot continues the
            // run when exactly two "other" links meet there and both use this link's style.
            var otherEnds98 = new Dictionary<uint, List<AuthoredRouteLink>>();
            foreach (var otherLink98 in source.Links.Values)
            {
                if (!_actual.SplineAssets.TryGetValue(otherLink98.Kuid, out var otherAsset98) || otherAsset98.Class != "other")
                    continue;
                foreach (uint end98 in new[] { otherLink98.Start, otherLink98.End })
                {
                    if (!otherEnds98.TryGetValue(end98, out var at98)) otherEnds98.Add(end98, at98 = new());
                    at98.Add(otherLink98);
                }
            }
            bool OpenOtherEnd98(uint knot98, AuthoredRouteLink owner98) =>
                !otherEnds98.TryGetValue(knot98, out var meeting98) || meeting98.Count != 2 ||
                meeting98.Any(other98 => other98.Kuid != owner98.Kuid);
            foreach(var link in source.Links.Values.OrderBy(l=>l.Id))
''')
edit(SG, '''                bool sameStyle = previous is not null && ReferenceEquals(asset, previous.Asset) &&
                    preservesCurve == previous.PreservesCurve && bridgeShape == previous.Bridge && roadDeck == previous.RoadDeck;
''', '''                bool capStart98 = asset.Class != "other" || OpenOtherEnd98(link.Start, link);
                bool capEnd98 = asset.Class != "other" || OpenOtherEnd98(link.End, link);
                bool sameStyle = previous is not null && ReferenceEquals(asset, previous.Asset) &&
                    preservesCurve == previous.PreservesCurve && bridgeShape == previous.Bridge && roadDeck == previous.RoadDeck &&
                    capStart98 == previous.CapStart98 && capEnd98 == previous.CapEnd98;
''')
edit(SG, '''                var input = new PlainSplineEmission98(link,asset,path,curve,state.Sector,preservesCurve,bridgeShape,
                    roadDeck,reusePlain,reusePlain && !sameTerrainOther && LocalPlainIndices());
''', '''                var input = new PlainSplineEmission98(link,asset,path,curve,state.Sector,preservesCurve,bridgeShape,
                    roadDeck,reusePlain,reusePlain && !sameTerrainOther && LocalPlainIndices(),capStart98,capEnd98);
''')

# The Add placement preview (the draft and the neighbours it refits) uses the same rule, counting the draft as one
# of the links at a knot it touches, so a platform continued from its open end shows no ramp at the new joint.
SP = "SurveyorSplinePlacement98.cs"
edit(SP, '''                var parts = SplineBuilder.BuildSurveyorSource20(view, link, path, projectionOwner.PreservesCurve, roadDeck);
''', '''                bool capStart98 = true, capEnd98 = true;
                if (selected.Class == "other" && packet.Source is { } graph98)
                {
                    // Claude, 2 Dec 2026: as SurveyorSourceGeometry20 publishes it, an end continues its run when
                    // exactly two "other" links of one style meet there; the draft being placed counts as one of them.
                    string draftStyle98 = FormattableString.Invariant(
                        $"{unchecked((int)span.Resource.PackedUser)}:{span.Resource.Content}");
                    bool Open98(uint? knot)
                    {
                        if (knot is not uint id) return true;
                        var meeting98 = new List<string>();
                        if (graph98.Knots.TryGetValue(id, out var point98))
                            foreach (uint handle98 in point98.Handles)
                                if (handle98 != uint.MaxValue && graph98.Links.TryGetValue(handle98, out var other98) &&
                                    _actual.SplineAssets.TryGetValue(other98.Kuid, out var otherAsset98) &&
                                    otherAsset98.Class == "other")
                                    meeting98.Add(other98.Kuid);
                        if (span.StartKnot == id || span.EndKnot == id) meeting98.Add(draftStyle98);
                        return meeting98.Count != 2 || meeting98.Any(kuid => kuid != selected.Kuid);
                    }
                    capStart98 = Open98(original is null ? span.StartKnot : original.Start);
                    capEnd98 = Open98(original is null ? span.EndKnot : original.End);
                }
                var parts = SplineBuilder.BuildSurveyorSource20(view, link, path, projectionOwner.PreservesCurve, roadDeck,
                    capStart98, capEnd98);
''')

# ---- 3. HUD Pantographs button ignores steam locomotives -------------------------------------------------------
add("TrainzLabWindow.SteamPantographHud98.cs")
DU = "TrainzLabWindow.DriverUi.cs"
edit(DU, '''bool pantographs98=live&&ActiveTrainHasPantographs98();DccButton("hud-pantographs","Pantographs",100,48,pantographs98?new Action(CyclePantographs98):null,pantographs98&&ActivePantographState98()!=0?"hud_btn_pantographs_on.png":"hud_btn_pantographs_off.png",pantographs98,pantographs98?null:PantographHudDisabledReason89());''',
     '''bool pantographs98=live&&ActiveTrainHasHudPantographs98();DccButton("hud-pantographs","Pantographs",100,48,pantographs98?new Action(CyclePantographs98):null,pantographs98&&ActivePantographState98()!=0?"hud_btn_pantographs_on.png":"hud_btn_pantographs_off.png",pantographs98,pantographs98?null:SteamPantographHudReason98()??PantographHudDisabledReason89());''')
