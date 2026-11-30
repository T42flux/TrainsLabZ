using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private static string JunctionLibraryIdentityPlayer83()
    {
#if TRAINZLAB_PLAYER
        return Runtime.Sessions.JunctionCondition.LibrarySourceSha;
#else
        return GeneratedScript83.Lifted.SourceSha256;
#endif
    }

    private uint GeneratedJunctionActor83(DirectCondition83 state)
    {
        var actor=directRuleActors83.Values.SingleOrDefault(a=>a.SessionId==state.SessionId&&a.RuleIndex==state.RuleIndex&&a.ClassName==state.ClassName&&a.LibrarySha256==state.LibrarySha256);
        return actor?.Identity??throw new InvalidDataException("Generated junction condition has no original rule endpoint.");
    }
    private GeneratedJunctionCondition83 BindGeneratedJunction83(DirectCondition83 state,JsonElement properties,bool start=false,
        Func<string,int?>? candidateDirection=null)
    {
        if(state.LibrarySha256!=JunctionLibraryIdentityPlayer83())throw new InvalidDataException("Generated junction library content differs.");
        var owner=new GeneratedJunctionCondition83(properties,candidateDirection??ConditionJunctionDirection83,
            (major,minor,delay)=>
            {
                uint actor=GeneratedJunctionActor83(state);
                if(!(NativePostedRouter??throw new InvalidOperationException("No source junction Timer router.")).Post(actor,actor,major,minor,NativeMessageDelay83.Milliseconds(delay)))
                    throw new InvalidOperationException("Original junction Timer post refused.");
            },()=>compiledSessions83!.ResetGeneratedJunctionChildren83(state.SessionId,state.RuleIndex),
            text=>Console.Error.WriteLine("generated-junction: "+text),start);
        if(state.GeneratedJunction is{}saved)owner.Restore(saved);
        return owner;
    }
}
