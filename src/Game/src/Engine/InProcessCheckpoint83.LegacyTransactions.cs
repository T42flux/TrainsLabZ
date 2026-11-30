namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;

    public sealed partial class InProcessCheckpoint83
    {
        private sealed record LegacyPrevious83(Prepared Prepared);
        /// <summary>Export the actual registered typed preparers, not a second
        /// manually-maintained owner inventory or a set of startup captures.</summary>
        public IReadOnlyList<LegacyVmV2Transaction83.Binding83> ExportLegacyTransactionBindings83()
        {
            lock(gate)
            {
                RequireInventory();var result=new List<LegacyVmV2Transaction83.Binding83>();
                foreach(var pair in bindings)
                {
                    var binding=pair.Value;Prepared? prepared=null;
                    result.Add(new(pair.Key,binding.Schema,state=>prepared=binding.Prepare(state),
                        ()=>new LegacyPrevious83(prepared??throw new InvalidOperationException("Legacy owner was not prepared.")),
                        value=>{if(value is Prepared candidate)candidate.Publish();else if(value is LegacyPrevious83 before)before.Prepared.Rollback();else throw new InvalidDataException("Invalid prepared legacy owner token.");},
                        value=>((Prepared)value).DisposeCandidate(),value=>((LegacyPrevious83)value!).Prepared.RetirePrevious()));
                }
                return result;
            }
        }
        /// <summary>Materialize a source-bound carrier only from explicit
        /// recovered/new-epoch sections. Never calls a live Capture callback.</summary>
        public string CreateLegacyDocument83(IReadOnlyDictionary<string,LegacyVmV2Transaction83.Section83> sections,double clock)
        {
            lock(gate)
            {
                RequireInventory();
                if(!double.IsFinite(clock)||clock<0||!bindings.Keys.SequenceEqual(sections.Keys.OrderBy(k=>k,StringComparer.Ordinal)))
                    throw new InvalidDataException("Full legacy section inventory or source clock differs; missing participants cannot be default-filled.");
                var converted=new SortedDictionary<string,Section>(StringComparer.Ordinal);
                foreach(var pair in bindings)
                {
                    var section=sections[pair.Key];
                    if(section.Schema!=pair.Value.Schema||string.IsNullOrWhiteSpace(section.Provenance))throw new InvalidDataException("Legacy section schema/provenance differs: "+pair.Key);
                    converted.Add(pair.Key,new(section.Schema,section.State.Clone(),Hash(section.State)));
                }
                var doc=new Document(Schema,mapId,clock,new(sources,StringComparer.Ordinal),converted,"");
                doc=doc with{ContentSha256=DocumentHash(doc)};
                string text=JsonSerializer.Serialize(doc,Options);
                if(Encoding.UTF8.GetByteCount(text)>MaximumBytes)throw new InvalidDataException("Converted legacy document exceeds the original size guard.");
                return text;
            }
        }
    }
}
