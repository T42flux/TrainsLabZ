namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text.Json;
    using S=LegacyVmV2Transaction83.Section83;

    public static class LegacyR4Packets84
    {
        public static IReadOnlyDictionary<string,S> Compose(IReadOnlyDictionary<string,S> recovered,
            IReadOnlyDictionary<string,S> actualSupplemental,IReadOnlyDictionary<string,S> authoritativeOther)
        {
            var result=new Dictionary<string,S>(StringComparer.Ordinal);
            foreach(var group in new[]{recovered,actualSupplemental,authoritativeOther})
                foreach(var pair in group)
                {
                    if(string.IsNullOrWhiteSpace(pair.Key)||string.IsNullOrWhiteSpace(pair.Value.Schema)||string.IsNullOrWhiteSpace(pair.Value.Provenance)||pair.Value.State.ValueKind==JsonValueKind.Undefined)
                        throw new InvalidDataException("Missing explicit legacy packet schema/state/provenance: "+pair.Key);
                    if(!result.TryAdd(pair.Key,pair.Value with{State=pair.Value.State.Clone()}))
                        throw new InvalidDataException("Legacy packet cannot replace another authoritative owner: "+pair.Key);
                }
            // The existing actual configured-owner transaction is the final
            // inventory authority. No assumed fixed count or missing defaults.
            return result;
        }
    }
}
