namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Original DD40 UpdateFan starts only this receiver's SpeedFanUp/SlowFanDown
    // continuation. It is not a scheduling turn for other cabins or KIN events.
    private void TickInProcessCabFan89(TrainVehicle car,double clock)
    {
        if(!double.IsFinite(clock)||clock<0)throw new InvalidDataException("Invalid interior script clock.");
        string key=car.SourceKey;
        var state=inProcessCabScripts83[key];
        if(state.ClassName!="DD40Cabin"||state.FanTarget is null||clock<state.FanDue)return;
        bool accelerate=state.FanTarget==true;float speed=state.FanSpeed;
        // Keep the source float steps, terminal turn and .5-second Sleep. A large
        // wall interval never replays an arbitrary burst of animation writes.
        if(accelerate)
        {
            if(speed<1){speed+=.1f;CabMeshInProcess83(car,NativeCabAnimationOperation83.SetSpeed,"fan",speed);CabMeshInProcess83(car,NativeCabAnimationOperation83.StartLoop,"fan",1);}
            else{speed=1;CabMeshInProcess83(car,NativeCabAnimationOperation83.SetSpeed,"fan",speed);}
        }
        else if(speed>.1f){speed-=.1f;CabMeshInProcess83(car,NativeCabAnimationOperation83.SetSpeed,"fan",speed);}
        else{speed=0;CabMeshInProcess83(car,NativeCabAnimationOperation83.Stop,"fan",0);}
        inProcessCabScripts83[key]=state with{FanSpeed=speed,FanDue=clock+.5,FanTarget=
            accelerate&&state.FanSpeed>=1||!accelerate&&state.FanSpeed<=.1f?null:state.FanTarget};
    }
}
