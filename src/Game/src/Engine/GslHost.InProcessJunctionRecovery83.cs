namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectJunctionRecovery83(uint Junction,int PointDirection,int[] Directions,uint[] Tracks,
        int Selected=-1,uint Point=0,ulong IssuedAfter=0,bool Ready=false);

    private bool TickDirectJunctionRecovery83(DirectDriverDomain83 domain)
    {
        var world=NativeServiceWorld!;var graph=world.SourceTrackGraph!;
        var state=world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.State;
        bool trackmarkScope=domain.Issued&&!domain.Reached&&domain.Cursor<domain.Steps.Length&&
            domain.Steps[domain.Cursor].Method=="DriverVisitTrackMark"&&(domain.StuckTickAt83 is not null||domain.JunctionRecovery83 is not null);
        bool scope=trackmarkScope||DirectIndustryTrainScope92(domain)||domain.ClearingJunctions83 is{Count:>0}||domain.Issued&&!domain.Reached&&domain.Cursor<domain.Steps.Length&&domain.Steps[domain.Cursor].Method=="DriverTakeJunction";
        if(!scope)
        {
            var dropped=domain.JunctionRecovery83 is{}ended?ended.Tracks.Append(ended.Point).Where(id=>id!=0).ToArray():[];
            foreach(uint id in dropped)domain.Permits.Remove(id);
            domain.JunctionRecovery83=null;
            ReleaseUnreferencedDirectDriverPermits88(domain,dropped);
            domain.StuckTickAt83=null;domain.StuckTicks83=0;
            return true;
        }
        if(domain.JunctionRecovery83 is{}pending)
        {
            if(!pending.Ready)return false;
            if(!graph.TryJunction(pending.Junction,out var point))throw new InvalidDataException("Stuck recovery lost its source point.");
            if(pending.Selected<0)
            {
                int selected=Array.FindIndex(pending.Tracks,id=>id!=0&&graph.TryPermit(id,out var permit)&&permit.State==1);
                if(selected<0){domain.JunctionRecovery83=pending with{Ready=false};return false;}
                for(int i=0;i<pending.Tracks.Length;i++)
                    if(i!=selected&&pending.Tracks[i]!=0&&graph.TryPermit(pending.Tracks[i],out var discarded))
                    {graph.Permits.Release(discarded);domain.Permits.Remove(discarded.Identity);}
                int direction=pending.PointDirection<0?pending.Directions[selected]:pending.PointDirection;
                ulong sequence=NativePostedRouter!.Sequence;
                var permit=graph.RequestJunction(point,domain.Manager,direction);
                if(permit is null){domain.JunctionRecovery83=null;FinishRecovery();return false;}
                domain.Permits.Add(permit.Identity);
                domain.JunctionRecovery83=pending with{Selected=selected,Point=permit.Identity,PointDirection=direction,Ready=false,IssuedAfter=sequence};
                return false;
            }
            if(!graph.TryPermit(pending.Point,out var granted)||granted.State!=1)
            {domain.JunctionRecovery83=pending with{Ready=false};return false;}
            if(!point.Control.SetDirection(pending.PointDirection))throw new InvalidOperationException("Original recovery point rejected its granted direction.");
            domain.JunctionRecovery83=null;FinishRecovery();return false;
        }
        // BeginAITrainStuck is scoped and idempotent; the first source tick is
        // one second, subsequent ticks five. StartedMoving ends this scope.
        if(domain.StuckTickAt83 is null)
        {
            if(state.Stop!=0){domain.StuckTickAt83=LastAuthoritativeSubmittedClock+1;domain.StuckTicks83=0;}
            return true;
        }
        if(LastAuthoritativeSubmittedClock<domain.StuckTickAt83)return true;
        domain.StuckTickAt83=LastAuthoritativeSubmittedClock+5;
        if(state.ControlType!=NativeTrainControl.Autopilot){domain.StuckTicks83=0;return true;}
        domain.StuckTicks83++;
        var block=ReadDirectAutopilotBlockers83(domain.Manager);
        if(block.Junction is not{}identity||!graph.TryJunction(identity,out var junction))
        {FinishRecovery();return domain.Error is null;}
        int relative=world.GetNativeJunctionDirectionToTrain(identity,domain.Manager);
        bool held=domain.Permits.Any(id=>graph.TryPermit(id,out var p)&&p.State!=2&&ReferenceEquals(p.ObjectRecord,junction.Record));
        if(held)
        {
            _=world.SwitchNativeJunctionForTrain(identity,domain.Manager,relative==-1?junction.Control.Direction:-1);
            FinishRecovery();return domain.Error is null;
        }
        // Original AITrainStoppedMoving uses permit-only navigation, preferring
        // a change when approaching the stem. No arrival or branch is forced.
        int pointDirection=-1;int[] directions;
        if(relative==-1)directions=SourceJunctionRecoveryOrder83.PreferChange(junction.Control.Direction);
        else if(relative is>=0 and<=2){directions=[-1];pointDirection=relative;}
        else {FinishRecovery();return domain.Error is null;}
        StopDirectDriverForPermit83(domain.Manager);
        ulong after=NativePostedRouter!.Sequence;
        var tracks=new uint[directions.Length];
        for(int i=0;i<directions.Length;i++)
        {
            var permit=graph.RequestJunctionTrack(junction,domain.Manager,directions[i]);
            if(permit is null)continue;
            tracks[i]=permit.Identity;domain.Permits.Add(permit.Identity);
        }
        if(tracks.All(id=>id==0)){FinishRecovery();return domain.Error is null;}
        domain.JunctionRecovery83=new(identity,pointDirection,directions,tracks,IssuedAfter:after);
        return false;

        void FinishRecovery()
        {
            world.DirectDriverControl83(domain.Manager,NativeTrainControl.Autopilot);
            if(domain.StuckTicks83>3)
            {
                domain.Error="Original ThreadAITrainStuck stopped its still-blocked schedule after four source ticks.";
                domain.RetryableScheduleFailure83=true;
            }
        }
    }
}

/// <summary>GetJunctionTrackPermit's direction1000 candidate order, in source order.</summary>
public static class SourceJunctionRecoveryOrder83
{
    public static int[] PreferChange(int current)
        =>current==0?[2,1,0]:[0,1,2];
}
