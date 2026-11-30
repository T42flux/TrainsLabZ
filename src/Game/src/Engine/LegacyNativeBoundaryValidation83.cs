namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;

    public static class LegacyNativeBoundaryValidation83
    {
        /// <summary>Validate every field the actual old native writer retained.
        /// New schema fields may be additive, but existing physical/control/cab/
        /// clock/RNG/queue/identity values cannot be replaced by startup values.
        /// Only the explicitly absent source-router owner may be newly admitted;
        /// old object-identity entries remain exact, with additive source aliases.</summary>
        public static void Validate(string originalNativeJson,string actualCandidateNativeJson)
        {
            using var old=JsonDocument.Parse(originalNativeJson,new(){MaxDepth=256});
            using var candidate=JsonDocument.Parse(actualCandidateNativeJson,new(){MaxDepth=256});
            void Same(JsonElement a,JsonElement b,string path)
            {
                if(path=="native.world.sourceScriptRouter"&&a.ValueKind==JsonValueKind.Null)
                {
                    if(b.ValueKind is not(JsonValueKind.Null or JsonValueKind.Object))throw new InvalidDataException("Legacy source-router admission has no typed owner.");
                    return;
                }
                if(a.ValueKind!=b.ValueKind)throw new InvalidDataException("Legacy native field type changed: "+path);
                switch(a.ValueKind)
                {
                    case JsonValueKind.Object:
                        foreach(var p in a.EnumerateObject())
                        {if(!b.TryGetProperty(p.Name,out var next))throw new InvalidDataException("Legacy native field omitted: "+path+"."+p.Name);Same(p.Value,next,path+"."+p.Name);}
                        break;
                    case JsonValueKind.Array:
                        if(a.GetArrayLength()!=b.GetArrayLength())throw new InvalidDataException("Legacy native array population changed: "+path);
                        for(int i=0;i<a.GetArrayLength();i++)Same(a[i],b[i],path+"["+i+"]");
                        break;
                    case JsonValueKind.Number:
                        // Decimal comparison never rounds 64-bit identifiers
                        // through double; f32 serialization lexemes may vary.
                        if(a.TryGetDecimal(out decimal x)&&b.TryGetDecimal(out decimal y)?x!=y:a.GetRawText()!=b.GetRawText())throw new InvalidDataException("Legacy native numeric field changed: "+path);
                        if(a.GetDouble()==0&&b.GetDouble()==0&&BitConverter.DoubleToInt64Bits(a.GetDouble())!=BitConverter.DoubleToInt64Bits(b.GetDouble()))throw new InvalidDataException("Legacy native signed zero changed: "+path);
                        break;
                    case JsonValueKind.String:
                        if(a.GetString()!=b.GetString())throw new InvalidDataException("Legacy native string field changed: "+path);
                        break;
                    default:
                        if(a.GetRawText()!=b.GetRawText())throw new InvalidDataException("Legacy native field changed: "+path);
                        break;
                }
            }
            Same(old.RootElement,candidate.RootElement,"native");
            int oldPopulation=old.RootElement.GetProperty("physicalContacts").GetProperty("registry").GetProperty("version").GetInt32();
            int newPopulation=candidate.RootElement.GetProperty("physicalContacts").GetProperty("registry").GetProperty("version").GetInt32();
            if(oldPopulation!=1||newPopulation!=1)throw new InvalidDataException("Legacy population1 cannot be relabeled as a newer registry population.");
        }
    }
}
