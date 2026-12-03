#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;

namespace TrainzLab.Engine;

/// <summary>Guarded shared-member proposal. Reuses the actual production class
/// emitters, mesh grouping, module bending, road triangle conformance and shade
/// assembly. No generic stand-in mesh or stale exported path is used.</summary>
public static partial class SplineBuilder
{
    public static IReadOnlyList<SurveyorSourceMesh20> BuildSurveyorSource20(SceneAssets view,
        AuthoredRouteLink link,List<Vector3> actualCurrentPath,bool preservesCurve,bool? carriedRoad=null,
        bool capStart98=true,bool capEnd98=true)
        => BuildSurveyorSourceWithShades98(view,link,actualCurrentPath,preservesCurve,carriedRoad,null,
            capStart98:capStart98,capEnd98:capEnd98);

    internal static IReadOnlyList<SurveyorSourceMesh20> BuildSurveyorSourceWithShades98(SceneAssets view,
        AuthoredRouteLink link,List<Vector3> actualCurrentPath,bool preservesCurve,bool? carriedRoad,
        Func<SourceMaterialEffects96.AuthoredShadeIndex98>? readShades, bool indexPaths98 = false,
        bool capStart98 = true, bool capEnd98 = true, LegacyBentRoadSpan98? exactRoad = null)
    {
        if (!indexPaths98)
            return EmitSurveyorSource98(view,link,actualCurrentPath,preservesCurve,carriedRoad,readShades,capStart98,capEnd98,exactRoad);
        // An emitter owns its concrete path and generated class chains until it
        // returns. Bound scratch to one emission per worker, like the regular
        // route builder's identical indexed sampler.
        var previous=_sampleIndices20261106;
        _sampleIndices20261106=new(ReferenceEqualityComparer.Instance);
        try { return EmitSurveyorSource98(view,link,actualCurrentPath,preservesCurve,carriedRoad,readShades,capStart98,capEnd98,exactRoad); }
        finally { _sampleIndices20261106=previous; }
    }

    private static IReadOnlyList<SurveyorSourceMesh20> EmitSurveyorSource98(SceneAssets view,
        AuthoredRouteLink link,List<Vector3> actualCurrentPath,bool preservesCurve,bool? carriedRoad,
        Func<SourceMaterialEffects96.AuthoredShadeIndex98>? readShades, bool capStart98, bool capEnd98,
        LegacyBentRoadSpan98? exactRoad)
    {
        if(actualCurrentPath.Count<2||PolylineLength(actualCurrentPath)<=0)throw new InvalidDataException("Current native path has no finite length.");
        if(!view.SplineAssets.TryGetValue(link.Kuid,out var asset)||asset.Meshes.Count==0)throw new InvalidDataException("Actual non-profile spline mesh resource is missing: "+link.Kuid);
        foreach(var mesh in asset.Meshes)
            if(mesh.MeshId<0||mesh.MeshId>=view.Meshes.Count)throw new InvalidDataException("Original spline has an unresolved actual mesh.");
        var placements=new List<SplinePlacement>();var stats=new SplineBuildStats();float length=PolylineLength(actualCurrentPath);
        if (UsesClassicRigidCatenary98(asset) || asset.RigidLegacyOther98)
            EmitImportedClassSpline98(view, stats, asset, actualCurrentPath, null, 0f, false, null, null,
                capStart98, capEnd98);
        else if (asset.SourceType.Equals("Catenary", StringComparison.OrdinalIgnoreCase) || asset.Kuid == "-12:220")
            EmitCatenary98(view, stats, placements, asset, actualCurrentPath, length, link.Kind == "rBkt");
        else if(link.Kind=="rBkt")EmitSurveyorBridge20(view,stats,asset,actualCurrentPath,length,carriedRoad??link.Children.Any(c=>view.AuthoredRoute is {} source&&source.Links.TryGetValue(c.Link,out var live)&&view.SplineAssets.TryGetValue(live.Kuid,out var child)&&child.Class=="road"));
        else if(asset.Class=="rail")
        {
            bool explicitRoles = UsesClassicImportedRoles98(asset);
            var meshes = explicitRoles ? ImportedSplineModule(view, asset, "body").Meshes : AllMeshes(view, asset);
            float period = explicitRoles ? ImportedSplinePeriod98(asset) : Period(asset);
            if(meshes.Count==0||!float.IsFinite(period)||period<=0)throw new InvalidDataException("Original rail mesh/period is unresolved.");
            for(float seat=0;seat<length;seat+=period)
            foreach(var mesh in meshes)BendSurveyorRail20(view,stats,actualCurrentPath,length,mesh,seat);
            if (explicitRoles) EmitImportedRailDetails98(view, stats, asset, actualCurrentPath);
        }
        else if(asset.Class=="other")BuildOtherSplines(view,placements,stats,capStart98,capEnd98);
        else if (asset.FitLegacyBentRoadBody98 && exactRoad is { } fit && view.Terrain is { } terrain)
            EmitLegacyBentRoadBody98(view, stats, asset, actualCurrentPath, terrain, preservesCurve, fit);
        else if(asset.Class is "road" or "fence" or "wire" or "trees")
        {
            TrackData path=asset.Class switch{"road"=>view.Roads!,"fence"=>view.Fences!,"wire"=>view.Wires!,_=>view.Trees!};
            var styles=asset.Class switch{"road"=>view.RoadStyles,"fence"=>view.FenceStyles,"wire"=>view.WireStyles,_=>view.TreeStyles};
            var projection=new Dictionary<(int,int),bool>();for(int i=0;i<path.VertexCount-1;i++)projection.Add((i,i+1),preservesCurve);
            BuildSplineClass(view,path,styles,asset.Class,asset.Class=="road"?RoadLift:0,placements,stats,true,true,null,new(),null,projection);
        }
        else throw new NotSupportedException("No production source spline emitter for class "+asset.Class);
        if (readShades is null) SourceMaterialEffects96.AppendAuthoredShades(view,placements);
        else SourceMaterialEffects96.AppendAuthoredShades98(view,placements,readShades());
        stats.FinishBentMeshes();
        return SurveyorSourceMesh20.FromProduction(link.Id,view,stats.BentMeshes,placements);
    }
    public static IReadOnlyList<SurveyorSourceMesh20> BuildSurveyorPortals20(SceneAssets actual)
    {
        var stats=new SplineBuildStats();BuildPortals(actual,stats);stats.FinishBentMeshes();
        return SurveyorSourceMesh20.FromProduction(null,actual,stats.BentMeshes,Array.Empty<SplinePlacement>());
    }
    private static void BendSurveyorRail20(SceneAssets assets,SplineBuildStats stats,List<Vector3> path,float length,SplineAssetMeshInfo info,float seat)
    {
        MeshData src=assets.Meshes[info.MeshId];var mesh=RailMeshTessellation.Get(src);var bucket=stats.BentBucket(src.MaterialId);uint first=(uint)(bucket.V.Count/8);
        for(int i=0;i<mesh.Vertices.Length;i+=8)
        {
            var v=mesh.Vertices;float arc=Math.Clamp(seat+v[i+2]-src.AabbMin.Z,0,length);Sample(path,arc,out var position,out var direction);
            var frame=Orient(direction);var world=position+new Vector3(0,TrackLift,0)+Vector3.TransformPosition(new(v[i],v[i+1],0),frame);
            var normal=Vector3.TransformVector(new(v[i+3],v[i+4],v[i+5]),frame);
            bucket.V.AddRange(new[]{world.X,world.Y,world.Z,normal.X,normal.Y,normal.Z,v[i+6],v[i+7]});
        }
        foreach(uint index in mesh.Indices)bucket.I.Add(first+index);
    }
    private static void EmitSurveyorBridge20(SceneAssets assets,SplineBuildStats stats,SplineAssetInfo asset,List<Vector3> path,float length,bool road)
    {
        if (SeatClassicRailBridgeEndCells98(asset, length, (role, seat, _, scale) =>
        {
            foreach (var mesh in asset.Roles[role])
                if (!IsShadow(assets, mesh))
                    BendModule(assets, stats, path, length, mesh, seat, 0f, 0f, TrackLift, scale,
                        extendEndPlanes: true);
        })) return;
        bool authoredRoles = asset.Roles.TryGetValue("body", out var body);
        var main = body ?? PickGroup(assets, asset, "main");
        var start = authoredRoles ? asset.Roles.GetValueOrDefault("initiator") ?? [] : PickGroup(assets, asset, "start");
        var end = authoredRoles ? asset.Roles.GetValueOrDefault("terminator") ?? [] : PickGroup(assets, asset, "end");
        if(main.Count==0)throw new InvalidDataException("Actual bridge source has no main module.");
        var m=GroupZSpan(assets,main);var a=GroupZSpan(assets,start);var b=GroupZSpan(assets,end);
        float mainLen=m.Z1-m.Z0,startLen=a.Z1-a.Z0,endLen=b.Z1-b.Z0,mainZ=m.Z0,startZ=a.Z0,endZ=b.Z0;
        if(asset.SourceType.Equals("Tunnels",StringComparison.OrdinalIgnoreCase))mainLen=startLen=endLen=asset.SegmentLengthM;
        if(asset.Kuid=="44482:22011"){(start,end)=(end,start);startZ=endZ=0;startLen=endLen=mainLen;}
        bool authoredEnds = ApplyClassicBridgeCells98(asset, ref mainLen, ref startLen, ref endLen,
            ref mainZ, ref startZ, ref endZ);
        if(!float.IsFinite(mainLen)||mainLen<=0)throw new InvalidDataException("Actual bridge module has no length.");
        float period=authoredEnds||asset.SegmentLengthM>1?asset.SegmentLengthM:20;
        float mainPeriod=mainLen>1&&mainLen<period-.5f?mainLen:period;
        void Emit(List<SplineAssetMeshInfo> group,float at,float origin,float scale)
        {foreach(var mesh in group)BendModule(assets,stats,path,length,mesh,at,origin,0,road?RoadBridgeLift:TrackLift,scale,
            extendEndPlanes: authoredEnds);}
        bool ends=road||start.Count>0&&end.Count>0&&length>=startLen+endLen+mainLen;
        if(ends)
        {
            if(start.Count>0)Emit(start,0,startZ,1);float interior=MathF.Max(0,length-startLen-endLen);
            int slots=Math.Max(1,(int)MathF.Round(interior/(road?mainLen:mainPeriod)));float step=interior/slots;
            for(int i=0;i<slots&&step>0;i++)Emit(main,startLen+i*step,mainZ,step/mainLen);
            if(end.Count>0)Emit(end,length-endLen,endZ,1);
        }
        else
        {
            int slots=Math.Max(1,(int)(asset.SourceType.Equals("Bridges",StringComparison.OrdinalIgnoreCase)?MathF.Floor(length/mainPeriod):MathF.Round(length/mainPeriod)));float step=length/slots;
            for(int i=0;i<slots;i++)Emit(main,i*step,mainZ,step/mainLen);
        }
    }
}
#endif
