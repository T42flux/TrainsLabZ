using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    internal TrainSim? NativeServiceWorld {get;private set;}
    /// <summary>Runs on the engine thread inside the synchronous native-call
    /// reply. The real car control owner commits before the compiled caller
    /// continues; no VM state or coefficient cache is changed here.</summary>
    private object ApplyNativeVehicleTraction(JsonElement arguments)
    {
        if(arguments.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Vehicle traction arguments are not an object.");
        var world=NativeServiceWorld??throw new InvalidOperationException("No current native vehicle world is bound.");
        var native=world.NativeWorld??throw new InvalidOperationException("No installed native vehicle control owners.");
        string key=arguments.GetProperty("vehicle").GetString()??"";
        string method=arguments.GetProperty("operation").GetString()??"";
        var cars=native.Managers.SelectMany(manager=>manager.Members).Distinct().Where(car=>car.SourceKey==key).ToArray();
        if(cars.Length!=1)throw new InvalidDataException("Vehicle traction receiver is not one current canonical native car.");
        var car=cars[0];var owner=world.TractionControl(car)??throw new InvalidOperationException("Vehicle has no native traction owner.");
        if(method is "GetDefaultMaximumTractiveEffort" or "GetMaximumTractiveEffort" or "GetTractionMultiplier" or
            "GetSandingTractionMultiplier" or "GetWheelslipTractionMultiplier" or "GetWheelslipMomentumMultiplier")
        {
            if(arguments.TryGetProperty("valueWord",out _))throw new InvalidDataException("A source traction getter has no value argument.");
            return new{status="Observed",word=BitConverter.SingleToUInt32Bits(owner.Get(method))};
        }
        if(method is not("SetMaximumTractiveEffort" or "SetTractionMultiplier" or "SetSandingTractionMultiplier" or
            "SetWheelslipTractionMultiplier" or "SetWheelslipMomentumMultiplier"))
            throw new InvalidDataException("Unknown original Vehicle traction operation.");
        float value=BitConverter.UInt32BitsToSingle(arguments.GetProperty("valueWord").GetUInt32());
        var result=world.SetNativeVehicleTraction(car,method,value);
        if(result is NativeVehicleTractionState.SetResult.MissingOwner or NativeVehicleTractionState.SetResult.UnknownMethod)
            throw new InvalidOperationException("Native Vehicle traction owner refused "+result);
        return new{status=result.ToString()};
    }
}
