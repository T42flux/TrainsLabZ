using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private readonly List<(Mesh Mesh,float Distance)> _viewAdmissionMeshes93=new();
    public int ViewAdmissionPending93 {get;private set;}
    internal bool ProgressiveCameraSwitch97f11 { get; set; }

    /// <summary>Owning GL thread. Reuse existing fingerprint-checked worker
    /// decode, bounded in-flight jobs and completed-only uploads; never wait
    /// for a not-yet-finished decode or call Mesh.Draw's synchronous fallback.</summary>
    internal bool PrepareDistantView93(Scene scene,Camera camera,float aspect)
    {
        var frustum=Frustum.FromViewProj(camera.ViewMatrix*camera.ProjectionMatrix(aspect));
        float limit=Visibility136.ChunkDistanceMetres;
        _viewAdmissionMeshes93.Clear();
        foreach(var row in scene.SplineStructureMeshes)
        {
            var mesh=row.Mesh;if(!mesh.DeferredWorld922)continue;
            float distance=ViewAdmissionPolicy93.Distance(camera.Position,mesh.WorldMin922,mesh.WorldMax922);
            if((limit>0&&distance>limit)||!frustum.IntersectsAabb(mesh.WorldMin922,mesh.WorldMax922))continue;
            if(!mesh.Resident927)_viewAdmissionMeshes93.Add((mesh,distance));
        }
        _viewAdmissionMeshes93.Sort(static(a,b)=>a.Distance.CompareTo(b.Distance));
        long start=System.Diagnostics.Stopwatch.GetTimestamp();
        foreach(var row in _viewAdmissionMeshes93)
        {
            if(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds>=UploadBudgetMs927)break;
            if(row.Mesh.Preparing927)row.Mesh.CompletePrepared927();
        }
        // Retire completed old-view work too. Otherwise finished preparations
        // outside the new frustum could occupy every admission slot forever.
        foreach(var row in scene.SplineStructureMeshes)
        {
            if(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds>=UploadBudgetMs927)break;
            if(row.Mesh.Preparing927)row.Mesh.CompletePrepared927();
        }
        int preparing=0;
        foreach(var row in scene.SplineStructureMeshes)if(row.Mesh.Preparing927)preparing++;
        int missing=0;
        foreach(var row in _viewAdmissionMeshes93)
        {
            if(row.Mesh.Resident927)continue;
            missing++;
            if(!row.Mesh.Preparing927&&preparing<MaximumPreparesInFlight927)
            {row.Mesh.BeginPrepare927();if(row.Mesh.Preparing927)preparing++;}
        }
        ViewAdmissionPending93=missing;
        return missing==0;
    }
}
