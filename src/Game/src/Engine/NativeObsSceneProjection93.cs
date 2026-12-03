using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed record NativeObsProjected93(NativeObsActor93 Actor,Vector3 RenderPosition,float RenderYawDegrees,NativeTrackCoordinate? ResolvedCoordinate,IReadOnlyList<int> PlacementIndices,bool Hidden)
{
    public bool DormantTrackside98 { get; init; }
    internal bool SignalTrigger98 { get; init; }
}

/// <summary>Existing source occurrence transforms are transported relative to
/// their actual original source frame. The saved native coordinate (with the
/// actual current native route) owns attached placement; no nearest-rail join.
/// Deleted actors retain masked slot indices but are removed from effective
/// native/script metadata. Thus rendering cannot masquerade as native deletion.</summary>
public sealed partial class NativeObsSceneProjection93
{
    private readonly Dictionary<string,byte[]> documents;
    private readonly Dictionary<(string Member, int Offset), NativeDomainKey93> sourceActorOffsets98;
    internal bool TryFindOriginalActorAtOffset98(string member, int offset, out NativeDomainKey93 actor) =>
        sourceActorOffsets98.TryGetValue((member, offset), out actor);
    private readonly HashSet<string> _retiredTracksideAliases98 = new(StringComparer.Ordinal);
    internal bool WasTracksideAliasRetired98(string id) => _retiredTracksideAliases98.Contains(id);
    public IReadOnlyList<SceneryPlacementData> Placements {get;}
    public IReadOnlyDictionary<NativeDomainKey93,NativeObsProjected93> Actors {get;}
    public IReadOnlySet<int> HiddenPlacements {get;}
    public IReadOnlyDictionary<string,string> DocumentHashes {get;}
    public IReadOnlyDictionary<string,NativeDomainKey93> ActorAliases {get;}
    public string SourceFingerprint {get;}
    internal IReadOnlyList<AuthoredProfileObject> AddedProfileTriggers98 { get; }
    internal IReadOnlySet<int> MovedTracksidePlacements98 { get; }
    internal IReadOnlySet<NativeDomainKey93>? StockJunctionMoves98 { get; }
    internal IReadOnlyDictionary<int,int> PlacementPrototypes97f11 { get; }
#if TRAINZLAB_SURVEYOR_90S1
    internal IReadOnlyDictionary<int, SurveyorSceneryPart97f11> InstalledSceneryParts98 { get; }
    internal IReadOnlyDictionary<string, IReadOnlyList<string>> InstalledTrackObjectMeshes98 { get; }
    internal IReadOnlyDictionary<string, float> InstalledTrackObjectBufferSpeeds98 { get; }
    internal IReadOnlySet<string> FreshDwarfSignalAliases98 { get; }
#endif
    public NativeObsSceneProjection93(NativeDomainBundle93 bundle,IReadOnlyList<SceneryPlacementData> originalPlacements,NativeOriginalDocuments93 originals,NativeAuthoredRouteBinding binding, NativeSceneryTemplateSet93? templates = null,
        bool retainLegacyAttachmentPoses = false, SceneAssets? installedSignalAssets98 = null,
        Func<uint,bool>? unchangedLegacyAttachmentHost98 = null,IReadOnlySet<NativeDomainKey93>? stockJunctionMoves98 = null,
        bool retainLegacyFreshDwarfs98 = false)
    {
        if(binding.Source.Sha256!=NativeDomainBytes93.Hash(bundle.CombinedTrack)||binding.Sectors?.TerrainSource93.SourceSha256!=bundle.Hashes["route/mapfile.gnd"])throw new InvalidDataException("Attached-owner projection requires the actual current native route/terrain owners.");
        StockJunctionMoves98=stockJunctionMoves98;
        var route=binding.Route;SourceFingerprint=bundle.Fingerprint;var originalDocuments=originals.Capture();
        var scenery=JsonNode.Parse(originalDocuments["source_scenery.json"])!.AsObject();var attachments=JsonNode.Parse(originalDocuments["source_attachments.json"])!.AsObject();
        var records=scenery["records"]!.AsArray();var attached=attachments["instances"]!.AsArray();
        string Member(JsonNode r)=>r["bank"]?.GetValue<string>()=="session"?"session/profile.obs":"route/mapfile.obs";
        var sourceRecords=records.ToDictionary(r=>new NativeDomainKey93(Member(r!),r!["recordId"]!.GetValue<uint>()),r=>r!.AsObject());
        var offsets=sourceRecords.ToDictionary(p=>(p.Key.Member,Offset:p.Value["recordOffset"]!.GetValue<int>()),p=>p.Key);
        sourceActorOffsets98=offsets;
        var sourceAttachments=attached.ToDictionary(r=>offsets[(Member(r!),r!["recordOffset"]!.GetValue<int>())],r=>r!.AsObject());
        var placements=originalPlacements.ToList();var hidden=new HashSet<int>();var projected=new Dictionary<NativeDomainKey93,NativeObsProjected93>();var rows=new JsonArray();var attachedRows=new JsonArray();
        var addedPrototypes=new Dictionary<NativeDomainKey93,NativeDomainKey93>();
        var profileTriggers = new List<AuthoredProfileObject>();
        AddedProfileTriggers98 = profileTriggers.AsReadOnly();
#if TRAINZLAB_SURVEYOR_90S1
        var installedParts = new Dictionary<int, SurveyorSceneryPart97f11>();
        InstalledSceneryParts98 = new ReadOnlyDictionary<int, SurveyorSceneryPart97f11>(installedParts);
        var installedScripts = new List<JsonObject>();
        var installedSpeedboards98 = new List<JsonObject>();
        var trackObjectMeshes98 = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        InstalledTrackObjectMeshes98 = trackObjectMeshes98;
        var trackObjectBufferSpeeds98 = new Dictionary<string, float>(StringComparer.Ordinal);
        InstalledTrackObjectBufferSpeeds98 = trackObjectBufferSpeeds98;
        var freshDwarfs = new HashSet<NativeDomainKey93>();
        var freshDwarfAliases = new HashSet<string>(StringComparer.Ordinal);
        FreshDwarfSignalAliases98 = freshDwarfAliases;
        Dictionary<TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid, InstalledSignals98.Entry>? sharedTrackObjects98 = null;
        Dictionary<TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid, InstalledSignals98.Entry>? fixedMarkers98 = null;
        Dictionary<TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid,InstalledSignals98.Entry>? installedSignals = null;
        JsonNode? installedAssembly = null;
        Dictionary<string, CompoundSpec98>? compoundSpecs = null, industrySpecs = null;
        var manualPointOwners = ResolveManualPointOwners98(bundle.Obs,binding);
        var addedCompounds = new List<CompoundOwner98>();
        IReadOnlyDictionary<string, DriverCompoundModels98.Entry>? compoundModels = null;
#endif
        var movedTrackside = new HashSet<int>();
        MovedTracksidePlacements98 = movedTrackside;
        var placementPrototypes = new Dictionary<int,int>();
        PlacementPrototypes97f11 = new ReadOnlyDictionary<int,int>(placementPrototypes);
        var relocated = new Dictionary<NativeDomainKey93,NativeDomainKey93>();
        foreach (var actor in bundle.Obs.Actors.Values)
            if (bundle.Obs.TryOriginalLayerMergeActor98(actor, out var original) && original.Key != actor.Key)
                relocated.Add(original.Key, actor.Key);
        foreach (var missing in sourceRecords.Keys.Except(bundle.Obs.Actors.Keys).Except(relocated.Keys))
            foreach (var index in sourceRecords[missing]["placementIndices"]!.AsArray())
                hidden.Add(index!.GetValue<int>());
        foreach(var actor in bundle.Obs.Actors.Values)
        {
            bool originalActor = bundle.Obs.TryOriginalLayerMergeActor98(actor, out var nativeOriginal);
            var prototypeKey = originalActor ? nativeOriginal.Key : actor.Key;
            bool existing=sourceRecords.TryGetValue(prototypeKey,out var record);
            bool dormantTrackside = bundle.Obs.IsDormantCarriedTrackside98(actor, binding.Source) ||
                bundle.Obs.IsCollapsedCarriedTrackside98(actor, binding);
            bool freshDwarf = false;
#if TRAINZLAB_SURVEYOR_90S1
            freshDwarf = !retainLegacyFreshDwarfs98 && !originalActor && FreshDwarfSignals98.Supports(actor);
            if (freshDwarf) freshDwarfs.Add(actor.Key);
            // MOCamera is a Surveyor helper. The Driver projection retains
            // its native frame without acquiring a world mesh.
            if (actor.Tag == 0x636d4f62 && actor.Resource == Surveyor.EditorIntegration.SurveyorCameraRecord98.Asset)
            {
                projected.Add(actor.Key,new(actor,World(actor.Position),Degrees(actor.YawBits),null,
                    System.Array.Empty<int>(),bundle.Layers.Hidden(actor.Layer)));
                continue;
            }
#endif
            if(!existing)
            {
#if TRAINZLAB_SURVEYOR_90S1
                if (!originalActor && actor.Tag == Surveyor.EditorIntegration.SurveyorManualJunctionWire98.Tag &&
                    !actor.HasPrimaryWindow)
                {
                    var manual = ProjectManualJunction98(actor,route,bundle.Layers.Hidden(actor.Layer),
                        manualPointOwners.Contains(actor.Key),installedSignalAssets98,placements,rows,attachedRows);
                    projected.Add(actor.Key,manual);
                    if (manual.Hidden) foreach (int index in manual.PlacementIndices) hidden.Add(index);
                    continue;
                }
                if (!originalActor && NativeObsPopulation93.OwnsCompositeTracks98(actor.Tag))
                {
                    if (installedSignalAssets98 is not null) compoundModels ??= DriverCompoundModels98.Read(installedSignalAssets98);
                    var model = compoundModels?.GetValueOrDefault(actor.Resource.ToString());
                    bool industry = actor.Tag == 0x6d494e44;
                    if (!industry || model?.Kind == "industry")
                    {
                        var compoundSpec = IsLocalRigidCompound98(installedSignalAssets98, actor)
                            ? LocalRigidCompoundSpec98(installedSignalAssets98, actor.Resource) : industry
                            ? (industrySpecs ??= LoadDriverCompoundSpecs98(originals.MapDirectory93, industry: true)).GetValueOrDefault(actor.Resource.ToString())
                            : (compoundSpecs ??= LoadDriverCompoundSpecs98(originals.MapDirectory93)).GetValueOrDefault(actor.Resource.ToString());
                        if (compoundSpec is null)
                            throw new NotSupportedException("Unverified original compound asset: " + actor.Resource);
                        var compound = ProjectDriverCompound98(actor, compoundSpec, bundle, binding,
                            originalPlacements, sourceRecords, placements, placementPrototypes, hidden, rows, model,
                            installedSignalAssets98, installedParts);
                        addedCompounds.Add(compound);
                        projected.Add(actor.Key, compound.Projection);
                        continue;
                    }
                }
#endif
                // Selected profile objects already have their own native consumer.
                // Without a route-export row they must not borrow route scenery metadata.
                if(actor.Key.Member=="session/profile.obs" &&
                    originalActor &&
                    installedSignalAssets98?.AuthoredObjects.Any(source=>source.RecordId==actor.Key.Id &&
                        source.Kuid==NativeDomainBytes93.Kuid(actor.Resource))==true)
                {
                    projected.Add(actor.Key,new(actor,World(actor.Position),Degrees(actor.YawBits),actor.Coordinate,
                        System.Array.Empty<int>(),bundle.Layers.Hidden(actor.Layer)));
                    continue;
                }
#if TRAINZLAB_SURVEYOR_90S1
                if (installedSignalAssets98 is { } authoredAssets &&
                    !originalActor &&
                    ProjectNewProfileMarker98(actor,bundle,authoredAssets,route) is { } marker)
                {
                    profileTriggers.Add(marker);
                    projected.Add(actor.Key,new(actor,marker.SerializedPosition,Degrees(actor.YawBits),marker.Coordinate,
                        System.Array.Empty<int>(),bundle.Layers.Hidden(actor.Layer)));
                    continue;
                }
#endif
                // build97: borrow any original of the same resource (the same class first, then the compact 'sbom' form),
                // preferring the same pitch/roll and no track attachment.
                var matches=sourceRecords.Keys.Where(k=>bundle.Obs.OriginalActors.TryGetValue(k,out var original)&&original.Resource==actor.Resource&&(original.Tag==actor.Tag||actor.Tag==0x6d4f424a&&original.Tag==0x6d6f6273))
                    .OrderBy(k=>{var o=bundle.Obs.OriginalActors[k];return (o.Tag==actor.Tag?0:1)+(o.Rotation1Bits!=actor.Rotation1Bits||o.Rotation2Bits!=actor.Rotation2Bits?2:0)+(sourceAttachments.ContainsKey(k)?4:0);}).ToArray();
#if TRAINZLAB_SURVEYOR_90S1
                bool installedScenery = !originalActor &&
                    (actor.Resource == InstalledBrickSound98.Key &&
                        installedSignalAssets98?.LocalAddons98.NightScenery98.ContainsKey(actor.Resource) == true ||
                     templates?.TryResolve(actor.Resource, out var installedResource) == true &&
                        installedResource.AnimatedParts97f11 is { });
#else
                const bool installedScenery = false;
#endif
                if (matches.Length == 0 || installedScenery)
                {
#if TRAINZLAB_SURVEYOR_90S1
                    if (installedSignalAssets98 is { } assets &&
                        TrainzLab.Engine.Surveyor.ManagedS1.SurveyorTrackside97.IsTrackside(actor.Tag) && !originalActor)
                    {
                        sharedTrackObjects98 ??= InstalledTrackObjects98.Read(assets);
                        sharedTrackObjects98.TryGetValue(actor.Resource, out var installed);
                        if (installed is null && TrainzLab.Engine.Surveyor.ManagedS1.SurveyorTrackside97.IsMark(actor.Resource))
                        {
                            fixedMarkers98 ??= InstalledTrackObjects98.ReadMarkers(assets);
                            fixedMarkers98.TryGetValue(actor.Resource, out installed);
                        }
                        if (installed is null && assets.MapId == NativeRouteContent111.NewRoute97f1 &&
                            actor.Tag == TrainzLab.Engine.Surveyor.ManagedS1.SurveyorTrackside97.Signal)
                        {
                            installedSignals ??= InstalledSignals98.Read(assets.AssetsDir);
                            installedAssembly ??= JsonNode.Parse(InstalledSignals98.ReadBlankAssembly(assets.AssetsDir))!["assets"];
                            installedSignals.TryGetValue(actor.Resource, out installed);
                        }
                        if (installed is not null)
                        {
                            var added = ProjectInstalledSignal98(actor,installed,installedAssembly,assets,route,placements,
                                bundle.Layers.Hidden(actor.Layer),rows,attachedRows,installedScripts,installedSpeedboards98,
                                installedParts);
                            projected.Add(actor.Key,added);
                            if (installed.MeshFiles98 is { } files)
                            {
                                string effectiveKey = LocalTrackSignal98.ScriptKuid(assets, actor.Resource);
                                trackObjectMeshes98.TryAdd(effectiveKey, files);
                                if (installed.BufferSpeed98 is { } buffer)
                                    trackObjectBufferSpeeds98.TryAdd(effectiveKey, buffer);
                            }
                            if (added.Hidden) foreach (int index in added.PlacementIndices) hidden.Add(index);
                            continue;
                        }
                    }
#endif
                    // A genuinely nonrendered native original remains a native
                    // object, not a fabricated mesh. Added objects need a real
                    // resource descriptor from the owning authoring factory.
                    if(originalActor){projected.Add(actor.Key,new(actor,World(actor.Position),Degrees(actor.YawBits),actor.Coordinate,System.Array.Empty<int>(),bundle.Layers.Hidden(actor.Layer)));continue;}
                    if(actor.Tag==0x6d4f424a&&templates is not null&&templates.TryResolve(actor.Resource,out var resource))
                    {
                        if(actor.Rotation1Bits!=0||actor.Rotation2Bits!=0)throw new InvalidDataException("New ordinary resource has no pitch/roll constructor contract.");
                        resource.ValidateResolved();var newPosition=World(actor.Position);float newYaw=Degrees(actor.YawBits);var newIndices=new List<int>();
                        for (int partIndex = 0; partIndex < resource.Pieces.Count; partIndex++)
                        {
                            var piece = resource.Pieces[partIndex];
                            int index = placements.Count;
#if TRAINZLAB_SURVEYOR_90S1
                            if (resource.AnimatedParts97f11?[partIndex] is { } animated &&
                                (animated.Night || animated.Frames is not null || animated.Kin98 is not null))
                                installedParts.Add(index, animated);
                            else
#endif
                            if (piece.Night)
                                throw new InvalidDataException("Ordinary runtime template unexpectedly acquired a night lifecycle.");
                            placements.Add(new() { MeshId = piece.MeshId, Position = newPosition,
                                YawDeg = newYaw, Scale = 1, Name = resource.Name, SourceAttached = false });
                            newIndices.Add(index);
                            if (bundle.Layers.Hidden(actor.Layer)) hidden.Add(index);
                        }
                        projected.Add(actor.Key,new(actor,newPosition,newYaw,null,newIndices.AsReadOnly(),bundle.Layers.Hidden(actor.Layer)));
                        rows.Add(new JsonObject{["bank"]=Bank(actor.Key),["recordOffset"]=actor.IdOffset+4,["recordId"]=actor.Key.Id,["tag"]="JBOm",["kuid"]=NativeDomainBytes93.Kuid(actor.Resource),["placementIndices"]=Array(newIndices)});continue;
                    }
#if TRAINZLAB_SURVEYOR_90S1
                    var missingPosition = World(actor.Position);
                    if (MissingSceneryOccurrence98.IsOrdinary(actor.Tag, actor.Resource) && actor.Coordinate is null &&
                        MissingSceneryOccurrence98.IsFinite(missingPosition))
                    {
                        projected.Add(actor.Key, new(actor, missingPosition, Degrees(actor.YawBits), null,
                            System.Array.Empty<int>(), bundle.Layers.Hidden(actor.Layer)));
                        continue;
                    }
#endif
                    throw new InvalidDataException("Added native actor has no original resource/class blueprint: "+actor.Key+" / "+actor.Resource);
                }
                prototypeKey=matches[0];record=sourceRecords[prototypeKey];addedPrototypes.Add(actor.Key,prototypeKey);
            }
            var prototype=bundle.Obs.OriginalActors[prototypeKey];
            // New ordinary scenery defaults to a zero height offset. The
            // animated prototype can have its exact original offset without
            // rotating the mesh or applying that height twice.
            bool newCargoShip = !existing && actor.Rotation1Bits == 0 && actor.Rotation2Bits == 0 &&
                TrainzLab.Engine.Surveyor.Native.SurveyorNativeActor.IsCargoShipHeightOffset97f11(
                    prototype.Tag, prototype.Resource, prototype.Rotation1Bits, prototype.Rotation2Bits);
            if ((actor.Rotation1Bits != prototype.Rotation1Bits || actor.Rotation2Bits != prototype.Rotation2Bits) && !newCargoShip)
                throw new InvalidDataException("Source occurrence frame cannot reinterpret changed native transform fields.");
            sourceAttachments.TryGetValue(prototypeKey,out var attachment);
            Vector3 before=attachment is not null?Vector(attachment["resolvedPosition"]??attachment["position"]!):World(prototype.Position);
            float beforeYaw=attachment?["yaw"]?.GetValue<float>()??Degrees(prototype.YawBits);
            Vector3 position=World(actor.Position);float yaw=Degrees(actor.YawBits);NativeTrackCoordinate? resolved=null;
            var sourceCoordinate93=actor.Coordinate;
            if(sourceCoordinate93 is null&&existing&&attachment is not null&&attachment["resolvedHandle"]is{}handle93)
            {
                // Some original scripted subclasses retain their coordinate in
                // the authenticated export rather than the common Actor parser.
                // Reuse it ONLY after proving the entire retained record is
                // identical apart from its actual decoded layer byte.
                byte[] before93=prototype.Record.Capture(),after93=actor.Record.Capture();int layer93=actor.LayerRecordOffset93;
                if(layer93<0||layer93!=prototype.LayerRecordOffset93||after93.Length!=before93.Length||layer93>=after93.Length)throw new InvalidDataException("Original attached subclass has no exact retained layer/record frame.");
                after93[layer93]=before93[layer93];
                if(!after93.AsSpan().SequenceEqual(before93))throw new InvalidDataException("Changed intrinsic attachment needs its actual native coordinate reader, not original exported coordinates.");
                sourceCoordinate93=new(checked((int)handle93.GetValue<uint>()),attachment["resolvedDistance"]!.GetValue<float>(),attachment["resolvedForward"]!.GetValue<bool>());
            }
            // build97: objects the original export positions by their serialized base (Outback level crossings: no trackside
            // offset) keep that pose; only track-attached trackside objects are re-placed on the current track.
            bool serializedBase97=attachment is null||attachment["trackside"] is null&&attachment["positionSource"]?.GetValue<string>()=="serialized-scenery-base";
            string? poseSource = attachment?["positionSource"]?.GetValue<string>();
            bool originalModePose = actor.Tag == 0x6a6e4f62 && poseSource == "original-saved-rail-and-mode-config";
            bool originalClassicAttachment = actor.Tag == 0x74734f32 &&
                poseSource is "original OBS8 attachment" or "original saved pose and coordinate";
            bool retainedLegacyPose = existing && attachment is not null &&
                (originalModePose || originalClassicAttachment || poseSource == "original serialized scenery pose; native coordinate retained independently") &&
                attachment["trackside"] is null && actor.Position == prototype.Position && actor.YawBits == prototype.YawBits &&
                sourceCoordinate93 is { } legacy &&
                attachment["handle"]?.GetValue<uint>() == unchecked((uint)legacy.Edge) &&
                attachment["distance"] is { } distance &&
                BitConverter.SingleToUInt32Bits(distance.GetValue<float>()) == BitConverter.SingleToUInt32Bits(legacy.Distance) &&
                attachment["forward"]?.GetValue<bool>() == legacy.Flipped &&
                (retainLegacyAttachmentPoses || legacy.Edge >= 0 &&
                    unchangedLegacyAttachmentHost98?.Invoke((uint)legacy.Edge) == true);
            bool movedStockJunction = StockJunctionMoves98?.Contains(actor.Key) == true;
            bool movedTypedTrackside = movedStockJunction || existing && (actor.Tag is 0x73674f62 or 0x74734f32) &&
                actor.Coordinate.HasValue && (actor.Coordinate != prototype.Coordinate ||
                    actor.Position != prototype.Position || actor.YawBits != prototype.YawBits);
            if (movedStockJunction && !dormantTrackside)
            {
                if (actor.Tag!=0x6a6e4f62 || sourceCoordinate93 is not { Edge: >= 0 } moved ||
                    !route.TryLength(moved.Edge,out float length) || moved.Distance<0f || moved.Distance>length)
                    throw new InvalidDataException("Moved stock junction has no valid native rail coordinate.");
                var tangent=route.Tangent(moved);
                yaw=MathHelper.RadiansToDegrees(MathF.Atan2(-tangent.X,tangent.Y));
                resolved=moved;
            }
            else if (retainedLegacyPose && !dormantTrackside)
            {
                position = before;
                yaw = beforeYaw;
                resolved = sourceCoordinate93;
            }
            else if (freshDwarf && attachment?["trackside"] is null &&
                sourceCoordinate93 is { Edge: >= 0 } dwarfCoordinate)
            {
                // This stock donor supplies a mesh frame but has no exported
                // lateral offset. The new Actor1 stores its own Surveyor pose.
                var normalized = NativeTrackTraversal.Advance(route, dwarfCoordinate, 0);
                if (!normalized.Completed)
                    throw new InvalidDataException("Fresh dwarf cannot traverse its saved source coordinate: " + actor.Key);
                resolved = normalized.Coordinate;
            }
            else if(!dormantTrackside&&sourceCoordinate93 is{} coordinate&&coordinate.Edge>=0&&!serializedBase97)
            {
                coordinate = NativeTrackTraversal.ClampAttachmentSectionEnd98(route, coordinate);
                var normalized=NativeTrackTraversal.Advance(route,coordinate,0);if(!normalized.Completed)throw new InvalidDataException("Attached native owner cannot traverse its actual saved source coordinate: "+actor.Key);
                resolved=normalized.Coordinate;var center=route.Position(normalized.Coordinate);var nativeDirection=route.Tangent(normalized.Coordinate);var direction=new Vector3(nativeDirection.X,nativeDirection.Z,-nativeDirection.Y);
                var right=new Vector3(-direction.Z,0,direction.X);if(right.LengthSquared<=1e-16f)throw new InvalidDataException("Attached native owner has no initialized planar tangent.");right.Normalize();
                if(attachment is null||attachment["trackside"] is null)throw new InvalidDataException("Attached native resource lacks its original model-local trackside offset: "+actor.Key+" tag "+actor.Tag.ToString("x8")+(existing?" existing":" added")+(attachment is null?" no attachment":" no trackside"));
                float offset=attachment["trackside"]!.GetValue<float>();if(!float.IsFinite(offset))throw new InvalidDataException("Original trackside resource offset is not finite.");
                if (!movedTypedTrackside) position=center+right*offset;
                yaw=MathHelper.RadiansToDegrees(MathF.Atan2(-direction.X,-direction.Z));
            }
            var delta=Matrix4.Invert(Matrix4.CreateRotationY(MathHelper.DegreesToRadians(beforeYaw))*Matrix4.CreateTranslation(before))*(Matrix4.CreateRotationY(MathHelper.DegreesToRadians(yaw))*Matrix4.CreateTranslation(position));
            var indices=new List<int>();foreach(var value in record!["placementIndices"]!.AsArray())
            {
                int old=value!.GetValue<int>();if(old<0||old>=originalPlacements.Count)throw new InvalidDataException("Original native source occurrence is outside the actual placement list.");
                var p=originalPlacements[old];int index=existing?old:placements.Count;
                int mesh = p.MeshId;
#if TRAINZLAB_SURVEYOR_90S1
                if (movedStockJunction && !actor.HasPrimaryWindow && installedSignalAssets98 is { } stockAssets &&
                    Surveyor.EditorIntegration.SurveyorManualJunctionWire98.Supports(actor.Resource) &&
                    Surveyor.ManagedS1.SurveyorManualJunctionTracksideCatalogue98.TryGetPassiveMesh98(stockAssets,actor.Resource,out int passive) &&
                    record["placementIndices"]!.AsArray().Count==1) mesh=passive;
#endif
                var transformed = retainedLegacyPose ? p : new SceneryPlacementData
                {
                    MeshId = mesh, Position = Vector3.TransformPosition(p.Position, delta), YawDeg = p.YawDeg + yaw - beforeYaw,
                    Scale = p.Scale, Name = p.Name, SourceAttached = !dormantTrackside && actor.Coordinate is not null
                };
                if (existing)
                {
                    placements[index] = transformed;
                    if (movedTypedTrackside) movedTrackside.Add(index);
                }
                else
                {
                    placements.Add(transformed);
                    placementPrototypes.Add(index, old);
                }
                indices.Add(index);
                if(bundle.Layers.Hidden(actor.Layer))hidden.Add(index);
            }
            bool isHidden=bundle.Layers.Hidden(actor.Layer);
            var result = new NativeObsProjected93(actor, position, yaw, resolved, indices.AsReadOnly(), isHidden)
            {
                DormantTrackside98 = dormantTrackside
            };
            projected.Add(actor.Key,result);
            var current=record.DeepClone().AsObject();current["bank"]=Bank(actor.Key);current["tag"]=System.Text.Encoding.ASCII.GetString(BitConverter.GetBytes(actor.Tag));current["recordOffset"]=actor.IdOffset+4;current["recordId"]=actor.Key.Id;current["placementIndices"]=Array(indices);rows.Add(current);
            if (movedStockJunction && !actor.HasPrimaryWindow) current["manualModeMeshes98"]=new JsonArray();
            if(attachment is not null)
            {
                var a=attachment.DeepClone().AsObject();a["bank"]=Bank(actor.Key);a["recordOffset"]=actor.IdOffset+4;a["name"]=actor.Name;a["position"]=Position(actor.Position);a["resolvedPosition"]=Vector(position);a["rotation"]=BitConverter.UInt32BitsToSingle(actor.YawBits);a["yaw"]=yaw;a["placementIndices"]=Array(indices);
                if(actor.Coordinate is{} raw){a["handle"]=unchecked((uint)raw.Edge);a["distance"]=raw.Distance;a["forward"]=raw.Flipped;}
                if(actor.CoordinateOffset is{}sourceOffset)a["sourceOffset"]=sourceOffset;
                if(actor.TracksideOffset is{}tracksideOffset)a["tracksideOffset"]=tracksideOffset;
                a["legacy"]=actor.HasPrimaryWindow;
                if(actor.HasPrimaryWindow){a["legacyRangeWords"]=new JsonArray(JsonValue.Create(actor.InnerBits),JsonValue.Create(actor.OuterBits));a["legacyRangeFloats"]=new JsonArray(JsonValue.Create(BitConverter.UInt32BitsToSingle(actor.InnerBits)),JsonValue.Create(BitConverter.UInt32BitsToSingle(actor.OuterBits)));}
                if (dormantTrackside)
                {
                    a["native_attachment_dormant"] = true;
                    a.Remove("resolvedHandle");
                    a.Remove("resolvedDistance");
                    a.Remove("resolvedForward");
                }
                else if(resolved is{} c){a["resolvedHandle"]=(uint)c.Edge;a["resolvedDistance"]=c.Distance;a["resolvedForward"]=c.Flipped;}
                attachedRows.Add(a);
            }
        }
#if TRAINZLAB_SURVEYOR_90S1
        DriverCompoundSpinners98 = addedCompounds
            .SelectMany(owner => owner.SpinnerPlacements.Select(index => (index, owner.Projection.Actor.Key)))
            .ToDictionary(part => part.index, part => part.Key);
        DriverCrossingParts98 = DriverCrossingParts(addedCompounds);
        DriverOtherCompoundOwners98 = addedCompounds.Where(owner => owner.Spec.Kind is "industry" or "fixedtrack")
            .Select(owner => new NativeRouteResourceAcquisition.SceneOwner(owner.Spec.Kind == "industry" ? "DNIm" : "TXFm",
                owner.Projection.Actor.IdOffset + 4,
                NativeDomainBytes93.Kuid(owner.Projection.Actor.Resource), owner.Links.Select(link => link.Id).ToArray(),
                owner.Projection.PlacementIndices) { Bank98 = Bank(owner.Projection.Actor.Key) }).ToArray();
        if (addedCompounds.Any(owner => owner.Spec.Kind == "mocrossing") &&
            !originalDocuments.ContainsKey("crossing_data.json"))
            throw new InvalidDataException("Original route has no crossing metadata authority.");
        if (addedCompounds.Any(owner => owner.Spec.Kind == "turntable") &&
            !originalDocuments.ContainsKey("special_records.json"))
            throw new InvalidDataException("Original route has no turntable metadata authority.");
#endif
        scenery["records"]=rows;attachments["instances"]=attachedRows;documents=originalDocuments.ToDictionary(p=>p.Key,p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);
        documents["source_scenery.json"]=JsonSerializer.SerializeToUtf8Bytes(scenery);documents["source_attachments.json"]=JsonSerializer.SerializeToUtf8Bytes(attachments);
        if(documents.TryGetValue("trackside_scripts.json",out var scriptBytes))documents["trackside_scripts.json"]=ProjectScripts(scriptBytes,sourceRecords,projected,addedPrototypes,relocated,NativeMapNameSource.Load(originals.MapDirectory93),bundle.Obs.OriginalActors,originalPlacements,_retiredTracksideAliases98);
#if TRAINZLAB_SURVEYOR_90S1
        if (installedScripts.Count > 0)
        {
            var scriptDoc=JsonNode.Parse(documents["trackside_scripts.json"])!.AsObject();
            var scriptRows=scriptDoc["objects"]!.AsArray();
            foreach (var row in installedScripts) scriptRows.Add(row);
            documents["trackside_scripts.json"]=JsonSerializer.SerializeToUtf8Bytes(scriptDoc);
        }
        if (freshDwarfs.Count > 0)
            documents["trackside_scripts.json"] = FreshDwarfSignals98.Promote(
                documents["trackside_scripts.json"], freshDwarfs, projected, freshDwarfAliases);
#endif
        if(documents.TryGetValue("speedboards.json",out var speedBytes))
        {
            var speed=JsonNode.Parse(speedBytes)!.AsObject();var objects=new JsonArray();
            foreach(var r in speed["objects"]!.AsArray())
            {
                int old=r!["recordOffset"]!.GetValue<int>();if(!offsets.TryGetValue(("route/mapfile.obs",old),out var key)||!projected.TryGetValue(key,out var owner))continue;
                var row=r.DeepClone().AsObject();row["recordOffset"]=owner.Actor.IdOffset+4;row["position"]=Vector(owner.RenderPosition);row["rotation"]=BitConverter.UInt32BitsToSingle(owner.Actor.YawBits);if(owner.ResolvedCoordinate is{}c)row["host"]=(uint)c.Edge;objects.Add(row);
            }
            foreach(var pair in addedPrototypes) // build97: placed speed signs
            {
                if(!sourceRecords.TryGetValue(pair.Value,out var proto97)||!projected.TryGetValue(pair.Key,out var owner97))continue;int protoOffset97=proto97["recordOffset"]!.GetValue<int>();
                foreach(var r in speed["objects"]!.AsArray())
                {
                    if(r!["recordOffset"]!.GetValue<int>()!=protoOffset97)continue;
                    var row=r.DeepClone().AsObject();row["id"]="speedboard:native:"+Bank(pair.Key)+":"+pair.Key.Id;row["recordOffset"]=owner97.Actor.IdOffset+4;row["position"]=Vector(owner97.RenderPosition);row["rotation"]=BitConverter.UInt32BitsToSingle(owner97.Actor.YawBits);if(owner97.ResolvedCoordinate is{}c97)row["host"]=(uint)c97.Edge;objects.Add(row);break;
                }
            }
#if TRAINZLAB_SURVEYOR_90S1
            foreach (var installed in installedSpeedboards98) objects.Add(installed);
#endif
            speed["objects"]=objects;documents["speedboards.json"]=JsonSerializer.SerializeToUtf8Bytes(speed);
        }
        if(documents.TryGetValue("crossing_data.json",out var crossingBytes))
        {
            var crossing=JsonNode.Parse(crossingBytes)!.AsObject();var currentRows=new JsonArray();
            foreach(var node in crossing["instances"]!.AsArray())
            {
                string kuid=node!["kuid"]!.GetValue<string>();
                var matches=bundle.Obs.OriginalActors.Values.Where(a=>a.Tag==0x6f624372&&NativeDomainBytes93.Kuid(a.Resource)==kuid&&RoundedEqual(a.Position,node["pos_gl"]!)).ToArray();
                if(matches.Length!=1)throw new InvalidDataException("Original crossing metadata has no exact resource/serialized-pose native source join.");
                if(!projected.TryGetValue(matches[0].Key,out var owner))continue;
                var row=node.DeepClone().AsObject();row["native_source_member"]=owner.Actor.Key.Member;row["native_source_id"]=owner.Actor.Key.Id;row["pos_gl"]=Vector(owner.RenderPosition);row["rot_deg"]=owner.RenderYawDegrees;
                foreach(var link in row["attached"]!.AsArray())
                {
                    uint handle=link!["handle"]!.GetValue<uint>();if(!binding.Source.Links.TryGetValue(handle,out var sourceLink)||!route.TryLength(checked((int)handle),out float length))throw new InvalidDataException("Live crossing still owns a retired native track handle.");
                    link["knotA"]=sourceLink.Start;link["knotB"]=sourceLink.End;link["a"]=Vector(route.Position(new((int)handle,0,true)));link["b"]=Vector(route.Position(new((int)handle,length,true)));link["mid"]=Vector(route.Position(new((int)handle,length*.5f,true)));
                }
                currentRows.Add(row);
            }
#if TRAINZLAB_SURVEYOR_90S1
            foreach (var owner in addedCompounds.Where(owner => owner.Spec.Kind == "mocrossing"))
                AppendDriverCrossing98(owner, currentRows, attachedRows);
            if (addedCompounds.Count > 0)
                documents["source_attachments.json"] = JsonSerializer.SerializeToUtf8Bytes(attachments);
#endif
            crossing["instances"]=currentRows;documents["crossing_data.json"]=JsonSerializer.SerializeToUtf8Bytes(crossing);
        }
        if(documents.TryGetValue("special_records.json",out var specialBytes))
        {
            var currentRows=new JsonArray();foreach(var node in JsonNode.Parse(specialBytes)!.AsArray())
            {
                var key=new NativeDomainKey93("route/mapfile.obs",node!["recordId"]!.GetValue<uint>());if(!projected.TryGetValue(key,out var owner))continue;
                var row=node.DeepClone().AsObject();
                if (installedSignalAssets98?.RouteQuickDrive115 is not null && row["offset"] is { } originalOffset)
                    row["originalSourceOffset98"] = originalOffset.DeepClone();
                row["offset"]=owner.Actor.IdOffset+4;row["native_source_member"]=key.Member;row["native_source_id"]=key.Id;
                // point2 and subclass data stay their actual serialized source
                // data; moving an Actor is not permission to move a camera aim.
                if(row["point1"] is not null)row["point1"]=Position(owner.Actor.Position);
                if(row["position"] is not null)row["position"]=Position(owner.Actor.Position);
                currentRows.Add(row);
            }
#if TRAINZLAB_SURVEYOR_90S1
            foreach (var owner in addedCompounds.Where(owner => owner.Spec.Kind == "turntable"))
                AppendDriverTurntable98(owner, currentRows);
#endif
            documents["special_records.json"]=JsonSerializer.SerializeToUtf8Bytes(currentRows);
        }
        var aliases=new Dictionary<string,NativeDomainKey93>(StringComparer.Ordinal);
        if(documents.TryGetValue("trackside_scripts.json",out var aliasBytes))
        {
            using var aliasDoc=JsonDocument.Parse(aliasBytes);foreach(var row in aliasDoc.RootElement.GetProperty("objects").EnumerateArray())
                if(row.TryGetProperty("native_source_member",out var member)&&row.TryGetProperty("native_source_id",out var id))aliases.Add("route:"+row.GetProperty("id").GetString(),new(member.GetString()!,id.GetUInt32()));
        }
        Placements=placements.AsReadOnly();Actors=new ReadOnlyDictionary<NativeDomainKey93,NativeObsProjected93>(projected);HiddenPlacements=hidden;ActorAliases=new ReadOnlyDictionary<string,NativeDomainKey93>(aliases);DocumentHashes=new ReadOnlyDictionary<string,string>(documents.ToDictionary(p=>p.Key,p=>NativeDomainBytes93.Hash(p.Value),StringComparer.Ordinal));
    }
    private static byte[] ProjectScripts(byte[] encoded,IReadOnlyDictionary<NativeDomainKey93,JsonObject> records,IReadOnlyDictionary<NativeDomainKey93,NativeObsProjected93> actors,IReadOnlyDictionary<NativeDomainKey93,NativeDomainKey93> added,IReadOnlyDictionary<NativeDomainKey93,NativeDomainKey93> relocated,NativeMapNameSource originalNames,IReadOnlyDictionary<NativeDomainKey93,NativeObsActor93> originalActors,IReadOnlyList<SceneryPlacementData> originalPlacements,HashSet<string> retiredTracksideAliases)
    {
        var doc=JsonNode.Parse(encoded)!.AsObject();var aliases=new Dictionary<string,NativeDomainKey93>(StringComparer.Ordinal);var rows=new JsonArray();
        // Script 'scenery:N' indices belong to their export family, NOT the
        // complete Scene placement array. Join the retained original native
        // alias authority and resource, never another family's numeric index.
        foreach(var node in doc["objects"]!.AsArray())
        {
            string id=node!["id"]!.GetValue<string>();
            string? kuid=node["asset"]?["kuid"]?.GetValue<string>();
            if(kuid is null)continue; // Topology-only rows are not native actors.
            var matches=originalNames.TryActor("route:"+id,out var name)&&name.Family!=NativeMapNameFamily.Generic?originalActors.Where(p=>p.Key.Id==name.Identity&&NativeDomainBytes93.Kuid(p.Value.Resource)==kuid).Select(p=>p.Key).ToArray():System.Array.Empty<NativeDomainKey93>();
            if(matches.Length==0&&node["host"]?["sourceRecordId"]is{}explicitId93)
                matches=originalActors.Where(p=>p.Key.Id==explicitId93.GetValue<uint>()&&NativeDomainBytes93.Kuid(p.Value.Resource)==kuid).Select(p=>p.Key).ToArray();
            if(matches.Length==0&&node["world_pos"]is{}position)
            {
                bool Same(Vector3 p)=>Math.Round((double)p.X,3,MidpointRounding.ToEven)==position[0]!.GetValue<double>()&&Math.Round((double)p.Y,3,MidpointRounding.ToEven)==position[1]!.GetValue<double>()&&Math.Round((double)p.Z,3,MidpointRounding.ToEven)==position[2]!.GetValue<double>();
                matches=records.Where(p=>originalActors.TryGetValue(p.Key,out var source)&&NativeDomainBytes93.Kuid(source.Resource)==kuid&&p.Value["placementIndices"]!.AsArray().Any(i=>Same(originalPlacements[i!.GetValue<int>()].Position))).Select(p=>p.Key).Distinct().ToArray();
            }
            if(matches.Length!=1)throw new InvalidDataException("Original script alias has no unique native bank/resource owner: "+id);
            aliases.Add(id,matches[0]);
        }
        foreach(var node in doc["objects"]!.AsArray())
        {
            var row=node!.DeepClone().AsObject();string id=row["id"]!.GetValue<string>();
            if(aliases.TryGetValue(id,out var key))
            {
                var current = relocated.GetValueOrDefault(key,key);
                if(!actors.TryGetValue(current,out var actor))
                {
                    if (originalActors[key].Tag is 0x6a6e4f62 or 0x73674f62 or 0x74734f32) retiredTracksideAliases.Add(id);
                    continue;
                }
                row["world_pos"]=Vector(actor.RenderPosition);row["yaw"]=actor.RenderYawDegrees;row["native_source_member"]=current.Member;row["native_source_id"]=current.Id;
                if (actor.DormantTrackside98)
                {
                    row["native_attachment_dormant"] = true;
                    row.Remove("host");
                }
                else if(actor.ResolvedCoordinate is{}c&&row["host"] is JsonObject host){host["source_handle"]=(uint)c.Edge;host["source_distance"]=c.Distance;host["facing"]=c.Flipped?1:-1;host.Remove("edge");host.Remove("t");host.Remove("snap_m");}
            }
            rows.Add(row);
        }
        foreach(var pair in added)
        {
            var owner=actors[pair.Key];int copy97=0; // build97: a placed signal whose original has several script rows (heads)
            foreach(var node in doc["objects"]!.AsArray())
            {
                string oldId=node!["id"]!.GetValue<string>();int marker=oldId.LastIndexOf(":scenery:",StringComparison.Ordinal);
                if(!aliases.TryGetValue(oldId,out var prototype)||prototype!=pair.Value)continue;
                var row=node.DeepClone().AsObject();row["id"]=(marker>=0?oldId[..marker]:oldId)+":native:"+Bank(pair.Key)+":"+pair.Key.Id+(copy97++>0?"#"+copy97:"");row["world_pos"]=Vector(owner.RenderPosition);row["yaw"]=owner.RenderYawDegrees;row["native_source_member"]=pair.Key.Member;row["native_source_id"]=pair.Key.Id;
                if(owner.ResolvedCoordinate is{}c&&row["host"] is JsonObject host){host["source_handle"]=(uint)c.Edge;host["source_distance"]=c.Distance;host["facing"]=c.Flipped?1:-1;host.Remove("edge");host.Remove("t");host.Remove("snap_m");}
                rows.Add(row);
            }
        }
        doc["objects"]=rows;return JsonSerializer.SerializeToUtf8Bytes(doc);
    }
    public byte[] Document(string name)=>(byte[])documents[name].Clone();
    private static string Bank(NativeDomainKey93 k)=>k.Member.StartsWith("session/",StringComparison.Ordinal)?"session":"route";
    private static float Degrees(uint bits)=>MathHelper.RadiansToDegrees(BitConverter.UInt32BitsToSingle(bits));
    private static Vector3 World(TrainzLab.Engine.Surveyor.Native.SurveyorNativeCoordinate p)=>new((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
    private static JsonArray Position(TrainzLab.Engine.Surveyor.Native.SurveyorNativeCoordinate p)=>new(JsonValue.Create(p.SectorX*720d+p.X),JsonValue.Create((double)p.Z),JsonValue.Create(-(p.SectorY*720d+p.Y)));
    private static Vector3 Vector(JsonNode n)=>new(n[0]!.GetValue<float>(),n[1]!.GetValue<float>(),n[2]!.GetValue<float>());
    private static JsonArray Vector(Vector3 p)=>new(JsonValue.Create(p.X),JsonValue.Create(p.Y),JsonValue.Create(p.Z));
    private static JsonArray Array(IEnumerable<int> values)=>new(values.Select(i=>(JsonNode?)JsonValue.Create(i)).ToArray());
    private static bool RoundedEqual(TrainzLab.Engine.Surveyor.Native.SurveyorNativeCoordinate p,JsonNode n)=>Math.Round(p.SectorX*720d+p.X,3,MidpointRounding.ToEven)==n[0]!.GetValue<double>()&&Math.Round((double)p.Z,3,MidpointRounding.ToEven)==n[1]!.GetValue<double>()&&Math.Round(-(p.SectorY*720d+p.Y),3,MidpointRounding.ToEven)==n[2]!.GetValue<double>();
}
