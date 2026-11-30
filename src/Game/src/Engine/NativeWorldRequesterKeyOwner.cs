namespace TrainzLab.Engine;

/// <summary>World+bc0 requester-key stores and whole140a38/2ec08c admission.
/// The complete original142e30 constructor initializes sequence1 and byte1;
/// these keys are client request tokens, never ScriptObject allocator IDs.
/// Remote state changes/reset transitions belong to their separate owner.</summary>
public sealed class NativeWorldRequesterKeyOwner
{
    public readonly record struct Key(byte Kind,uint Sequence,byte Flag)
    {public bool IsEmpty=>Kind==0&&Sequence==0&&Flag==0;}
    public readonly record struct Context(bool IsLive,byte ExpiredAdmission,bool Ready);
    public sealed class State
    {
        public int Version {get;set;}=1;
        public uint NextSequence {get;set;}=1; // source+1c4
        public byte Enabled {get;set;}=1;      // source+1c8
    }
    private uint sequence=1;
    private byte enabled=1;
    public uint NextSequence=>sequence;
    public byte Enabled=>enabled;

    /// <summary>140a38 copies the actual empty global key if disabled or the
    /// unsigned counter is0. Otherwise188cd4 writes kind13/current/byte,
    /// and the original unsigned ADD advances the counter once.</summary>
    public Key Next()
    {
        if(enabled==0||sequence==0)return default;
        var result=new Key(13,sequence,enabled);
        sequence=unchecked(sequence+1);
        return result;
    }

    /// <summary>2ec16c requires World and its actual script registry;2ec08c
    /// additionally requires this client. A present source reference blocks
    /// only when all three original read-only admission queries are false.</summary>
    public static Key Request(NativeWorldRequesterKeyOwner? owner,bool worldAvailable,
        bool registryAvailable,Context? context)
    {
        if(!worldAvailable||!registryAvailable||owner is null)return default;
        if(context is {} current&&!current.IsLive&&current.ExpiredAdmission==0&&!current.Ready)
            return default;
        return owner.Next();
    }
    public State Capture()=>new(){NextSequence=sequence,Enabled=enabled};
    public static NativeWorldRequesterKeyOwner Restore(State state)
    {
        if(state is null||state.Version!=1||state.Enabled>1)
            throw new InvalidDataException("Unsupported original world requester-key state.");
        return new(){sequence=state.NextSequence,enabled=state.Enabled};
    }
}

public sealed partial class NativeWorldPermission
{
    /// <summary>Optional original client+1c4/+1c8 owner. Historical native
    /// continuations without this producer keep its absent context.</summary>
    public NativeWorldRequesterKeyOwner? RequesterKeys {get;internal set;}
}
