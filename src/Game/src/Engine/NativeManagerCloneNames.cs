namespace TrainzLab.Engine;

/// <summary>Validation of the desktop split-manager display-name adapter.
/// NativeProductionComposition appends exactly "#split" to either the source
/// Train's name or a previous clone's name. The durable owner remains the
/// explicit SourceConsistIndex and canonical manager/member identities; this
/// display string does not replace those ownership checks.</summary>
public static class NativeManagerCloneNames
{
    public static bool IsDerivedFrom(string sourceName,string cloneName)
    {
        if(!cloneName.StartsWith(sourceName,StringComparison.Ordinal))return false;
        ReadOnlySpan<char> suffix=cloneName.AsSpan(sourceName.Length);
        if(suffix.IsEmpty)return false;
        const string step="#split";
        while(suffix.Length>=step.Length)
        {
            if(!suffix[..step.Length].SequenceEqual(step.AsSpan()))return false;
            suffix=suffix[step.Length..];
        }
        return suffix.IsEmpty;
    }
}
