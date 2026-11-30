using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Actual ProductQueue readback: Count is GetQueueCount(), and the
/// dictionary is the original GetProductList()/CountProductMatching result.
/// A missing MapObject or queue is represented by a null receiver, not zero.</summary>
public sealed record SourceAuthoredProductQueueInput83(int Count,IReadOnlyDictionary<string,int> Products);

/// <summary>Typed predicates from the original ConsistCheckRule,
/// ResourceCheckInfo and MultiJunctionAlignCheck libraries. No rule coroutine,
/// native manager, product queue or junction is owned by this value-only layer.</summary>
public static class SourceAuthoredNativePredicates83
{
    public static bool Consist(JsonElement properties,IReadOnlyList<IReadOnlyList<SourceAuthoredVehicleFilterInput83>> trains)
    {
        return GeneratedTrainPredicates83.Consist(properties,trains);
    }

    public static bool Resource(JsonElement properties,Func<string,string,SourceAuthoredProductQueueInput83?> readQueue)
        => Resource(properties,readQueue,_=>null);

    public static bool Resource(JsonElement properties,Func<string,string,SourceAuthoredProductQueueInput83?> readQueue,
        Func<string,string?> productName)
        => new GeneratedResourceCondition83(properties,readQueue,productName).Evaluate();

    internal static bool JunctionAllMode(JsonElement properties)
    {
        var mode=CompiledSessionProperties83.Find(properties,"multijunc/");
        return mode is { } fields &&
            CompiledSessionProperties83.Find(fields,"genericboolhandler.boolvalue") is { ValueKind: not JsonValueKind.Null } &&
            CompiledSessionProperties83.Flag(fields,"genericboolhandler.boolvalue");
    }

    public static bool Junctions(JsonElement properties,Func<string,int?> readDirection,string eventJunctionName)
    {
        // Source ThreadPollCondition selects VerifyAll when the mode is true,
        // VerifyOne when false. It does not select VerifyJunction/changed-only.
        var generated=new GeneratedJunctionCondition83(properties,readDirection,
            (_,_,_)=>throw new InvalidOperationException("A pure junction predicate cannot post."),
            ()=>throw new InvalidOperationException("A pure junction predicate cannot reset children."),
            _=>{},start:false);
        return generated.Predicate(eventJunctionName);
    }
}
