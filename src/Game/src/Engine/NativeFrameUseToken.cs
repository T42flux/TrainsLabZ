namespace TrainzLab.Engine;

/// <summary>The specification frame's use token at +0x38 (an atomic inc/dec pair in the
/// original). SecondPost acquires it, stamps the frame's +0x34 from the global frame counter
/// and releases it. The acquire/release order around the stamp is the study's fixture
/// ordering (the branch list and the fixture disagree on dec-then-stamp versus
/// stamp-between; that discrepancy is kept as Unverified).</summary>
public sealed class NativeFrameUseToken
{
    public int Acquires { get; private set; }
    public int Releases { get; private set; }

    public void Acquire() => Acquires++;
    public void Release() => Releases++;
}
