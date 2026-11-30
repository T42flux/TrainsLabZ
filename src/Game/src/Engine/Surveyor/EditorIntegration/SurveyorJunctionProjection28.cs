#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed record SurveyorJunctionProjectionActor28(SurveyorActorKey Key,int NativeRecordOffset,int NativePayloadLength,SurveyorNativeKuid Resource,string NativeRecordSha256,SurveyorNativeCoordinate Position,uint YawBits,byte Layer,uint Handle,uint DistanceBits,bool Forward,uint Knot,sbyte Branch);
public sealed record SurveyorJunctionProjection28(string Schema,string RouteObsSha256,string SessionObsSha256,string RouteTrkSha256,string SessionTrkSha256,string OriginalResourceConfigSha256,IReadOnlyList<SurveyorJunctionProjectionActor28> FactoryActors,IReadOnlyList<SurveyorProtectedJunction28> ProtectedOriginals);

public sealed partial class SurveyorEditorSession
{
    /// <summary>Current canonical inputs for the owning Gameplay cold converter.
    /// This is NOT a converted World, paired-sound receipt or activation grant.</summary>
    public SurveyorJunctionProjection28 CaptureJunctionProjection28()
    {
        Ready();var recovery=_junctionRecovery28??throw new InvalidOperationException(JunctionFactoryStatus27);recovery.RequireActive();
        var packet=_routeTrack18.CurrentSource20??throw new InvalidOperationException("No current native track packet.");var native=packet.Source??(packet.Links.Count==0?TrainzLab.Assets.AuthoredRouteData.Empty97f1:throw new InvalidOperationException("No native controls."));
        var banks=_trackBanks20.Encode();byte[] route=_route.Encode(),session=_session.Encode();
        var routeRows=new SurveyorNativeRecords(route,0,9).Records.ToDictionary(r=>r.Id);var sessionRows=new SurveyorNativeRecords(session,0,9).Records.ToDictionary(r=>r.Id);
        var actors=new List<SurveyorJunctionProjectionActor28>();
        foreach(var frame in recovery.Current28())
        {
            var row=(frame.Session?sessionRows:routeRows)[frame.Id];
            if(row.Tag!=0x6a6e4f62||row.Asset!=frame.Asset||!packet.NativeCurves.TryGetValue(frame.Handle,out var curve)||!NativeJunctionDisplay.TryResolveKnot(native,frame.Handle,BitConverter.UInt32BitsToSingle(frame.DistanceBits),frame.Forward,curve.TraversalLength,out uint knot))throw new InvalidDataException("Projection escaped its typed current source/knot ownership.");
            actors.Add(new(new(frame.Session,frame.Id),row.Offset,row.PayloadLength,frame.Asset,frame.NativeRecordSha256,frame.Position,frame.YawBits,frame.Layer,frame.Handle,frame.DistanceBits,frame.Forward,knot,_routeTrack18.ReadJunctionBranch27(knot)));
        }
        return new("surveyor-junction-native-inputs/1",NativeBytes.Hash(route),NativeBytes.Hash(session),NativeBytes.Hash(banks.Route),NativeBytes.Hash(banks.Session),_junctionResource27!.ConfigSha256,actors.AsReadOnly(),recovery.Protected28());
    }
}
#endif
