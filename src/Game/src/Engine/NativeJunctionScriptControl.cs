namespace TrainzLab.Engine;

/// <summary>JunctionBase4e4edc direction selection and4e3310/4e3358 record
/// restriction callbacks. Sampling/mesh refresh, native client readiness and
/// the manual-job lifetime are supplied by their actual owners.</summary>
public sealed class NativeJunctionScriptControl
{
    public sealed class Services
    {
        public required IReadOnlyList<uint> Handles {get;init;}
        public required IReadOnlyList<byte> Groups {get;init;}
        public required Func<bool> Attached {get;init;}
        public required Func<sbyte> ReadBranch {get;init;}
        public required Action<sbyte> WriteBranch {get;init;}
        public required Action CycleBranch {get;init;}
        public required Func<bool> ContextReady {get;init;}
        public required Action Refresh {get;init;}
        /// <summary>Source virtual+2c on a non-local context, not a grant or refresh.</summary>
        public required Action<sbyte> DeferBranch {get;init;}
        public required Func<bool> HasManualJob {get;init;}
        public required Action ReconcileManualJob {get;init;}
    }
    private readonly Services services;
    /// <summary>Constructor4e52e8 writes source+64=-128.</summary>
    public sbyte Pending {get;private set;}=sbyte.MinValue;
    /// <summary>Constructor4e52e8 writes source+48=1.</summary>
    public bool Enabled {get;set;}=true;
    public bool AllowManualControl=>!services.HasManualJob();
    public NativeJunctionScriptControl(Services services)
    {
        this.services=services??throw new ArgumentNullException(nameof(services));
        if(services.Handles.Count!=4||services.Groups.Count!=4)
            throw new ArgumentException("Original junction control requires four ordered source ports.");
    }
    public int Direction=>services.Attached()?NativeJunctionPortMapping.CurrentDirection(
        services.Handles,services.Groups,unchecked((byte)services.ReadBranch())):3;
    /// <summary>4e320c: manual-enable and record aggregate are independent of
    /// the source manual-job pointer tested by AllowManualControl.</summary>
    public bool IsLocked(NativeTrackPermitOwner.Record? record)
        =>!Enabled||record is not null&&record.Permissions!=uint.MaxValue;

    public bool SetDirection(int direction)
    {
        if(!services.Attached())return false;
        sbyte original=services.ReadBranch();
        if(Direction==direction)return true;
        for(int attempt=0;attempt<3;attempt++)
        {
            services.CycleBranch();
            if(Direction!=direction)continue;
            if(services.ContextReady())
            {
                services.Refresh();
                if(services.HasManualJob())services.ReconcileManualJob();
            }
            else
            {
                services.DeferBranch(services.ReadBranch());
                services.WriteBranch(original);
            }
            return true;
        }
        // The original attempts one more source cycle before restoring the
        // retained byte when none of the three direction codes matched.
        services.CycleBranch();services.WriteBranch(original);return false;
    }
    /// <summary>4e3310 never overwrites a branch already retained by another
    /// restriction in the same record lifetime.</summary>
    public void Restricted()
    {if(Pending==sbyte.MinValue&&services.Attached())Pending=services.ReadBranch();}
    public void Unrestricted()
    {
        if(services.ContextReady()&&services.Attached()&&Pending!=sbyte.MinValue&&services.ReadBranch()!=Pending)
        {services.WriteBranch(Pending);services.Refresh();}
        Pending=sbyte.MinValue;
    }
    public void RestorePending(sbyte pending)
    {
        if(pending!=sbyte.MinValue&&(pending<0||pending>2))
            throw new InvalidDataException("Saved original junction pending branch is invalid.");
        Pending=pending;
    }
}
