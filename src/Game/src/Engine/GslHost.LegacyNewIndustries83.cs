namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using TrainzLab.Assets;

    public sealed partial class GslHost
    {
        internal JsonElement PrepareLegacyNewIndustries83(string original,SessionSnapshotDoc actualCandidate,SceneAssets actualAssets)
        {
            ulong observed=LegacyNewIndustryBoundary83.Prepare(original,actualCandidate);
            var native=actualCandidate.Native!;
            var source=NativeIndustrySource83.Load(Path.Combine(actualAssets.AssetsDir,"maps",actualAssets.MapId));
            var actors=new Dictionary<int,uint>();
            foreach(var industry in source.Industries)
            {
                string key=industry.RecordOffset.ToString(CultureInfo.InvariantCulture);
                if(!native.World.ObjectIdentities.TryGetValue(key,out uint id)||id==0||id>=native.IdentityCeiling||actors.Values.Contains(id))
                    throw new InvalidDataException("NEW industry storage requires actual admitted canonical map actors.");
                actors.Add(industry.RecordOffset,id);
            }
            // Explicit NEW observer/loading storage. These constructors read
            // immutable source definitions, not a fresh host/world capture. No
            // contact scan, loading Start/Tick, script activation or post occurs.
            var triggers=new NativeIndustryTriggers83(source,actors,
                ()=>throw new InvalidOperationException("Admission cannot observe vehicles."),
                (_,_,_,_)=>throw new InvalidOperationException("Admission cannot post trigger events."));
            var loading=new NativeIndustryLoading83(source,Path.Combine(actualAssets.AssetsDir,"catalog"),
                _=>throw new InvalidOperationException("Admission cannot start a transfer."),
                (_,_)=>throw new InvalidOperationException("Admission cannot query a transfer filter."),
                _=>throw new InvalidOperationException("Admission cannot emit a loading effect."),
                (_,_,_,_)=>throw new InvalidOperationException("Admission cannot post loading events."));
            var saved=new DirectIndustryCheckpoint83(source.SourceSha256,actors,triggers.Capture(),new(),loading.Capture(),new(StringComparer.Ordinal),observed);
            return JsonSerializer.SerializeToElement(saved,new JsonSerializerOptions(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase});
        }
    }
}
