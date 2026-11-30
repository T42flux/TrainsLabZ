namespace TrainzLab.Engine;

/// <summary>Whole source4e3c10: reciprocal selected passage, ordered native
/// branch cycles, original restoration and local/deferred publication.
/// Manual permit reference lifetime is a separate source owner.</summary>
public static class NativeJunctionPassageSwitch
{
    public sealed class Services
    {
        public required Func<bool> Attached {get;init;}
        public required Func<sbyte> ReadBranch {get;init;}
        public required Action<sbyte> WriteBranch {get;init;}
        public required Action CycleBranch {get;init;}
        public required Func<uint,uint> SelectedPassage {get;init;}
        public required Func<bool> ContextReady {get;init;}
        public required Action Refresh {get;init;}
        public required Action<sbyte> DeferBranch {get;init;}
    }
    public static bool Try(uint from,uint to,Services services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if(!services.Attached())return false;
        sbyte original=services.ReadBranch();
        bool Reciprocal()=>services.SelectedPassage(from)==to&&services.SelectedPassage(to)==from;
        if(Reciprocal())return true;
        for(int attempt=0;attempt<3;attempt++)
        {
            services.CycleBranch();
            if(!Reciprocal())continue;
            if(services.ContextReady())services.Refresh();
            else
            {
                // Supported source defer restores after publication. A named
                // missing host service must also restore the temporary byte
                // before propagating its refusal; it does not become success.
                try {services.DeferBranch(services.ReadBranch());}
                finally {services.WriteBranch(original);}
            }
            return true;
        }
        services.CycleBranch();services.WriteBranch(original);return false;
    }
}
