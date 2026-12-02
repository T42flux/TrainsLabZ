"""Match the older mobile script frame seek in the approved Northbay tank slot."""

owner = "IndustryAnimationClock922.cs"
edit(owner,
     '''    private readonly string kuid,sha;
    private double? lastClock;''',
     '''    private readonly string kuid,sha;
    private readonly bool originalMeshFrameSeek98;
    private double? lastClock;''')
edit(owner,
     '''        this.kuid=kuid;
        if (northbayWaterProcess)''',
     '''        this.kuid=kuid;
        originalMeshFrameSeek98=northbayWaterProcess;
        if (northbayWaterProcess)''')
edit(owner,
     '''            case "frame":a.SetDirectDrivePhase(slot.Resource.FrameCount<=1?0:value/(slot.Resource.FrameCount-1));break;''',
     '''            case "frame":
                var frames=slot.Resource.FrameCount;
                // The original script setter 0x500110 uses count + 1. Frame
                // interpolation still uses count - 1 and seeds the previous
                // frame from the landed frame, before any event selection.
                float phase=originalMeshFrameSeek98 ? value/(frames+1) : frames<=1?0:value/(frames-1);
                a.SetDirectDrivePhase(phase);
                break;''')
