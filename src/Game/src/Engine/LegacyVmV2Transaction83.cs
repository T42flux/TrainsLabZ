namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;

    /// <summary>One transaction across the actual application/native and host
    /// participant set. Missing owners are never supplied from a fresh capture.
    /// Callbacks prepare detached candidates and publish direct stores only.</summary>
    public static class LegacyVmV2Transaction83
    {
        public sealed record Section83(string Schema,JsonElement State,string Provenance);
        public sealed record Binding83(string Name,string Schema,Func<JsonElement,object> Prepare,
            Func<object?> ReadLive,Action<object?> Publish,Action<object>? DisposeCandidate=null,Action<object?>? RetirePrevious=null);
        internal sealed record Candidate83(Binding83 Binding,object Value,object? Previous);
        public sealed record Commit83(bool Published,IReadOnlyList<string> RetirementFailures);
        public sealed class Prepared83 : IDisposable
        {
            private readonly Candidate83[] candidates;
            private readonly Action boundaryGuard;
            private bool committed,disposed,attempted;
            private Prepared83(Candidate83[] candidates,Action guard){this.candidates=candidates;boundaryGuard=guard;}
            public Commit83 Commit()
            {
                if(disposed||committed||attempted)throw new InvalidOperationException("Legacy transaction is not pending.");
                attempted=true;
                // Re-read original/source/global store and candidate admission
                // receipts immediately before the first store. No disk progress
                // adoption or object retirement is allowed before this boundary.
                boundaryGuard();int published=0;
                try{foreach(var item in candidates){published++;item.Binding.Publish(item.Value);}}
                catch(Exception failure)
                {
                    var errors=new List<Exception>{failure};
                    for(int i=published-1;i>=0;i--)try{candidates[i].Binding.Publish(candidates[i].Previous);}catch(Exception rollback){errors.Add(rollback);}
                    throw new AggregateException("Legacy host publication failed; previous owners restored where possible.",errors);
                }
                committed=true;var retire=new List<string>();
                foreach(var item in candidates)try{item.Binding.RetirePrevious?.Invoke(item.Previous);}catch(Exception failure){retire.Add(item.Binding.Name+": "+failure.Message);}
                return new(true,retire);
            }
            public void Dispose()
            {
                if(disposed)return;disposed=true;
                var errors=new List<Exception>();
                if(!committed)foreach(var c in candidates)try{c.Binding.DisposeCandidate?.Invoke(c.Value);}catch(Exception e){errors.Add(e);}
                if(errors.Count>0)throw new AggregateException("Legacy candidate disposal failures retained.",errors);
            }
            internal static Prepared83 Create(Candidate83[] candidates,Action guard)=>new(candidates,guard);
        }
        public static Prepared83 Prepare(IReadOnlyList<string> required,
            IReadOnlyDictionary<string,Section83> sections,IReadOnlyList<Binding83> bindings,
            Action validateActualBoundaries)
        {
            ArgumentNullException.ThrowIfNull(validateActualBoundaries);
            if(required.Count==0||required.Distinct(StringComparer.Ordinal).Count()!=required.Count||
                bindings.Select(b=>b.Name).Distinct(StringComparer.Ordinal).Count()!=bindings.Count||
                !required.Order(StringComparer.Ordinal).SequenceEqual(bindings.Select(b=>b.Name).Order(StringComparer.Ordinal))||
                !required.Order(StringComparer.Ordinal).SequenceEqual(sections.Keys.Order(StringComparer.Ordinal)))
                throw new InvalidDataException("Legacy migration needs the exact complete actual participant inventory; no owner may be default-filled.");
            validateActualBoundaries();var values=new List<(Binding83 Binding,object Value)>();
            try
            {
                foreach(var binding in bindings)
                {
                    var section=sections[binding.Name];
                    if(section.Schema!=binding.Schema||string.IsNullOrWhiteSpace(section.Provenance))throw new InvalidDataException("Legacy participant schema/provenance differs: "+binding.Name);
                    values.Add((binding,binding.Prepare(section.State)??throw new InvalidDataException("Legacy participant prepared null: "+binding.Name)));
                }
                // Reading previous references is only rollback bookkeeping; no
                // live value is used to construct a missing converted section.
                var candidates=values.Select(v=>new Candidate83(v.Binding,v.Value,v.Binding.ReadLive())).ToArray();
                return Prepared83.Create(candidates,validateActualBoundaries);
            }
            catch(Exception failure)
            {
                var errors=new List<Exception>{failure};
                foreach(var v in values)try{v.Binding.DisposeCandidate?.Invoke(v.Value);}catch(Exception disposal){errors.Add(disposal);}
                if(errors.Count==1)throw;
                throw new AggregateException("Legacy preparation and candidate cleanup failed.",errors);
            }
        }
    }
}
