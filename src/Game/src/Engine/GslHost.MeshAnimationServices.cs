using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private object ApplyNativeMeshAnimation(JsonElement arguments)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No current native mesh animation world is bound.");
        var native=world.NativeWorld??throw new InvalidOperationException("No installed native mesh animation owners.");
        string key=arguments.GetProperty("vehicle").GetString()??"";
        string operation=arguments.GetProperty("operation").GetString()??"";
        var cars=native.Managers.SelectMany(manager=>manager.Members).Distinct().Where(car=>car.SourceKey==key).ToArray();
        if(cars.Length!=1)throw new InvalidDataException("Mesh animation receiver is not one current canonical native car.");
        NativeMeshAnimationOperation method=operation switch
        {
            "SetMeshAnimationFrame"=>NativeMeshAnimationOperation.SetFrame,
            "SetMeshAnimationState"=>NativeMeshAnimationOperation.SetState,
            "GetMeshAnimationFrame"=>NativeMeshAnimationOperation.GetFrame,
            "GetMeshAnimationFrameCount"=>NativeMeshAnimationOperation.GetFrameCount,
            "SetMeshAnimationSpeed"=>NativeMeshAnimationOperation.SetSpeed,
            "SetMeshVisible"=>NativeMeshAnimationOperation.SetVisible,
            _=>throw new InvalidDataException("Unknown original MeshObject animation operation."),
        };
        string slot=arguments.GetProperty("slot").GetString()??throw new InvalidDataException("Mesh slot name is null.");
        uint value=arguments.GetProperty("valueWord").GetUInt32();
        uint duration=arguments.GetProperty("durationWord").GetUInt32();
        if(!world.TryNativeMeshAnimation(cars[0],method,slot,value,duration,out uint result,out string? refusal))
            throw new InvalidOperationException(refusal);
        return new{status="Observed",word=result};
    }
}
