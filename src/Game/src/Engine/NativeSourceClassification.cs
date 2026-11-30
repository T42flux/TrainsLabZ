namespace TrainzLab.Engine;

/// <summary>The original track-object classification word, decoded from the binary.
///
/// The original scanner (native 0x121794) reads every object's word at +0x18 and tests
/// bit 0x1 ("return this object as a hit") and bit 0x20000. The word is not built once at
/// registration: the object factory (native 0x4a93a4) never writes +0x18. Each bit is a
/// SEPARATE refresh method writing its own bit with a write-through notify call, and each
/// clear preserves the other bits, exactly as these decoded bodies do:
///
/// restriction native 0x4b920c
///   spec speed read at (*(spec+0x14)+0xc)+4; when &gt; 0.0 store it on the object at
///   +0x3a0 and SET 0x2000; otherwise zero +0x3a0 and CLEAR with &amp; 0xffffdfff.
/// seeking native 0x3639b0
///   cached at +0x440/+0x448; when the lookup resolves SET 0x20000; otherwise CLEAR with
///   &amp; 0xfffdffff. Both branches publish through the write-through receiver.
/// consist native 0x4c2504
///   when the member chain at +0x3b8/+0x288 yields a positive count, build the instance
///   array and SET 0x800; a zero chain leaves the word untouched.
///
/// Bits 0x1, 0x8000, 0x40000 and 0x100000 have NO recovered writer. They are carried
/// through unchanged from the incoming word and are never invented here, which is the
/// distinction the handoff draws between a producer and a guess.</summary>
public static class NativeSourceClassification
{
    /// <summary>Scanner returns the object. WRITER NOT RECOVERED - carry through only.</summary>
    public const uint Returned = 0x1;
    /// <summary>Object built its member array (native 0x4c2504).</summary>
    public const uint Consist = 0x800;
    /// <summary>Restriction with a positive control speed at +0x3a0 (native 0x4b920c).</summary>
    public const uint Restriction = 0x2000;
    /// <summary>Bit 0x40000: WRITER NOT RECOVERED - carry through only.</summary>
    public const uint Unrecovered40k = 0x40000;
    /// <summary>Blocked object: WRITER NOT RECOVERED - carry through only.</summary>
    public const uint Unrecovered8000 = 0x8000;
    /// <summary>Resolved target (native 0x3639b0).</summary>
    public const uint Seeking = 0x20000;
    /// <summary>Bit 0x100000: WRITER NOT RECOVERED - carry through only.</summary>
    public const uint Unrecovered100000 = 0x100000;

    /// <summary>Decoded clear masks: each writer clears ONLY its own bit.</summary>
    public const uint ClearRestriction = 0xffffdfff;
    public const uint ClearSeeking = 0xfffdffff;

    /// <summary>The restriction payload store, the original's +0x3a0.</summary>
    public const int RestrictionSpeedOffset = 0x3a0;
    /// <summary>The flipped byte of the placement quad, the original's +0x3f8.</summary>
    public const int FlippedOffset = 0x3f8;

    /// <summary>Apply the consist rule to a word. Mirrors 0x4c2504: the bit is SET when
    /// the member count is positive and never cleared here, because the decoded body
    /// leaves the word untouched for an empty chain.</summary>
    public static uint WithConsist(uint word,bool hasMembers)
        => hasMembers?word|Consist:word;

    /// <summary>Apply the restriction rule. Mirrors 0x4b920c: a positive limit stores the
    /// value and sets the bit; anything else zeroes the store AND clears the bit while
    /// leaving every other bit exactly as it was.</summary>
    public static (uint Word,float Speed) WithRestriction(uint word,float limit)
        => limit>0f?(word|Restriction,limit)
            :((word&ClearRestriction),0f);

    /// <summary>Apply the blocking rule on the CONSUMER side. The scanner setup
    /// (native 0x56d468) records a blocking candidate within 30.0 m whose +0x18 word
    /// carries 0x8000 while the distance exceeds -2.0, and clears nothing itself.
    ///
    /// The producing write does not exist in this engine. An exhaustive scan of every
    /// store to the classification word found exactly three writers - the restriction
    /// (0x4b920c, sets 0x2000), seeking (0x3639b0, sets 0x20000) and consist
    /// (0x4c2504, sets 0x800) refreshes - and nothing anywhere in libtrainz ORs,
    /// clears or shifts bit 0x8000, or stores a word that could contain it. The
    /// signal aspect path that was proposed as the writer does not touch +0x18 at
    /// all: native 0x369bf4 stores the aspect to +0x3e4/+0x450 and then calls the
    /// lamp applier (0x367de4) and the clear (0x3680d4). Bits 0x1, 0x40000 and
    /// 0x100000 share that situation. They are therefore carried through unchanged
    /// from the incoming word: the value has to arrive with the object, not be
    /// computed here. Never set it from Kind, and never bind this rule as a producer
    /// until a source for the bit is found.</summary>
    public static uint WithBlocking(uint word,bool blocking)
        => blocking?word|Unrecovered8000:(word&~Unrecovered8000);

    /// <summary>Apply the seeking rule. Mirrors 0x3639b0: a resolved target sets the bit;
    /// an unresolved one clears it, preserving the rest of the word.</summary>
    public static uint WithSeeking(uint word,bool resolved)
        => resolved?word|Seeking:(word&ClearSeeking);

    /// <summary>Canonical placement distance, decoded from the region insert (native
    /// 0x607ef0): the quad stores edge +0x3ec, parameter +0x3f0, distance +0x3f4 and the
    /// flipped byte +0x3f8, and the original computes display distance as the stored
    /// +0x3f4 when flipped is set and edge-length minus it when not. This is the same
    /// rule the port's registry Position already implements.</summary>
    public static float PlacementDistance(bool flipped,float stored,float edgeLength)
        => flipped?stored:edgeLength-stored;
}
