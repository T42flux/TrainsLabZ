using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original3ee11c/37c6f8 predicate: exact a.pant0 in unfiltered model attachments.
/// Engine setting storage or a powered flag does not supply an animation resource.</summary>
public sealed class NativePantographCapability89
{
    private readonly Dictionary<string,bool> source=new(StringComparer.Ordinal);
    public string SourceSha256 {get;}
    public NativePantographCapability89(VehicleAnimationCatalogue catalogue)
    {
        SourceSha256=catalogue.MetadataSha256;
        foreach(var pair in catalogue.Vehicles)
            source.Add(pair.Key,pair.Value.Parts.Any(p=>catalogue.Models[p.Model].Attachments.Any(a=>a.Name=="a.pant0")));
    }
    /// <summary>False return means unknown source, not an authored negative.</summary>
    public bool TryGet(string traincar,out bool authored)=>source.TryGetValue(traincar,out authored);
    /// <summary>Original menu tests front/rear bits independently; higher engine bits are not UI state.</summary>
    public static int StateForUi(uint nativeParameter)=>(int)(nativeParameter&3u);
    public static string DisabledReason(string vehicle,string traincar,bool known,bool authored)=>!known
        ?$"Original pantograph model metadata is not bound for '{vehicle}' ({traincar})."
        :!authored?$"'{vehicle}' ({traincar}) has no original pantograph attachment."
        :$"'{vehicle}' ({traincar}) declares a pantograph, but its original animation owner is not bound.";
}
