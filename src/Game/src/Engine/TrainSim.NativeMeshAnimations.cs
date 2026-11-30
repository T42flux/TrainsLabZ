namespace TrainzLab.Engine;

public enum NativeMeshAnimationOperation
{
    SetFrame,SetState,GetFrame,GetFrameCount,SetSpeed,SetVisible
}

public sealed partial class TrainSim
{
    /// <summary>Current per-car MeshObject receivers, with raw binary32
    /// transport. Original unknown names return0/no-op. Missing source model
    /// ownership is explicitly refused, never replaced by a VM shadow value.
    /// Visibility/fade uses its separately pinned source slot/resource owner;
    /// mesh replacement remains a separate contract.</summary>
    public bool TryNativeMeshAnimation(TrainVehicle car,NativeMeshAnimationOperation operation,string slot,
        uint valueWord,uint durationWord,out uint resultWord,out string? refusal)
    {
        resultWord=0;refusal=null;
        if(!_vehicleAnimations.TryGetValue(car,out var model))
        {refusal="No current original mesh animation model owner: "+car.SourceKey;return false;}
        if(!Enum.IsDefined(operation))
        {refusal="Unbound original mesh animation operation: "+operation;return false;}
        if(string.IsNullOrEmpty(slot))
        {refusal="Empty original mesh-slot argument/logging path has not been recovered.";return false;}
        if(operation==NativeMeshAnimationOperation.SetVisible)
        {
            if(!model.SetMeshVisible(slot,valueWord!=0,BitConverter.UInt32BitsToSingle(durationWord)))
            {refusal="Original visibility table or exported slot geometry is unavailable for "+car.SourceKey+"/"+slot;return false;}
            return true;
        }
        //50019C/500288/4FE69C guard the original slot index/holder. The
        // wrappers resolve an absent name toFFFFFFFF: zero/no-op is source
        // behavior, not a substitute for an unsupported owner or operation.
        if(!model.MeshSlots.TryGetValue(slot,out var owner))return true;
        var holder=owner.Holder;float value=BitConverter.UInt32BitsToSingle(valueWord);
        switch(operation)
        {
            case NativeMeshAnimationOperation.GetFrame:
                resultWord=BitConverter.SingleToUInt32Bits(holder.GetFrame());return true;
            case NativeMeshAnimationOperation.GetFrameCount:
                resultWord=BitConverter.SingleToUInt32Bits((float)holder.SpecificationFrameCount);return true;
            case NativeMeshAnimationOperation.SetFrame:
                holder.SetFrame(value,BitConverter.UInt32BitsToSingle(durationWord));break;
            case NativeMeshAnimationOperation.SetState:
                holder.SetState(valueWord!=0);break;
            case NativeMeshAnimationOperation.SetSpeed:
                holder.SetSpeed(value);break;
        }
        model.PublishPose();return true;
    }
}
