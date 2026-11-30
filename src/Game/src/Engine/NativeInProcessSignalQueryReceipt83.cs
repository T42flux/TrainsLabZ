namespace TrainzLab.Engine;

/// <summary>The actual compiled signal consumer's applied publication prefix.
/// This is a receipt for the native journal, not another event queue or clock.</summary>
public static class NativeInProcessSignalQueryReceipt83
{
    public const string Schema="source-compiled-signal-query-receipt83/1";
    public sealed record Signal(int Index,string Kuid,string[] Records);
    public sealed record State(bool Active,string Map,string TrackSha256,string BindingsSha256,
        string? SourceContent,ulong AppliedSequence,Signal[] Signals);

    public static void Validate(State saved,string map,string trackSha256,string bindingsSha256,
        IEnumerable<Signal> signals,NativeSignalQueryPublications83.Snapshot? transport,
        string? registryMap,string? registryContent)
    {
        static bool Hash(string? value)=>value is{Length:64}&&value.All(Uri.IsHexDigit);
        var expected=signals.OrderBy(s=>s.Index).ToArray();
        if(saved is null||saved.Map!=map||!Hash(saved.TrackSha256)||!Hash(saved.BindingsSha256)||
           saved.TrackSha256!=trackSha256||saved.BindingsSha256!=bindingsSha256||saved.Signals is null||
           saved.Signals.Length!=expected.Length||saved.Signals.Any(s=>s is null)||saved.Active!=(transport is not null)||
           (transport is null)!=(registryMap is null)||(registryMap is null)!=(registryContent is null))
            throw new InvalidDataException("Compiled signal-query receipt differs from its source/lifetime.");
        var actual=saved.Signals.OrderBy(s=>s.Index).ToArray();
        for(int i=0;i<expected.Length;i++)
            if(actual[i] is null||actual[i].Index!=expected[i].Index||actual[i].Kuid!=expected[i].Kuid||
               actual[i].Records is null||!actual[i].Records.SequenceEqual(expected[i].Records,StringComparer.Ordinal)||
               i>0&&actual[i-1].Index==actual[i].Index)
                throw new InvalidDataException("Compiled signal-query receipt has a foreign or duplicate signal slot.");
        if(transport is null)
        {
            if(saved.SourceContent is not null||saved.AppliedSequence!=0)
                throw new InvalidDataException("Inactive compiled signal-query owner has an applied publication prefix.");
            return;
        }
        NativeSignalQueryPublications83.Validate(transport);
        if(registryMap!=map||!Hash(saved.SourceContent)||saved.SourceContent!=registryContent||
           saved.AppliedSequence<transport.Acknowledged||saved.AppliedSequence>transport.Sequence)
            throw new InvalidDataException("Compiled signal-query applied prefix differs from its candidate native journal.");
    }
}
