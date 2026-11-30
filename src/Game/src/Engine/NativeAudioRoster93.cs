using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Current physical-engine identities, independent of a Train's old
/// provenance roster. A split clone is an audio owner too; a coupled second
/// locomotive keeps its own engine bed without duplicating manager effects.</summary>
internal static class NativeAudioRoster93
{
    internal readonly record struct Row(NativeProductionWorld.Manager Manager,
        TrainVehicle Anchor,TrainVehicle? Engine,bool EngineOnly)
    {
        internal object VoiceOwner=>(object?)Engine??Manager.Key;
    }

    internal static void Fill(IReadOnlyList<NativeProductionWorld.Manager> managers,
        List<Row> rows,Func<TrainVehicle,bool>? powered=null)
    {
        rows.Clear();powered??=static car=>car.Spec?.Powered==true;
        foreach(var manager in managers)
        {
            var members=manager.Members;if(members.Count==0)continue;
            TrainVehicle? first=null;
            foreach(var car in members)if(powered(car)){first=car;break;}
            rows.Add(new(manager,first??members[0],first,false));
            if(first is null)continue;
            foreach(var car in members)
                if(!ReferenceEquals(car,first)&&powered(car))rows.Add(new(manager,car,car,true));
        }
    }

    internal static TrainAudioState State(Row row,int index,TrackNetwork network)
    {
        var state=row.Manager.ManagerGraph.State;var members=row.Manager.Members;
        // TrainHandle is the train BRAKE handle (+a4), not Cab power. Retain
        // fix8's normalized shared Input/TransitionInput source in Cab mode.
        float load=EngineDemand93.Input(state.Mode,row.Manager.ManagerGraph.EngineControls.Input,
             row.Engine?.Dynamics?.Air?.DccHandle,state.Demand);
        bool brake=false;
        foreach(var car in members)if(car.Dynamics?.Air?.VentActivity>1e-7f){brake=true;break;}
        float speed=MathF.Abs(state.SignedSpeed);
        return new(index,row.Manager.Name,false,speed,state.SignedSpeed<0?-1:1,
            load,brake,false,float.IsFinite(state.Damping)&&state.Damping>.005f,
            row.Engine is not null,members.Count,network.PositionAt(row.Anchor.Pose))
        {
            SilentRail=network.IsSilentRail(row.Anchor.Pose),
            DisableExtraTrackSounds=row.Anchor.Spec.DisableExtraTrackSounds
        };
    }
}
