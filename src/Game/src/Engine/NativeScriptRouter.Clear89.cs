namespace TrainzLab.Engine;

public sealed partial class NativeScriptRouter
{
    /// <summary>Original GameObject90179c -> router8f9708 cancellation.
    /// Interns both names even if no delayed packet matches. Clears ONLY matching
    /// delayed destination/topic packets; never Ready/Pending or another actor.</summary>
    public void ClearMessages89(uint destination,string? major,string? minor)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        ushort majorCode=Names.Intern(major),minorCode=Names.Intern(minor);
        Posted.ClearDelayedMessages89(destination,majorCode,minorCode);
        compiled?.ClearDelayedMessages89(destination,majorCode,minorCode);
    }
}
