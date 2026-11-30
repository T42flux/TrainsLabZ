using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    private void StepDirectCameraRule89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule,JsonElement properties,double clock)
    {
        const int stateSlot=30;
        var state=rule.TryGetLocal(stateSlot)?.StringValue is{}saved
            ?JsonSerializer.Deserialize<SourceCameraState89>(saved)??throw new InvalidDataException("Missing source camera continuation.")
            :new SourceCameraState89();
        SourceAuthoredCameraRule89.Validate(state);
        if(state.Due is{}due)
        {
            if(rule.Pc!=DirectEffectDelay83||rule.Wait?.DueClockSeconds!=due)
                throw new InvalidDataException("Original camera sleep lost its exact rule deadline.");
            if(clock<due)return;
            rule.Wait=null;Wakes++;WaitRetirements++;rule.State=CompiledSessionRuleState83.Ready;
        }
        var plan=SourceAuthoredCameraRule89.Decode(properties);
        SourceCameraReply89 Emit(SourceCameraCall89 call)
        {
            if(call.Operation==SourceCameraOperation89.Log){_host.Log(call.Text!);return new();}
            if(call.Operation is SourceCameraOperation89.Delay or SourceCameraOperation89.Complete)return new();
            var result=TypedHost83.ApplyAuthoredEffect(new(session.Id,rule.RuleIndex,rule.ClassName,rule.Method,properties,CompiledSessionEffectKind83.Camera,call));
            if(!result.Applied)throw new InvalidDataException(result.Error??"No actual original camera API owner.");
            TypedEffects83++;
            return result.CameraReply??throw new InvalidDataException("Original camera API omitted its typed response.");
        }
        var next=SourceAuthoredCameraRule89.Step(plan,state,clock,Emit);
        rule.SetLocal(stateSlot,new(){Kind=SnapshotLocal83.KindString,StringValue=JsonSerializer.Serialize(next)});
        if(next.Stage==4){SetDirectComplete83(rule,true);BeginDirectChildren83(session,rule,properties);return;}
        if(next.Due is not{}deadline)throw new InvalidDataException("Original camera coroutine lost its next source sleep.");
        SetDirectTime83(rule,clock,deadline-clock,DirectEffectDelay83);
    }
}
