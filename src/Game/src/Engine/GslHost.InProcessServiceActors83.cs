namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record InProcessServiceActor83(string SourceKey,string ClassName,string SourceSha,uint Identity);
    private Dictionary<string,InProcessServiceActor83> inProcessServiceActors83=new(StringComparer.Ordinal);

    /// <summary>Admit a real typed source library endpoint once from the world's
    /// persistent identity allocator. No captured address, train alias or synthetic
    /// broadcast identity supplies its sender. Content ownership is checked first.</summary>
    internal uint AdmitInProcessServiceActor83(string sourceKey,string className,string sourceSha)
    {
        ValidateInProcessServiceActor83(new(sourceKey,className,sourceSha,1),CommandSourceInProcess83());
        if(inProcessServiceActors83.TryGetValue(sourceKey,out var current))
        {
            if(current.ClassName!=className||current.SourceSha!=sourceSha)throw new InvalidDataException("Source library actor changed its immutable owner.");
            return current.Identity;
        }
        uint identity=(NativeServiceWorld?.IdentityPool??throw new InvalidOperationException("Source library admission needs the actual native identity pool.")).Allocate();
        if(identity is 0 or uint.MaxValue)throw new InvalidDataException("Native library admission allocated a reserved identity.");
        inProcessServiceActors83.Add(sourceKey,new(sourceKey,className,sourceSha,identity));return identity;
    }
    public string? InProcessServiceActorKey83(uint identity)
        =>inProcessServiceActors83.Values.SingleOrDefault(a=>a.Identity==identity)?.SourceKey;
    private static void ValidateInProcessServiceActor83(InProcessServiceActor83 actor,IReadOnlyDictionary<string,System.Text.Json.JsonElement> records)
    {
        if(actor.Identity is 0 or uint.MaxValue||actor.SourceKey is null||actor.ClassName is null||actor.SourceSha is not{Length:64})
            throw new InvalidDataException("Invalid typed source library actor identity.");
        var matches=records.Values.Where(r=>r.TryGetProperty("scriptClass",out var name)&&name.GetString()==actor.ClassName&&
            r.TryGetProperty("compiledLibrary",out var library)&&library.TryGetProperty("sha256",out var sha)&&sha.GetString()==actor.SourceSha&&
            actor.SourceKey=="script-library:"+r.GetProperty("kuid").GetString()+":"+r.GetProperty("revision").GetInt32()).ToArray();
        if(matches.Length!=1)throw new InvalidDataException("Typed library actor has no exact original source asset/class/body: "+actor.SourceKey);
    }
    private Dictionary<string,InProcessServiceActor83> PrepareInProcessServiceActors83(Dictionary<string,InProcessServiceActor83> saved)
    {
        if(saved is null||saved.Count>4096||saved.Values.Select(a=>a.Identity).Distinct().Count()!=saved.Count)
            throw new InvalidDataException("Invalid typed source library actor registry.");
        var source=LoadInProcessCommandSource83();uint ceiling=RequestRestoreWorld83().IdentityPool?.Ceiling??throw new InvalidOperationException("No candidate source identity pool.");
        var occupied=RequestRestoreOccupied83();
        if(ActiveInProcessRestoreContext83 is{}candidate)
        {
            var checkpoint=InProcessCheckpoint83.ReadVerifiedDocument(candidate.Document.VmStatics??
                throw new InvalidDataException("Candidate source actors have no compiled checkpoint."));
            if(checkpoint.Sections.TryGetValue("driver-setup",out var rules))
                foreach(var actor in rules.State.GetProperty("actors").EnumerateObject())
                    occupied.Add(actor.Value.GetProperty("identity").GetUInt32());
        }
        else occupied.UnionWith(DirectSessionActorIdentities83);
        foreach(var pair in saved)
        {
            ValidateInProcessServiceActor83(pair.Value,source);
            if(pair.Key!=pair.Value.SourceKey||pair.Value.Identity>=ceiling||occupied.Contains(pair.Value.Identity))
                throw new InvalidDataException("Saved source library actor collides with a canonical native owner or is outside its allocator continuation.");
        }
        return new(saved,StringComparer.Ordinal);
    }
}
