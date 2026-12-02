using System.Collections.ObjectModel;
using System.Security.Cryptography;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Backend25;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine;

public sealed record NativeVehicleLayerHydration93(string Member,uint TrainId,int Ordinal,SurveyorNativeKuid Resource,byte OriginalLayer,byte CurrentLayer,int CurrentBodyOffset,int CurrentBodyLength,string OriginalBodySha256,string CurrentBodySha256);

/// <summary>The CURRENT editor's positive save contract, not an assertion that
/// native dynamic state is unsupported generally. Reuses the exact authoring
/// serializers' ValidateSave laws without a receipt; typed train construction
/// instead requires exact original-template replay and consumed current physical
/// frames from the normal factory. OBS/script/intrinsic guards stay independent.
/// No newly mutable or opaque train bytes are ignored.</summary>
public sealed class NativeEditorHydrationContract93
{
    public IReadOnlyList<NativeVehicleLayerHydration93> Vehicles {get;}
    private readonly NativeEditorTrainHydration93? trainConstruction;
    private readonly IReadOnlyList<NativeVehicleSource93> constructedVehicles;
    private readonly string? constructedSourceHash;
    private readonly bool routeOnly98;
    private readonly byte[]? localSessionTrains98;
    public bool UsesTrainConstruction93=>trainConstruction is not null;
    public IReadOnlyList<NativeVehicleSource93> ConstructedVehicles93=>constructedVehicles;
    public IReadOnlyDictionary<string,string> CurrentNativeHashes {get;}
    public int ProtectedIntrinsicActors {get;}
    public NativeEditorHydrationContract93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,NativeTrainAuthoringSave93? trainAuthority=null,IReadOnlyList<NativeTrainStockSource93>? installedStock=null,
        IReadOnlyList<TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorProfileJunctionEdit98>? points98=null,
        bool routeOnly98=false)
        : this(original,current,trainAuthority,installedStock,points98,routeOnly98,false) { }

    internal NativeEditorHydrationContract93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,
        NativeTrainAuthoringSave93? trainAuthority,IReadOnlyList<NativeTrainStockSource93>? installedStock,
        IReadOnlyList<TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorProfileJunctionEdit98>? points98,
        bool routeOnly98,bool localSessionTrains98)
    {
        this.routeOnly98 = routeOnly98;
        this.localSessionTrains98 = localSessionTrains98 ? trainAuthority?.LocalSessionTrainBank98?.ToArray() : null;
        if (routeOnly98 && (original.ContainsKey("session/profile.dat") || current.ContainsKey("session/profile.dat") || points98 is { Count: > 0 }))
            throw new InvalidDataException("Map-only hydration cannot own a saved session population.");
        if(trainAuthority is not null)
        {
            byte[] originalProfile = routeOnly98 ? [] : original["session/profile.dat"];
            byte[] currentProfile = CurrentTrainProfile98(current);
            trainConstruction=new NativeEditorTrainHydration93(original["route/mapfile.trc"],originalProfile,trainAuthority,current["route/mapfile.trc"],currentProfile,installedStock,points98,routeOnly98,localSessionTrains98);
            trainConstruction.RequireNative(current["route/mapfile.trc"],currentProfile);
            var population=new NativeVehiclePopulation93(current,routeOnly98,this.localSessionTrains98);constructedVehicles=population.Vehicles;constructedSourceHash=population.SourceSha256;
            // No invented OriginalLayer/body for newly constructed members.
            // The typed branch consumes the complete current population below.
            Vehicles=Array.Empty<NativeVehicleLayerHydration93>();
        }
        else
        {
        constructedVehicles=Array.Empty<NativeVehicleSource93>();
        var route=new SurveyorTrainLayers20(original["route/mapfile.trc"]);
        route.ValidateSave(original["route/mapfile.trc"],current["route/mapfile.trc"]);
        var rows=new List<NativeVehicleLayerHydration93>();
        Project("route/mapfile.trc",original["route/mapfile.trc"],current["route/mapfile.trc"],route.Members,new SurveyorTrainLayers20(current["route/mapfile.trc"]).Members,rows);
        if (!routeOnly98)
        {
            var profile=new SurveyorProfileTrains20(original["session/profile.dat"]);
            var trainProfile=NativeProfileJunctions98.RequireAndStrip(original["session/profile.dat"],current["session/profile.dat"],points98);
            profile.ValidateSave(original["session/profile.dat"],trainProfile);
            profile.RequireRetirementAuthority();
            var actualProfile=new SurveyorProfileTrains20(current["session/profile.dat"]);
            actualProfile.RequireRetirementAuthority();
            Project("session/profile.dat",original["session/profile.dat"],current["session/profile.dat"],profile.Members,actualProfile.Members,rows);
        }
        Vehicles=rows.AsReadOnly();
        }
        int protectedActors=0;
        foreach(string member in new[]{"route/mapfile.obs","session/profile.obs"})
        {
            var a=new SurveyorNativeRecords(original[member],0,9);var b=new SurveyorNativeRecords(current[member],0,9);var after=b.Records.ToDictionary(r=>r.Id);
#if TRAINZLAB_SURVEYOR_90S1
            var prior = a.Records.ToDictionary(row => row.Id);
            string other = member == "route/mapfile.obs" ? "session/profile.obs" : "route/mapfile.obs";
            var otherPrior = new SurveyorNativeRecords(original[other],0,9).Records.ToDictionary(row => row.Id);
            foreach (var next in after.Values)
            {
                if (next.Tag != 0x636d4f62 || prior.ContainsKey(next.Id)) continue;
                if (otherPrior.TryGetValue(next.Id, out var fromOther) &&
                    Surveyor.EditorIntegration.SurveyorCameraRecord98.TryRead(original[other], fromOther, out _))
                {
                    byte[] scratch = current[member].AsSpan(next.Offset, 20 + next.PayloadLength).ToArray();
                    var translated = next with { Offset = 0, PayloadOffset = 20 };
                    if (!Surveyor.EditorIntegration.SurveyorCameraRecord98.NormalizePose(original[other], fromOther, scratch, translated))
                        throw new InvalidDataException("Transferred camera lost its original frame.");
                    scratch[58] = original[other][fromOther.PayloadOffset + 38];
                    if (!scratch.AsSpan().SequenceEqual(original[other].AsSpan(fromOther.Offset, 20 + fromOther.PayloadLength)))
                        throw new InvalidDataException("Transferred camera changed its original type or opaque fields.");
                    continue;
                }
                if (!Surveyor.EditorIntegration.SurveyorCameraRecord98.ValidateNew(current[member], next))
                    throw new InvalidDataException("Added camera lost its original frame.");
            }
#endif
            foreach(var before in a.Records.Where(r=>IntrinsicReadonly(r.Tag)||(r.Tag==0x6d4f424a&&original[member][r.PayloadOffset+8]!=0)))
            {
                if (!after.TryGetValue(before.Id, out var next))
                {
#if TRAINZLAB_SURVEYOR_90S1
                    if (Surveyor.EditorIntegration.SurveyorCameraRecord98.TryRead(original[member], before, out _)) continue;
#endif
                    if (SurveyorNativeRecords.IsEmptyScriptActor97f11(original[member], before) ||
                        TrainzLab.Engine.Surveyor.ManagedS1.SurveyorTrackside97.TryLayout(original[member],before,out _)) continue;
                    throw new InvalidDataException("Current editor cannot retire this protected intrinsic/scripted source: " + member + ":" + before.Id);
                }
                // Validate the exact ACTUAL authoring law on a scratch copy;
                // never normalize the source data delivered to Driver/save.
                if (before.PayloadLength == next.PayloadLength && original[member].AsSpan(before.Offset, 20 + before.PayloadLength)
                    .SequenceEqual(current[member].AsSpan(next.Offset, 20 + next.PayloadLength)))
                {
                    protectedActors++;
                    continue;
                }
                if (TrainzLab.Engine.Surveyor.ManagedS1.SurveyorTrackside97.TryLayout(original[member],before,out _))
                {
                    if (!TrainzLab.Engine.Surveyor.ManagedS1.SurveyorTrackside97.PreservesAuthoredRecord98(
                        original[member],before,current[member],next))
                        throw new InvalidDataException("Protected trackside edit changes the original type, bank or opaque bytes: " + member + ":" + before.Id);
                    protectedActors++;
                    continue;
                }
                byte[] scratch = (byte[])current[member].Clone();
                SurveyorNativeRecords.NormalizeEmptyScriptActorPose97f11(original[member], before, scratch, next);
#if TRAINZLAB_SURVEYOR_90S1
                if (!Surveyor.EditorIntegration.SurveyorCameraRecord98.NormalizePose(original[member], before, scratch, next))
                    Surveyor.ManagedS1.SurveyorCompoundExternalJoin98.NormalizePose(original[member], before, scratch, next);
#endif
                SurveyorObsLayerAuthority25.NormalizeRecordLayer(original[member], before, scratch, next);
                protectedActors++;
            }
        }
        ProtectedIntrinsicActors=protectedActors;
        CurrentNativeHashes=new ReadOnlyDictionary<string,string>(current.ToDictionary(p=>p.Key,p=>Sha(p.Value),StringComparer.Ordinal));
    }
    public void RequireCurrent(IReadOnlyDictionary<string,byte[]> current)
    {
        if(current.Count!=CurrentNativeHashes.Count||current.Any(p=>!CurrentNativeHashes.TryGetValue(p.Key,out var hash)||Sha(p.Value)!=hash))throw new InvalidDataException("Hydration source changed after the authorable-field proof.");
        trainConstruction?.RequireNative(current["route/mapfile.trc"],CurrentTrainProfile98(current));
    }
    private byte[] CurrentTrainProfile98(IReadOnlyDictionary<string,byte[]> current)
        => routeOnly98 ? localSessionTrains98 ?? [] : current["session/profile.dat"];
    internal void RequireLocalSessionTrains98(byte[]? current)
    {
        if (!(localSessionTrains98 ?? []).AsSpan().SequenceEqual(current ?? []))
            throw new InvalidDataException("Local TrainControls differ from their exact editor replay.");
    }
    public void RequireLayerConsumers93(NativeVehicleSceneProjection93 actual)
        =>RequireNormalFactory93(actual);
    public void RequireNormalFactory93(NativeVehicleSceneProjection93 actual)
    {
        if (!routeOnly98 && actual.UnavailableOriginalConsists98.Count != 0)
            throw new InvalidDataException("Authored sessions require the complete installed native fleet.");
        var sourceVehicles = actual.SourceVehicles98.ToDictionary(v => (v.Member, v.TrainId, v.Ordinal));
        if(trainConstruction is not null)
        {
            if(actual.SourceSha256!=constructedSourceHash)throw new InvalidDataException("Constructed train model projection belongs to different native bank bytes.");
            trainConstruction.RequireNormalFactory93(actual);
            var expectedCurrent=constructedVehicles.ToDictionary(v=>(v.Member,v.TrainId,v.Ordinal));
            if(sourceVehicles.Count!=expectedCurrent.Count)throw new InvalidDataException("Constructed native fleet differs from its proven current population.");
            foreach(var v in sourceVehicles.Values)
            {
                if(!expectedCurrent.TryGetValue((v.Member,v.TrainId,v.Ordinal),out var provedFrame)||provedFrame.Resource!=v.Resource||provedFrame.Reversed!=v.Reversed||provedFrame.Name!=v.Name||provedFrame.Layer!=v.Layer||provedFrame.BodyOffset!=v.BodyOffset||provedFrame.BodyLength!=v.BodyLength||provedFrame.BodySha256!=v.BodySha256||provedFrame.CoordinateOffset!=v.CoordinateOffset||provedFrame.Position!=v.Position||provedFrame.YawBits!=v.YawBits||provedFrame.Coordinate!=v.Coordinate||provedFrame.Legacy!=v.Legacy||provedFrame.FrontConnected!=v.FrontConnected||provedFrame.RearConnected!=v.RearConnected)throw new InvalidDataException("Constructed train factory did not consume the exact proven current physical/native frame.");
            }
            return;
        }
        var expected=Vehicles.ToDictionary(v=>(v.Member,v.TrainId,v.Ordinal));
        if(sourceVehicles.Count!=expected.Count)throw new InvalidDataException("Current model-backed scene omitted authorable native vehicle layers.");
        foreach(var v in sourceVehicles.Values)
        {
            if(!expected.TryGetValue((v.Member,v.TrainId,v.Ordinal),out var layer)||layer.Resource!=v.Resource||layer.CurrentLayer!=v.Layer||layer.CurrentBodyOffset!=v.BodyOffset||layer.CurrentBodyLength!=v.BodyLength||layer.CurrentBodySha256!=v.BodySha256)throw new InvalidDataException("Vehicle layer hydration consumer is not the exact current native frame.");
        }
    }
    private static bool IntrinsicReadonly(uint tag)=>tag is 0x73674f62 or 0x74734f32 or 0x636d4f62 or 0x6f624372 or 0x6d494e44 or 0x74744f62 or 0x6d465854; // build97: sbom editable
    private static void Project(string member,byte[] original,byte[] current,IReadOnlyList<SurveyorTrainLayers20.Member> before,IReadOnlyList<SurveyorTrainLayers20.Member> after,List<NativeVehicleLayerHydration93> output)
    {
        if(before.Count!=after.Count)throw new InvalidDataException("Native editor layer operation changed the vehicle population.");
        var old=before.ToDictionary(v=>(v.TrainId,v.Ordinal));
        foreach(var v in after)
        {
            if(!old.TryGetValue((v.TrainId,v.Ordinal),out var a)||a.Resource!=v.Resource||a.BodyLength!=v.BodyLength)throw new InvalidDataException("Native layer operation changed a real vehicle frame/resource identity.");
            byte[] b=current.AsSpan(v.BodyOffset,v.BodyLength).ToArray();b[v.LayerOffset-v.BodyOffset]=original[a.LayerOffset];
            if(!b.AsSpan().SequenceEqual(original.AsSpan(a.BodyOffset,a.BodyLength)))throw new InvalidDataException("Native layer hydration would discard edited vehicle state.");
            output.Add(new(member,v.TrainId,v.Ordinal,v.Resource,a.Layer,v.Layer,v.BodyOffset,v.BodyLength,Sha(original.AsSpan(a.BodyOffset,a.BodyLength).ToArray()),Sha(current.AsSpan(v.BodyOffset,v.BodyLength).ToArray())));
        }
    }
    private static string Sha(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
