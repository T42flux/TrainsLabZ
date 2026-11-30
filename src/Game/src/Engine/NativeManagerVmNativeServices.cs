using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Live synchronous native services for the duplex bridge. Service
/// names describe their recovered owner operation, not a guessed GSL overload.
/// The loaded VM host binds exact signatures to these names explicitly.</summary>
public sealed class NativeManagerVmNativeServices
{
    private readonly Dictionary<uint,NativeManagerControlGraph> managers=[];
    private readonly Dictionary<uint,Vehicle> vehicles=[];
    public sealed class Vehicle
    {
        public required NativeSourceVehicleGeometry.Vehicle Geometry { get; init; }
        public required NativeTraversalFailure.State Failure { get; init; }
        public required Func<byte> Reversed { get; init; }
        public required Func<byte> StopRequest { get; init; }
        public required Func<NativeManagerControlGraph?> Manager { get; init; }
    }
    public void BindManager(uint identity,NativeManagerControlGraph graph)
    {Validate(identity);managers.Add(identity,graph);}
    public void BindVehicle(uint identity,Vehicle vehicle)
    {Validate(identity);vehicles.Add(identity,vehicle);}
    private void Validate(uint identity)
    {
        if(identity is 0 or uint.MaxValue||managers.ContainsKey(identity)||vehicles.ContainsKey(identity))
            throw new InvalidDataException("Native VM node identity is absent, retired or already bound.");
    }
    public void Retire(uint identity)
    {if(!managers.Remove(identity)&&!vehicles.Remove(identity))throw new KeyNotFoundException("Native VM node was not bound.");}
    public JsonElement Invoke(string service,uint identity,IReadOnlyList<JsonElement> arguments)
    {
        if(service.StartsWith("vehicle.",StringComparison.Ordinal))
        {
            Count(0);var owner=vehicles[identity];
            return service switch
            {
                "vehicle.speed"=>NativeManagerVmTransaction.F32(owner.Geometry.Speed),
                "vehicle.reversed"=>NativeManagerVmTransaction.U32(owner.Reversed()),
                "vehicle.derailed"=>NativeManagerVmTransaction.U32(owner.Failure.Derailed),
                "vehicle.stop-request"=>NativeManagerVmTransaction.U32(owner.StopRequest()),
                _=>throw new NotSupportedException("Unbound vehicle VM native: "+service)
            };
        }
        var graph=managers.TryGetValue(identity,out var manager)?manager:
            vehicles[identity].Manager()??throw new InvalidOperationException("Vehicle has no current manager owner.");
        switch(service)
        {
            case "manager.demand":Count(0);return NativeManagerVmTransaction.F32(graph.State.Demand);
            case "manager.signed-speed":Count(0);return NativeManagerVmTransaction.F32(graph.State.SignedSpeed);
            case "manager.mode":Count(0);return NativeManagerVmTransaction.U32(graph.State.Mode);
            case "manager.braking":Count(0);return NativeManagerVmTransaction.U32(graph.Brakes.ReportsBraking()?1u:0u);
            case "controls.request-train-handle":Count(1);graph.EngineControls.Brake.RequestTrainHandle(NativeManagerVmTransaction.ReadF32(arguments[0]));break;
            case "controls.request-train-mode":Count(1);graph.EngineControls.Brake.RequestTrainMode(unchecked((int)ReadWord(arguments[0])));break;
            case "controls.request-reverser":Count(1);graph.EngineControls.Brake.RequestReverser(unchecked((int)ReadWord(arguments[0])));break;
            case "controls.request-dynamic-mode":Count(1);graph.EngineControls.Brake.RequestDynamicMode(unchecked((int)ReadWord(arguments[0])));break;
            default:throw new NotSupportedException("Unbound manager VM native: "+service);
        }
        return NativeManagerVmTransaction.Null();
        void Count(int count){if(arguments.Count!=count)throw new InvalidDataException("Wrong native VM service arity.");}
    }
    private static uint ReadWord(JsonElement value)=>value.GetProperty("type").GetString() is "u32" or "i32"
        ?value.GetProperty("bits").GetUInt32():throw new InvalidDataException("Expected raw native uint32 word.");
}
