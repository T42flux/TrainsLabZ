using System.Text.Json;
namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private object ApplyNativeTrainPriority(JsonElement arguments)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No authoritative native train world.");
        uint identity=arguments.GetProperty("train").GetUInt32();
        string method=arguments.GetProperty("operation").GetString()??"";
        if(method=="GetTrainPriorityNumber")return new{status="Observed",value=world.GetNativeTrainPriority(identity)};
        if(method=="SetTrainPriorityNumber")
        {
            int value=arguments.GetProperty("value").GetInt32();
            return new{status=world.SetNativeTrainPriority(identity,value)?"Applied":"PermissionDenied"};
        }
        throw new InvalidDataException("Unknown original Train priority operation.");
    }
}
