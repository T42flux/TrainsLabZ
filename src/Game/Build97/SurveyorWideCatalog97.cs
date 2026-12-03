using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine
{
    public sealed partial class Scene
    {
        /// <summary>build97: the placement is a static day occurrence (not night-only, not animated) that the Surveyor can take over.</summary>
        internal bool SurveyorStaticDay97(int placement)=>_surveyorOccurrences21.TryGetValue(placement,out var o)&&!o.Night&&!o.Animated;
        /// <summary>build97: the yaw (degrees) the Scene actually draws this placement with.</summary>
        internal float SurveyorDrawnYaw97(int placement)=>placement>=0&&placement<_sceneryYaws.Length?_sceneryYaws[placement]:Assets.Placements[placement].YawDeg;
    }
}
#endif

namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    /// <summary>build97: what the wide object catalog needs from the loaded Scene.</summary>
    public sealed record SurveyorWideInputs97(SurveyorSceneBindings RouteBindings,IReadOnlyList<SceneryPlacementData> Placements,
        Func<int,bool> StaticDay,Func<int,float> DrawnYawDeg,HashSet<uint> SceneRouteIds)
    {
        /// <summary>Record IDs of the packaged session OBS (player-placed trackside objects are the others).</summary>
        public HashSet<uint> SceneSessionIds {get;init;}=new();
#if TRAINZLAB_SURVEYOR_90S1
        internal Func<int, SurveyorSceneryPart97f11?>? AnimationPart97f11 { get; init; }
        internal IReadOnlyDictionary<int, Matrix4> TracksidePlacementFrames98 { get; init; } = new Dictionary<int, Matrix4>();
        internal int BuiltInMeshCount98 { get; init; } = int.MaxValue;
        internal IReadOnlyDictionary<SurveyorNativeKuid,SurveyorGlobalPalette97f10.Entry> LocalScenery98 { get; init; }
            = new Dictionary<SurveyorNativeKuid,SurveyorGlobalPalette97f10.Entry>();
        internal IEnumerable<SurveyorNativeKuid> LocalSceneryNames98 { get; init; } = Array.Empty<SurveyorNativeKuid>();
        internal IReadOnlyDictionary<SurveyorNativeKuid,SurveyorS1Resource> AnimatedScenery98 { get; init; }
            = new Dictionary<SurveyorNativeKuid,SurveyorS1Resource>();
        internal IReadOnlyList<SurveyorS1Resource> CompoundPalette98 { get; init; } = Array.Empty<SurveyorS1Resource>();
        internal IReadOnlyList<SurveyorTracksideTemplate97> InstalledTrackside98 { get; init; }=Array.Empty<SurveyorTracksideTemplate97>();
#endif
    }

    public sealed partial class SurveyorS1Resource
    {
        private Matrix4[]? _locals97;
        private bool _validated97;
        /// <summary>build97: part transforms relative to the object (multi-part scenery); null = every part at the object origin.</summary>
        internal IReadOnlyList<Matrix4>? Locals97=>_locals97;
        internal bool Wide97 {get;private set;}
        internal static SurveyorS1Resource FromScenePrototype97(SurveyorNativeKuid key,string name,uint yawStep,IReadOnlyList<(int MeshId,MeshData Mesh,Matrix4 Local)> pieces,
#if TRAINZLAB_SURVEYOR_90S1
            IReadOnlyList<SurveyorSceneryPart97f11>? animationParts = null
#else
            object? animationParts = null
#endif
            )
        {
            if(pieces.Count==0)throw new NotSupportedException("No drawable parts.");
            var list=new List<(int,MeshData,bool)>();
            for (int i = 0; i < pieces.Count; i++)
            {
                var part = pieces[i];
                Validate(part.Mesh);
#if TRAINZLAB_SURVEYOR_90S1
                list.Add((part.MeshId, part.Mesh, animationParts?[i].Night ?? false));
#else
                list.Add((part.MeshId, part.Mesh, false));
#endif
            }
            var resource=new SurveyorS1Resource(key,name,yawStep,"scene-prototype-97",list);
            foreach(var p in pieces)resource._simpleGeometry18.TryAdd(p.MeshId,GeometryHash18(p.Mesh));
            resource._locals97=pieces.Select(p=>p.Local).ToArray();resource.Wide97=true;
            return resource;
        }
    }

#if TRAINZLAB_SURVEYOR_90S1
    internal sealed record SurveyorOriginalScenery98(SurveyorNativeActor Actor,
        (int MeshId, MeshData Mesh, SurveyorSceneryPart97f11 Part)[] Parts);
#endif

    public sealed partial class SurveyorS1Catalog
    {
        private SurveyorS1Resource[]? _palette97;
        /// <summary>build97: route-bank original objects the editor draws and edits (null = the old rule: every JBOm with an admitted resource).</summary>
        internal HashSet<uint>? ClaimedRouteActors97 {get;private set;}
        /// <summary>build97: record IDs of the Scene's original route OBS (objects drawn by the Scene itself).</summary>
        internal HashSet<uint>? SceneRouteIds97 {get;private set;}
        internal string? RouteObsSha97 {get;private set;}
        internal void SetRoute97(HashSet<uint> claimed,string routeObsSha,HashSet<uint> sceneRouteIds){ClaimedRouteActors97=claimed;RouteObsSha97=routeObsSha;SceneRouteIds97=sceneRouteIds;}
        internal bool TryResolve97(SurveyorNativeKuid key,out SurveyorS1Resource resource)=>_resources.TryGetValue(key,out resource!);
        internal int Count97=>_resources.Count;
#if TRAINZLAB_SURVEYOR_90S1
        internal Dictionary<uint, SurveyorOriginalScenery98> OriginalScenery98 { get; } = new();
        internal IReadOnlySet<SurveyorNativeKuid> NamedScenery98 { get; private set; } = new HashSet<SurveyorNativeKuid>();
        internal void SetNamedScenery98(IEnumerable<SurveyorNativeKuid> installed) =>
            NamedScenery98 = installed.Where(_resources.ContainsKey).ToHashSet();
#endif
    }

    /// <summary>build97: every plain scenery object of the route (mOBJ 'JBOm' and the compact static 'sbom' form) in the
    /// Objects palette. Parts come from an existing original of the same resource exactly as the Scene draws it; existing
    /// originals are taken over only when their own drawing matches those parts (upright, static day parts) - the rest
    /// stay drawn by the Scene and read-only, so nothing moves when the editor opens.</summary>
    internal static partial class SurveyorWideCatalog97
    {
        internal const uint JBOm=0x6d4f424a,Sbom=0x6d6f6273;
        internal static Matrix4 PoseModel(SurveyorNativeCoordinate p,uint yawBits)
            => PoseModel(p, Matrix4.CreateRotationY(BitConverter.UInt32BitsToSingle(yawBits)));

        internal static Matrix4 PoseModel(SurveyorNativeCoordinate p, Matrix4 orientation)
            => orientation * Matrix4.CreateTranslation(new Vector3((float)(p.SectorX * 720d + p.X), p.Z, -(float)(p.SectorY * 720d + p.Y)));
        internal static Matrix4 ActorModel(SurveyorNativeActor a)
        {
            var p=a.Position;var world=new Vector3((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
            return Matrix4.CreateRotationY(BitConverter.UInt32BitsToSingle(a.YawBits))*Matrix4.CreateTranslation(world);
        }
        private static Matrix4 PlacementModel(SurveyorWideInputs97 inputs,int index, bool useNativeOrientation = false)
        {
            var p=inputs.Placements[index];float scale=p.Scale==0f?1f:p.Scale;
            var orientation = useNativeOrientation && p.NativeSceneryOrientation98 is { } rotation
                ? Matrix4.CreateFromQuaternion(rotation)
                : Matrix4.CreateRotationY(MathHelper.DegreesToRadians(inputs.DrawnYawDeg(index)));
            return Matrix4.CreateScale(scale) * orientation * Matrix4.CreateTranslation(p.Position);
        }
        private static bool Near(Matrix4 a,Matrix4 b)
        {
            for(int r=0;r<4;r++)for(int c=0;c<4;c++){float tolerance=r==3?0.05f:0.002f;if(MathF.Abs(a[r,c]-b[r,c])>tolerance)return false;}
            return true;
        }
        private static bool Claimable(SurveyorSceneActorBinding actor,List<(int MeshId,MeshData Mesh,Matrix4 Local)> pieces,SurveyorWideInputs97 inputs)
        {
            if(actor.Actor.Rotation1Bits!=0||actor.Actor.Rotation2Bits!=0||actor.PlacementIndices.Length!=pieces.Count)return false;
            var model=ActorModel(actor.Actor);
            for(int j=0;j<pieces.Count;j++)
            {
                int index=actor.PlacementIndices[j];
                if(index<0||index>=inputs.Placements.Count||!inputs.StaticDay(index)||inputs.Placements[index].MeshId!=pieces[j].MeshId)return false;
                if(!Near(pieces[j].Local*model,PlacementModel(inputs,index)))return false;
            }
            return true;
        }
        private static string Label(SurveyorNativeKuid key,JsonElement? asset,Func<string,string,string,byte[]> read)
        {
            try
            {
                if(asset is{} row && row.TryGetProperty("archive", out var archive) &&
                    row.TryGetProperty("directory", out var directory))
                {
                    var config=new SurveyorNativeConfig(read(archive.GetString()!,directory.GetString()!,"config.chump"));
                    foreach(string field in new[]{"username","asset-filename"})
                        if(config.Fields.Count(f=>f.Name==field)==1){string text=config.ReadText(field);if(text.Length>0)return text;}
                }
            }
            catch(Exception e)when(e is IOException or InvalidDataException or NotSupportedException or UnauthorizedAccessException or ArgumentException){}
            if(asset is{} named&&named.TryGetProperty("name",out var name)&&name.GetString() is{Length:>0} text2)return text2;
            return key.ToString();
        }
        private static uint YawStep(JsonElement? asset,Func<string,string,string,byte[]> read)
        {
            const uint degree=0x3c8efa35;
            try
            {
                if(asset is not{} row || !row.TryGetProperty("archive", out var archive) ||
                    !row.TryGetProperty("directory", out var directory)) return degree;
                var config=new SurveyorNativeConfig(read(archive.GetString()!,directory.GetString()!,"config.chump"));
                var rotation=config.Fields.Where(f=>f.Name=="rotstep").ToArray();
                if(rotation.Length!=1||rotation[0].Value.Length!=4||rotation[0].Kind is not(1 or 2))return degree;
                float degrees=rotation[0].Kind==1?NativeBytes.I32(rotation[0].Value,0):NativeBytes.F32(rotation[0].Value,0);
                if(!float.IsFinite(degrees)||degrees<0)return degree;
                return BitConverter.SingleToUInt32Bits(degrees*BitConverter.UInt32BitsToSingle(degree));
            }
            catch(Exception e)when(e is IOException or InvalidDataException or NotSupportedException or UnauthorizedAccessException or ArgumentException){return degree;}
        }
#if TRAINZLAB_SURVEYOR_90S1
        internal static List<SurveyorS1Resource> Extend(List<SurveyorS1Resource> strict,SurveyorNativeRecords route,SurveyorNativeRecords session,JsonElement assets,
            SurveyorWideInputs97 inputs,IReadOnlyList<MeshData> meshes,Func<string,string,string,byte[]> read,
            List<TrainzLab.Engine.Surveyor.CoreOperations18.SurveyorSimpleSceneryCatalog18.Unsupported> unsupported,HashSet<uint> claimed,
            List<SurveyorTracksideTemplate97> templates)
        {
            var result=new List<SurveyorS1Resource>(strict);var have=strict.Select(r=>r.Key).ToHashSet();
            var bound=inputs.RouteBindings.Actors;
            // Unchanged rule for the resources the strict factory admitted: their bound JBOm originals.
            foreach(var a in bound)if(a.Actor.Tag==JBOm&&have.Contains(a.Actor.Asset))claimed.Add(a.Key.Id);
            var byKey=bound.Where(a=>a.Actor.Tag is JBOm or Sbom).GroupBy(a=>a.Actor.Asset).ToDictionary(g=>g.Key,g=>g.OrderBy(a=>a.Key.Id).ToArray());
            // The Scene's original objects count too: a deleted last copy must still resolve when the saved copy reopens.
            var keys=route.Records.Concat(session.Records).Where(r=>r.Tag is JBOm or Sbom).Select(r=>r.Asset).Concat(byKey.Keys).Distinct().Where(k=>!have.Contains(k)).ToArray();
            foreach(var key in keys)
            {
                if (key.IsNullResource97f11) continue;
                try
                {
                    string raw=$"{unchecked((int)key.PackedUser)}:{key.Content}";
                    JsonElement? asset=assets.TryGetProperty(raw,out var row0)?row0:null;
                    var actors=byKey.TryGetValue(key,out var found)?found:Array.Empty<SurveyorSceneActorBinding>();
                    if (AnimatedPrototype97f11(key, asset, actors, inputs, meshes, read, claimed) is { } animated)
                    {
                        result.Add(animated);
                        have.Add(key);
                        unsupported.RemoveAll(u => u.Key == key);
                        continue;
                    }
                    if (inputs.AnimatedScenery98.TryGetValue(key, out var installedAnimation))
                    {
                        result.Add(installedAnimation);
                        have.Add(key);
                        unsupported.RemoveAll(u => u.Key == key);
                        continue;
                    }
                    SurveyorSceneActorBinding? prototype=null;bool full=false;
                    foreach(var actor in actors)
                    {
                        if(actor.Actor.Rotation1Bits!=0||actor.Actor.Rotation2Bits!=0)continue;
                        if(!actor.PlacementIndices.All(i=>i>=0&&i<inputs.Placements.Count&&inputs.StaticDay(i)))continue;
                        prototype=actor;full=true;break;
                    }
                    if(prototype is null)
                        foreach(var actor in actors)
                        {
                            if(actor.Actor.Rotation1Bits!=0||actor.Actor.Rotation2Bits!=0)continue;
                            if(!actor.PlacementIndices.Any(i=>i>=0&&i<inputs.Placements.Count&&inputs.StaticDay(i)))continue;
                            prototype=actor;break;
                        }
                    var pieces=new List<(int MeshId,MeshData Mesh,Matrix4 Local)>();
                    if(prototype is not null)
                    {
                        var inverse=Matrix4.Invert(ActorModel(prototype.Actor));
                        foreach(int index in prototype.PlacementIndices)
                        {
                            if(index<0||index>=inputs.Placements.Count||!inputs.StaticDay(index))continue;
                            int mesh=inputs.Placements[index].MeshId;if(mesh<0||mesh>=meshes.Count)throw new NotSupportedException("Part mesh is outside the Scene catalog.");
                            pieces.Add((mesh,meshes[mesh],PlacementModel(inputs,index)*inverse));
                        }
                    }
                    else if(asset is{} row)
                    {
                        // No drawable original on this map: the assembly's day meshes at the object origin.
                        foreach(var mesh in row.GetProperty("meshes").EnumerateArray())
                        {
                            int id=mesh.GetProperty("meshId").GetInt32();
                            if(mesh.GetProperty("nightMesh").GetBoolean()||mesh.GetProperty("parent").ValueKind!=JsonValueKind.Null||id<0||id>=meshes.Count)continue;
                            pieces.Add((id,meshes[id],Matrix4.Identity));
                        }
                    }
                    if(pieces.Count==0)throw new NotSupportedException("No drawable original parts on this map.");
                    var resource=SurveyorS1Resource.FromScenePrototype97(key,Label(key,asset,read),YawStep(asset,read),pieces);
                    result.Add(resource);have.Add(key);
                    if(full)foreach(var actor in actors)if(Claimable(actor,pieces,inputs))claimed.Add(actor.Key.Id);
                    unsupported.RemoveAll(u=>u.Key==key);
                }
                catch(Exception e)when(e is NotSupportedException or InvalidDataException or KeyNotFoundException or InvalidOperationException or ArgumentException)
                {
                    if(!unsupported.Any(u=>u.Key==key))unsupported.Add(new(key,e.Message));
                }
            }
            ExtendTrackside(result,have,route,session,assets,inputs,meshes,read,templates);
            SurveyorManualJunctionTracksideCatalogue98.Register98(result, have, templates, meshes);
            foreach (var animation in inputs.AnimatedScenery98.Values)
                if (have.Add(animation.Key)) result.Add(animation);
            foreach (var compound in inputs.CompoundPalette98)
                if (have.Add(compound.Key)) result.Add(compound);
            SurveyorGlobalPalette97f10.Append(result, have, meshes, inputs.BuiltInMeshCount98);
            foreach (var entry in inputs.LocalScenery98.Values)
            {
                if (have.Contains(entry.Key) || SurveyorGlobalPalette97f10.Resource(entry, meshes) is not { } resource)
                    continue;
                result.Add(resource);
                have.Add(entry.Key);
                unsupported.RemoveAll(row => row.Key == entry.Key);
            }
            return result;
        }
        internal static void BindOriginalScenery98(SurveyorS1Catalog catalog, HashSet<uint> claimed,
            SurveyorWideInputs97 inputs, IReadOnlyList<MeshData> meshes)
        {
            if (inputs.AnimationPart97f11 is not { } readPart) return;
            foreach (var binding in inputs.RouteBindings.Actors)
            {
                if (claimed.Contains(binding.Key.Id) || binding.Actor.Tag is not (JBOm or Sbom) ||
                    !catalog.TryResolve97(binding.Actor.Asset, out _) ||
                    !binding.PlacementIndices.All(index => (uint)index < (uint)inputs.Placements.Count &&
                        !inputs.Placements[index].SourceAttached && readPart(index) is not null &&
                        (uint)inputs.Placements[index].MeshId < (uint)meshes.Count)) continue;
                var parts = binding.PlacementIndices.Select(index =>
                {
                    int mesh = inputs.Placements[index].MeshId;
                    return (mesh, meshes[mesh], readPart(index)!);
                }).ToArray();
                catalog.OriginalScenery98.Add(binding.Key.Id, new(binding.Actor, parts));
                claimed.Add(binding.Key.Id);
            }
        }

        /// <summary>Signals, signs, track marks, triggers and direction markers ('bOgs' / '2Ost' MOTrackside2): one
        /// placeable template per type (an original record of this route) and its parts as the Scene draws them.</summary>
        private static void ExtendTrackside(List<SurveyorS1Resource> result,HashSet<SurveyorNativeKuid> have,SurveyorNativeRecords route,SurveyorNativeRecords session,
            JsonElement assets,SurveyorWideInputs97 inputs,IReadOnlyList<MeshData> meshes,Func<string,string,string,byte[]> read,List<SurveyorTracksideTemplate97> templates)
        {
            var seen=new HashSet<SurveyorNativeKuid>();
            foreach(var (doc,bytes) in new[]{(route,route.Encode()),(session,session.Encode())})
            foreach(var row in doc.Records.Where(r=>SurveyorTrackside97.IsTrackside(r.Tag)&&!SurveyorTrackside97.IsNull(r.Asset)).OrderBy(r=>r.Id))
            {
                if(seen.Contains(row.Asset)||!SurveyorTrackside97.TryLayout(bytes,row,out var layout)||!SurveyorTrackside97.TryPose(bytes,row,out _,out _,out uint r1,out uint r2,out _)||r1!=0||r2!=0)continue;
                if (SurveyorTrackside97.HasMarkerRange98(row.Asset) && layout.Window < 0) continue;
                string raw=SurveyorTrackside97.Wire(row.Asset);JsonElement? asset=assets.TryGetProperty(raw,out var a0)?a0:null;
                string name=Label(row.Asset,asset,read);
                templates.Add(new(row.Asset,row.Tag,name,SurveyorTrackside97.IsMark(row.Asset),SurveyorTrackside97.RecordBytes(bytes,row),SurveyorTrackside97.Relative(layout,row)));
                seen.Add(row.Asset);
            }
            foreach (var template in inputs.InstalledTrackside98)
            {
                if (seen.Contains(template.Key))
                {
                    if (template.Mark && template.InstalledMeshes98 is not null)
                    {
                        int index = templates.FindIndex(row => row.Key == template.Key);
                        templates[index] = template with { HistoricalMarker98 = templates[index] };
                    }
                    else if (template.InstalledNightMeshes98 is not null)
                    {
                        int index = templates.FindIndex(row => row.Key == template.Key);
                        templates[index] = template;
                    }
                    else if (template.FollowGradient98)
                    {
                        int index = templates.FindIndex(row => row.Key == template.Key);
                        templates[index] = templates[index] with { FollowGradient98 = true };
                    }
                    continue;
                }
                if (template.InstalledMeshes98 is null &&
                    (!assets.TryGetProperty(SurveyorTrackside97.Wire(template.Key),out var asset) ||
                    !asset.GetProperty("meshes").EnumerateArray().Any(mesh=>!mesh.GetProperty("nightMesh").GetBoolean() &&
                       mesh.GetProperty("parent").ValueKind==JsonValueKind.Null &&
                       (uint)mesh.GetProperty("meshId").GetInt32()<(uint)meshes.Count))) continue;
                templates.Add(template);
                seen.Add(template.Key);
            }
            var routeBytes=route.Encode();var routeRows=route.Records.ToDictionary(r=>r.Id);
            var occurrences=inputs.RouteBindings.LayerOccurrences26.Where(o=>SurveyorTrackside97.IsTrackside(o.Tag)).GroupBy(o=>o.Asset).ToDictionary(g=>g.Key,g=>g.OrderBy(o=>o.Key.Id).ToArray());
            foreach(var template in templates)
            {
                if(have.Contains(template.Key))continue;
                try
                {
                    var pieces=new List<(int MeshId,MeshData Mesh,Matrix4 Local)>();
                    if (template.InstalledNightMeshes98 is { } night && template.InstalledMeshes98 is { } dayAndNight)
                    {
                        foreach (int id in dayAndNight)
                            pieces.Add((id, meshes[id], Matrix4.Identity));
                        var slots = dayAndNight.Select(id =>
                            new SurveyorSceneryPart97f11(night.Contains(id), Matrix4.Identity, null, 0, false)).ToArray();
                        var resource = SurveyorS1Resource.FromScenePrototype97(template.Key, template.Name, 0x3c8efa35,
                            pieces, slots);
                        resource.BindAnimatedParts97f11(slots);
                        result.Add(resource);
                        have.Add(template.Key);
                        continue;
                    }
                    if(occurrences.TryGetValue(template.Key,out var candidates))
                        foreach(var o in candidates)
                        {
                            if(!routeRows.TryGetValue(o.Key.Id,out var row)||!SurveyorTrackside97.TryPose(routeBytes,row,out var p,out uint yaw,out uint r1,out uint r2,out _)||r1!=0||r2!=0)continue;
                            var serializedFrame = PoseModel(p, yaw);
                            foreach(int index in o.PlacementIndices)
                            {
                                if(index<0||index>=inputs.Placements.Count||!inputs.StaticDay(index))continue;
                                var placement = inputs.Placements[index];
                                int mesh = placement.MeshId;
                                if (mesh < 0 || mesh >= meshes.Count) continue;
                                if (!inputs.TracksidePlacementFrames98.TryGetValue(index, out var frame))
                                {
                                    if (placement.SourceAttached) continue;
                                    frame = serializedFrame;
                                }
                                // Drawn placements already include the donor rail frame. Keep only its mesh-local pose.
                                pieces.Add((mesh, meshes[mesh],
                                    PlacementModel(inputs, index, template.FollowGradient98) * Matrix4.Invert(frame)));
                            }
                            if(pieces.Count>0)break;
                        }
                    if(pieces.Count==0&&assets.TryGetProperty(SurveyorTrackside97.Wire(template.Key),out var row2))
                        foreach(var mesh in row2.GetProperty("meshes").EnumerateArray())
                        {
                            int id=mesh.GetProperty("meshId").GetInt32();
                            if(mesh.GetProperty("nightMesh").GetBoolean()||mesh.GetProperty("parent").ValueKind!=JsonValueKind.Null||id<0||id>=meshes.Count)continue;
                            pieces.Add((id,meshes[id],Matrix4.Identity));
                        }
                    if (pieces.Count == 0 && inputs.InstalledTrackside98
                        .FirstOrDefault(row => row.Key == template.Key)?.InstalledMeshes98 is { } installedMeshes)
                        foreach (int id in installedMeshes)
                            pieces.Add((id, meshes[id], Matrix4.Identity));
                    if (template.SurveyorJunctionAttachment98 is { } junctionAttachment)
                        SurveyorManualJunctionTracksideCatalogue98.AppendSurveyorAttachment98(
                            junctionAttachment, inputs.LocalScenery98, meshes, pieces);
                    if(pieces.Count==0)continue; // placeable, just not drawn in the editor
                    result.Add(SurveyorS1Resource.FromScenePrototype97(template.Key,template.Name,0x3c8efa35,pieces));have.Add(template.Key);
                }
                catch(Exception e)when(e is NotSupportedException or InvalidDataException or KeyNotFoundException or InvalidOperationException or ArgumentException){}
            }
        }
#endif

        private static readonly ConditionalWeakTable<MeshData,Box97> _boxes=new();
        private sealed class Box97{internal Vector3 Min,Max;}
        /// <summary>World bounds from the mesh's local box (8 corners), cached per mesh.</summary>
        internal static (Vector3 Min,Vector3 Max) Bounds(MeshData mesh,Matrix4 model)
        {
            var box=_boxes.GetValue(mesh,m=>
            {
                Vector3 min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
                for(int i=0;i<m.Vertices.Length;i+=MeshData.VertexStrideFloats){var v=new Vector3(m.Vertices[i],m.Vertices[i+1],m.Vertices[i+2]);min=Vector3.ComponentMin(min,v);max=Vector3.ComponentMax(max,v);}
                return new Box97{Min=min,Max=max};
            });
            Vector3 wmin=new(float.PositiveInfinity),wmax=new(float.NegativeInfinity);
            for(int c=0;c<8;c++)
            {
                var corner=new Vector3((c&1)!=0?box.Max.X:box.Min.X,(c&2)!=0?box.Max.Y:box.Min.Y,(c&4)!=0?box.Max.Z:box.Min.Z);
                var w=Vector3.TransformPosition(corner,model);wmin=Vector3.ComponentMin(wmin,w);wmax=Vector3.ComponentMax(wmax,w);
            }
            return (wmin,wmax);
        }
        /// <summary>Pose fields of a decodable JBOm (MapObject v4, empty script) or 41-byte sbom record, read in place.</summary>
        internal static bool TryPose(byte[] bytes,SurveyorNativeRecord r,out SurveyorNativeCoordinate position,out uint yaw,out uint rotation1,out uint rotation2,out byte layer)
        {
#if TRAINZLAB_SURVEYOR_90S1
            if(SurveyorTrackside97.IsTrackside(bytes,r))return SurveyorTrackside97.TryPose(bytes,r,out position,out yaw,out rotation1,out rotation2,out layer);
#endif
            position=default;yaw=rotation1=rotation2=0;layer=0;
            int b = r.PayloadOffset;
            if (!SurveyorNativeRecords.TryCommonPoseOffset97f11(r.Tag, bytes, b, r.PayloadLength, out int p)) return false;
            position=SurveyorNativeCoordinate.Read(bytes,b+p+1);yaw=NativeBytes.U32(bytes,b+p+17);rotation1=NativeBytes.U32(bytes,b+p+21);rotation2=NativeBytes.U32(bytes,b+p+25);layer=bytes[b+p+29];
            return true;
        }
        internal static bool RayBox(Vector3 origin,Vector3 direction,Vector3 min,Vector3 max)
            => RayBoxEntry98(origin, direction, min, max, .05f, out _);

        internal static bool RayBoxEntry98(Vector3 origin,Vector3 direction,Vector3 min,Vector3 max,
            float pad,out float entry)
        {
            entry=0;float t0=0,t1=float.PositiveInfinity;
            for(int axis=0;axis<3;axis++)
            {
                float o=origin[axis],d=direction[axis],lo=min[axis]-pad,hi=max[axis]+pad;
                if(MathF.Abs(d)<1e-12f){if(o<lo||o>hi)return false;continue;}
                float a=(lo-o)/d,c=(hi-o)/d;if(a>c)(a,c)=(c,a);t0=MathF.Max(t0,a);t1=MathF.Min(t1,c);if(t0>t1)return false;
            }
            entry=t0;
            return true;
        }
    }
}
