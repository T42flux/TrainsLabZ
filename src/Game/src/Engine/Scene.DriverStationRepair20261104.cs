using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    public int DriverStationRepairInstances {get;private set;}

    // Explicit port visual repair, not recovered original placement data. Keep
    // these batches separate from native OBS slots, object IDs and editor saves.
    private void BuildDriverStationRepair20261104(SceneAssets assets)
    {
        if(SurveyorScenery is not null||DriverStationRepairInstances!=0)return;
        string directory=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        string file=Path.Combine(directory,"driver_station_repairs.json");
        if(!File.Exists(file))return;
        using var repairs=JsonDocument.Parse(File.ReadAllBytes(file));
        if(repairs.RootElement.GetProperty("schema").GetString()!="port-driver-station-repairs/1")
            throw new InvalidDataException("Unknown Driver station repair catalogue.");
        using var assembly=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"scenery_assembly.json")));
        var instances=new Dictionary<int,List<Matrix4>>();
        foreach(var item in repairs.RootElement.GetProperty("instances").EnumerateArray())
        {
            string kuid=item.GetProperty("kuid").GetString()!;
            var asset=assembly.RootElement.GetProperty("assets").GetProperty(kuid);
            var p=item.GetProperty("position");
            var position=new Vector3(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle());
            float yaw=item.GetProperty("yaw").GetSingle();
            if(!float.IsFinite(position.X)||!float.IsFinite(position.Y)||!float.IsFinite(position.Z)||!float.IsFinite(yaw))
                throw new InvalidDataException("Station repair has an invalid transform.");
            var model=Matrix4.CreateRotationY(MathHelper.DegreesToRadians(yaw))*Matrix4.CreateTranslation(position);
            foreach(var part in asset.GetProperty("meshes").EnumerateArray())
            {
                if(part.TryGetProperty("nightMesh",out var night)&&night.GetBoolean())continue;
                int id=part.GetProperty("meshId").GetInt32();
                if(id<0||id>=assets.Meshes.Count)throw new InvalidDataException("Station repair source mesh is missing.");
                if(!instances.TryGetValue(id,out var models))instances.Add(id,models=[]);
                models.Add(model);DriverStationRepairInstances++;
            }
        }
        foreach(var pair in instances)
        {
            var src=assets.Meshes[pair.Key];var models=pair.Value.ToArray();
            var lo=new Vector3[models.Length];var hi=new Vector3[models.Length];
            for(int i=0;i<models.Length;i++)(lo[i],hi[i])=TransformAabb(src.AabbMin,src.AabbMax,models[i]);
            SceneryBatches.Add(new SceneryBatch{Mesh=new InstancedMesh(src.Vertices,src.Indices,MeshData.VertexStrideFloats,models.Length),
                Material=Materials[src.MaterialId],Models=models,WorldMin=lo,WorldMax=hi,MeshName="Blue Sky repair: "+src.Name});
        }
    }
}
