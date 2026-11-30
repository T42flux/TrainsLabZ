#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Graphics.OpenGL4;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    internal void RequireEditedDomainLayerConsumerUi93(NativeRemainingScenePlan93 plan)
    {if(!ReferenceEquals(Assets.NativeRemainingPlan93,plan)||_nativeLayerLease93 is null)throw new InvalidOperationException("Current native layer/vehicle Scene consumer is absent.");}
    internal void PublishSurveyorTrainPreview93(SceneAssets actualSource,TrackNetwork actualNetwork)
    {
        if(string.IsNullOrEmpty(GL.GetString(StringName.Version))||actualSource.SurveyorTrainRouteBytes93 is null||!ReferenceEquals(actualNetwork.AuthoredRoute,actualSource.AuthoredRoute)||!ReferenceEquals(actualSource.Meshes,Assets.Meshes))
            throw new InvalidOperationException("Native train preview needs its real owner context/current route/catalogue.");
        var previous=Consists.ToArray();var viewer=_viewerSim;var support=_vehicleSupport;var geometry=_vehicleGeometry;int parts=ConsistPartCount;
        var cached=_consistMeshes.Keys.ToHashSet();
        var previousSources = _surveyorConsistSources98;
        // No frame or callback observes this owner-thread staging interval.
        // Shared model meshes are reused. Failure restores the complete previous
        // preview and retires only GPU objects acquired by this transaction.
        try
        {
            _surveyorConsistSources98 = actualSource.Consists;
            Consists.Clear();ConsistPartCount=0;BuildConsists(actualSource,actualNetwork,true);
            if(Consists.Count!=actualSource.Consists.Count||_viewerSim?.Trains.SelectMany(t=>t.Vehicles).Count()!=actualSource.Consists.Sum(c=>c.Vehicles.Count))
                throw new InvalidDataException("Actual train preview did not consume the complete native fleet.");
        }
        catch
        {
            _surveyorConsistSources98 = previousSources;
            Consists.Clear();Consists.AddRange(previous);_viewerSim=viewer;_vehicleSupport=support;_vehicleGeometry=geometry;ConsistPartCount=parts;
            foreach(int key in _consistMeshes.Keys.Where(k=>!cached.Contains(k)).ToArray()){_consistMeshes[key].Dispose();_consistMeshes.Remove(key);}
            throw;
        }
    }
}
#endif
