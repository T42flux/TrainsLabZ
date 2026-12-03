using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private readonly List<(TurntableNetwork.Table Table, SceneryBatch Batch,
        int Slot, Matrix4 Base, Vector3 Min, Vector3 Max)> _turntableVisuals = new();
    private Dictionary<int,List<TurntableNetwork.Table>>? _turntablesByMesh97f11;

    private static Matrix4 DeckRotation(TurntableNetwork.Table table) => table.Record.Linear98 is not null
        ? Matrix4.CreateTranslation(table.LinearDisplacement98)
        : Matrix4.CreateTranslation(-table.Record.Pivot) *
        Matrix4.CreateRotationY(MathHelper.DegreesToRadians(-table.DeltaDeg)) *
        Matrix4.CreateTranslation(table.Record.Pivot);

    private void BindTurntableVisual(SceneAssets assets, int placement, JsonElement assemblyAssets, SceneryPlacementData p,
        MeshData mesh, SceneryBatch batch, int slot, Matrix4 model)
    {
        if(Turntables.Tables.Count==0) return;
#if TRAINZLAB_SURVEYOR_90S1
        if (assets.NativeRemainingPlan93?.Scenery.DriverCompoundSpinners98.TryGetValue(placement, out var owner98) == true)
        {
            var table = Turntables.Tables.Single(candidate => candidate.Record.CompoundOwner98 == owner98);
            AddVisual(table);
            return;
        }
        if (assets.ClassicTurntableParts98?.TryGetValue(placement, out var prepared) == true)
        {
            if (prepared.Spinner)
            {
                var owner = Turntables.Tables.SingleOrDefault(candidate => candidate.Record.CompoundOwner98 is null &&
                    candidate.Record.SourceActorId98 == prepared.Actor);
                if (owner is not null) AddVisual(owner);
            }
            return;
        }
#endif
        if (assets.HighlandTurntableVisuals98 is { } highland)
        {
            if (!highland.SpinnerOwnerByPlacement.TryGetValue(placement, out int offset))
                return;
            var table = Turntables.Tables.Single(candidate => candidate.Record.RecordOffset == offset);
            if (table.Record.Kuid != "-1:100506" || p.MeshId != 980 || p.Position != table.Record.Pivot)
                throw new InvalidDataException("Highland spinner differs from its original turntable owner or pivot.");
            AddVisual(table);
            return;
        }
        if(_turntablesByMesh97f11 is null)
        {
            if (assemblyAssets.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Original turntable scenery assembly is missing.");
            _turntablesByMesh97f11 = new();
            foreach(var table in Turntables.Tables)
            {
#if TRAINZLAB_SURVEYOR_90S1
                if (table.Record.CompoundOwner98 is { } owner &&
                    assets.NativeRemainingPlan93?.Scenery.DriverCompoundSpinners98.Values.Contains(owner) == true)
                    continue;
                if (assets.ClassicTurntableParts98?.Values.Any(part => part.Actor == table.Record.SourceActorId98) == true)
                    continue;
#endif
                var asset=assemblyAssets.GetProperty(table.Record.Kuid);
                // Legacy Trainz turntables declare the moving mesh as the
                // asset-filename + _spinner companion. Use source filenames,
                // rather than catalog labels or a list of route KUIDs.
                var ids=asset.GetProperty("meshes").EnumerateArray()
                    .Where(m=>Path.GetFileNameWithoutExtension(m.GetProperty("file").GetString()!)
                        .EndsWith("_spinner",StringComparison.OrdinalIgnoreCase))
                    .Select(m=>m.GetProperty("meshId").GetInt32()).ToHashSet();
                if(ids.Count==0) throw new InvalidDataException("Turntable moving mesh not decoded: "+table.Record.Kuid);
                foreach (int id in ids)
                {
                    if (!_turntablesByMesh97f11.TryGetValue(id, out var tables))
                        _turntablesByMesh97f11.Add(id, tables = new());
                    tables.Add(table);
                }
            }
        }
        if (!_turntablesByMesh97f11.TryGetValue(p.MeshId, out var matching)) return;
        foreach(var table in matching)
            if((p.Position-table.Record.Pivot).Length<.01f)
                AddVisual(table);

        void AddVisual(TurntableNetwork.Table table)
        {
                if (table.Record.Linear98 is not null)
                {
                    _turntableVisuals.Add((table,batch,slot,model,mesh.AabbMin,mesh.AabbMax));
                    return;
                }
                Vector3 axis=Vector3.TransformVector(Vector3.UnitZ,model);
                float error=TurntableNetwork.Wrap180(table.Record.SavedYawDeg-TrackNetwork.YawDeg(axis));
                if(error>90) error-=180; if(error< -90) error+=180;
                Matrix4 correction=Matrix4.CreateTranslation(-table.Record.Pivot)*
                    Matrix4.CreateRotationY(MathHelper.DegreesToRadians(-error))*Matrix4.CreateTranslation(table.Record.Pivot);
                model*=correction;
                _turntableVisuals.Add((table,batch,slot,model,mesh.AabbMin,mesh.AabbMax));
                Console.WriteLine($"turntable visual: {table.Record.Kuid}, mesh {p.MeshId}, axis correction {error:F4} deg");
            }
    }

    private void BuildTurntableRails(SceneAssets assets)
    {
        foreach(var table in Turntables.Tables)
        {
            var source=assets.LinkHandles.Single(h=>h.Handle==(uint)table.Record.DeckHandle);
            if(!assets.SplineAssets.TryGetValue(source.Kuid,out var style))
                throw new InvalidDataException("Turntable rail style missing: "+source.Kuid);
            if ((table.Record.AuthoredGridOpening98 || table.Record.Linear98 is not null) && style.InvisibleInDriver98) continue;
            Vector3 a=table.Record.DeckA0, d=Vector3.Normalize(table.Record.DeckB0-a);
            Vector3 right=Vector3.Normalize(new Vector3(d.Z,0,-d.X));
            foreach(var info in style.Meshes)
            {
                MeshData mesh=assets.Meshes[info.MeshId];
                if(mesh.Name.Contains("shadow",StringComparison.OrdinalIgnoreCase)) continue;
                float length=mesh.AabbMax.Z-mesh.AabbMin.Z;
                int cells=Math.Max(1,(int)MathF.Ceiling(table.DeckLengthM/length));
                float step=table.DeckLengthM/cells;
                var vertices=new float[cells*mesh.Vertices.Length];
                var indices=new uint[cells*mesh.Indices.Length];
                Vector3 lo=new(float.MaxValue),hi=new(float.MinValue);
                for(int k=0;k<cells;k++)
                {
                    for(int v=0;v<mesh.VertexCount;v++)
                    {
                        int r=v*8,w=(k*mesh.VertexCount+v)*8;
                        float s=k*step+(mesh.Vertices[r+2]-mesh.AabbMin.Z)*step/length;
                        Vector3 p=a+d*s+right*mesh.Vertices[r]+Vector3.UnitY*(mesh.Vertices[r+1]+SplineBuilder.TrackLift);
                        Vector3 n=right*mesh.Vertices[r+3]+Vector3.UnitY*mesh.Vertices[r+4]+d*mesh.Vertices[r+5];
                        vertices[w]=p.X;vertices[w+1]=p.Y;vertices[w+2]=p.Z;
                        vertices[w+3]=n.X;vertices[w+4]=n.Y;vertices[w+5]=n.Z;
                        vertices[w+6]=mesh.Vertices[r+6];vertices[w+7]=mesh.Vertices[r+7];
                        lo=Vector3.ComponentMin(lo,p);hi=Vector3.ComponentMax(hi,p);
                    }
                    for(int i=0;i<mesh.Indices.Length;i++) indices[k*mesh.Indices.Length+i]=mesh.Indices[i]+(uint)(k*mesh.VertexCount);
                }
                var batch=new SceneryBatch {Mesh=new InstancedMesh(vertices,indices,8,1),
                    Material=Materials[mesh.MaterialId],Models=new[]{Matrix4.Identity},WorldMin=new[]{lo},WorldMax=new[]{hi},MeshName="turntable deck rail"};
                SceneryBatches.Add(batch);
                _turntableVisuals.Add((table,batch,0,Matrix4.Identity,lo,hi));
            }
        }
    }

    public void UpdateTurntables(float dt)
    {
        Turntables.Tick(dt);
        foreach(var part in _turntableVisuals)
        {
            Matrix4 model=part.Base*DeckRotation(part.Table);
            part.Batch.Models[part.Slot]=model;
            (part.Batch.WorldMin[part.Slot],part.Batch.WorldMax[part.Slot])=TransformAabb(part.Min,part.Max,model);
        }
        if(_viewerSim is null) return;
        foreach(var train in _viewerSim.Trains)
            for(int v=0;v<train.Vehicles.Count;v++)
                if(Turntables.IsDeckEdge(train.Vehicles[v].Pose.Edge)&&LegacyDeckPoseOwned97f9(train,v)) // build97-fix9
                    SetConsistVehiclePose(train.ConsistIndex,v,Network.PositionAt(train.Vehicles[v].Pose),
                        ConsistLayout.RenderYawDeg(train.WorldYawDeg(train.Vehicles[v])),train.RenderPitchDeg(train.Vehicles[v]),train.Vehicles[v].Pose);
    }
}
