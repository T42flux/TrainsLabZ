using System.Security.Cryptography;
using System.Collections.ObjectModel;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

/// <summary>Existing layer names and the Surveyor-only lock bit have no physical
/// Driver effect. Prove their exact native codec replay instead of requiring the
/// user to rename/relock them back before playing. Visibility is a separate domain.</summary>
public sealed class UserLayerMetadata93
{
    private static readonly string[] Members=["route/mapfile.lyr","session/profile.lyr"];
    private readonly Dictionary<string,string> current;
    public IReadOnlyDictionary<string,string> CurrentSha256 {get;}
    public bool OnlyMetadataChanges {get;}
    private UserLayerMetadata93(Dictionary<string,string> hashes,bool only)
    {current=hashes;CurrentSha256=new ReadOnlyDictionary<string,string>(hashes);OnlyMetadataChanges=only;}
    public static UserLayerMetadata93? Prepare(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> edited)
    {
        if(original.Count!=edited.Count||original.Keys.Any(k=>!edited.ContainsKey(k)))throw new InvalidDataException("Layer metadata requires the complete original member set.");
        var hashes=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(string member in Members)
        {
            byte[] before=original[member],after=edited[member];if(before.AsSpan().SequenceEqual(after))continue;
            int bank=member.StartsWith("route/",StringComparison.Ordinal)?1:2;
            var a=new SurveyorNativeLayers(before,bank);var b=new SurveyorNativeLayers(after,bank);var replay=new SurveyorNativeLayers(before,bank);
            if(a.Version!=b.Version||!a.Overrides.SequenceEqual(b.Overrides)||!a.Layers.Select(l=>l.Slot).SequenceEqual(b.Layers.Select(l=>l.Slot)))
                throw new NotSupportedException("Layer creation/deletion/order/visibility overrides require their own complete runtime consumer.");
            foreach(var row in b.Layers)
            {
                var old=a.Layers.Single(l=>l.Slot==row.Slot);
                if(((old.Flags^row.Flags)&~2)!=0)throw new NotSupportedException("Only the editor lock bit and layer names are metadata; visibility/other flags were not discarded.");
                replay.Rename(row.Slot,row.NameBytes);replay.SetFlags(row.Slot,2,(row.Flags&2)!=0);
            }
            if(!replay.Encode().AsSpan().SequenceEqual(after))throw new InvalidDataException("Layer metadata contains bytes outside exact name/lock codec replay.");
            hashes.Add(member,Hash(after));
        }
        if(hashes.Count==0)return null;
        bool only=original.All(p=>hashes.ContainsKey(p.Key)||p.Value.AsSpan().SequenceEqual(edited[p.Key]));
        return new(hashes,only);
    }
    internal IReadOnlyDictionary<string,byte[]> PhysicalComparison(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> edited)
    {
        RequireNative(edited);var comparison=original.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        foreach(string member in current.Keys)comparison[member]=edited[member];
        return comparison; // Proof-only comparison; no published/native file is replaced.
    }
    public void RequireNative(IReadOnlyDictionary<string,byte[]> files)
    {foreach(var pin in current)if(!files.TryGetValue(pin.Key,out var bytes)||Hash(bytes)!=pin.Value)throw new InvalidDataException("Layer metadata proof differs from the actual complete user bundle.");}
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
