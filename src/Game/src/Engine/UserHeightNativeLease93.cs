using System.Security.Cryptography;

namespace TrainzLab.Engine;

// The generic identity handles below are ONLY lifecycle state. Runtime authority
// is minted by the actual height consumer after real plan/file/launch validation.
internal sealed class UserHeightNativeLease93
{
    internal enum Phase {Prepared,Cutover,Adopted,Completed,Cancelled,Aborted}
    internal sealed class Ticket
    {
        internal readonly UserHeightNativeLease93 Owner;
        internal readonly object Context,Snapshot,PreviousWorld,PreviousNative,Candidate;
        internal Phase State;
        internal Ticket(UserHeightNativeLease93 owner,object context,object snapshot,object oldWorld,object oldNative,object candidate)
        {Owner=owner;Context=context;Snapshot=snapshot;PreviousWorld=oldWorld;PreviousNative=oldNative;Candidate=candidate;}
        internal bool CrossedCutover=>State is Phase.Cutover or Phase.Adopted or Phase.Completed or Phase.Aborted;
    }
    private readonly int thread=Environment.CurrentManagedThreadId;
    private object? world,native;
    private bool initiallyBound,restored;
    private Ticket? pending;
    private void Owner(){if(Environment.CurrentManagedThreadId!=thread)throw new InvalidOperationException("Height native lease requires its actual owner thread.");}
    internal void BindFresh(object actualWorld,object actualNative)
    {Owner();if(initiallyBound)throw new InvalidOperationException("Height fresh native receipt is single-use.");ArgumentNullException.ThrowIfNull(actualWorld);ArgumentNullException.ThrowIfNull(actualNative);world=actualWorld;native=actualNative;initiallyBound=true;}
    internal Ticket Prepare(object context,object snapshot,object oldWorld,object oldNative,object candidate)
    {
        Owner();ArgumentNullException.ThrowIfNull(context);ArgumentNullException.ThrowIfNull(snapshot);ArgumentNullException.ThrowIfNull(candidate);
        Require(oldWorld,oldNative);
        if(pending is not null||restored||ReferenceEquals(candidate,oldWorld))throw new InvalidOperationException("No unique fresh-to-restored height transition is available.");
        return pending=new(this,context,snapshot,oldWorld,oldNative,candidate);
    }
    private void Check(Ticket ticket,Phase expected)
    {Owner();if(!ReferenceEquals(ticket.Owner,this)||!ReferenceEquals(ticket,pending)||ticket.State!=expected)throw new InvalidOperationException("Unknown, stale, foreign or spent height restore authority.");}
    internal void Cutover(Ticket ticket,object oldWorld,object oldNative)
    {Check(ticket,Phase.Prepared);if(!ReferenceEquals(world,oldWorld)||!ReferenceEquals(native,oldNative)||!ReferenceEquals(ticket.PreviousWorld,oldWorld)||!ReferenceEquals(ticket.PreviousNative,oldNative))throw new InvalidOperationException("Height native retirement boundary changed.");ticket.State=Phase.Cutover;}
    internal void Adopt(Ticket ticket,object context,object snapshot,object candidate,object replacementNative)
    {
        Check(ticket,Phase.Cutover);ArgumentNullException.ThrowIfNull(replacementNative);
        if(!ReferenceEquals(context,ticket.Context)||!ReferenceEquals(snapshot,ticket.Snapshot)||!ReferenceEquals(candidate,ticket.Candidate)||ReferenceEquals(replacementNative,ticket.PreviousNative))throw new InvalidOperationException("Height restore candidate/checkpoint/launch owner differs from its authority.");
        world=candidate;native=replacementNative;ticket.State=Phase.Adopted;
    }
    internal void Complete(Ticket ticket,object candidate,object replacementNative)
    {Check(ticket,Phase.Adopted);Require(candidate,replacementNative);ticket.State=Phase.Completed;pending=null;restored=true;}
    internal bool Abort(Ticket ticket)
    {
        Owner();if(!ReferenceEquals(ticket.Owner,this)||!ReferenceEquals(ticket,pending)||ticket.State is not(Phase.Prepared or Phase.Cutover or Phase.Adopted))throw new InvalidOperationException("Height restore cleanup has stale or completed authority.");
        bool crossed=ticket.State!=Phase.Prepared;ticket.State=crossed?Phase.Aborted:Phase.Cancelled;pending=null;
        if(crossed){world=null;native=null;restored=true;} // NEVER resurrect a retired base world
        return crossed;
    }
    internal void Require(object actualWorld,object actualNative)
    {Owner();if(!initiallyBound||world is null||native is null||pending?.State==Phase.Cutover||!ReferenceEquals(world,actualWorld)||!ReferenceEquals(native,actualNative))throw new InvalidOperationException("Height native receipt is absent, retired or belongs to another world.");}
    internal static void RequireOrigins(NativeNormalSessionOrigin oldOrigin,NativeNormalSessionOrigin newOrigin)
    {if(oldOrigin!=NativeNormalSessionOrigin.Fresh||newOrigin!=NativeNormalSessionOrigin.Restored)throw new InvalidOperationException("Height rebind requires the legal fresh-base to restored-native origin transition.");}
}

internal static class UserHeightRestoreInput93
{
    internal static void Validate(string path,string? expectedPath,string? expectedSha,UserSessionSaveIdentity93? saved,UserSessionSaveIdentity93? planned,UserSessionSaveIdentity93? opened)
    {
        if(expectedPath is null||expectedSha is null||expectedSha.Length!=64||expectedSha.Any(c=>!Uri.IsHexDigit(c))||!string.Equals(Path.GetFullPath(path),Path.GetFullPath(expectedPath),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Height restore checkpoint does not match the verified cold-load path/hash.");
        if(saved is null||planned is null||opened is null)throw new InvalidDataException("Height restore needs actual saved/planned/opened user identities.");
        UserSessionSaveIdentity93.RequireMatches(saved,planned);UserSessionSaveIdentity93.RequireMatches(saved,opened);
        string full=Path.GetFullPath(path);
        for(var info=new DirectoryInfo(Path.GetDirectoryName(full)!);info is not null;info=info.Parent)
            if(info.Exists&&(info.Attributes&FileAttributes.ReparsePoint)!=0&&!AppLinkPolicy95.OsManaged(info))throw new IOException("Height restore cannot follow linked source directories.");
        if((File.GetAttributes(full)&FileAttributes.ReparsePoint)!=0)throw new IOException("Height restore cannot follow a linked checkpoint.");
        using var locked=new FileStream(full,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(locked.Length>256L*1024*1024||!Convert.ToHexString(SHA256.HashData(locked)).Equals(expectedSha,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Height restore checkpoint changed after cold source validation.");
    }
}
