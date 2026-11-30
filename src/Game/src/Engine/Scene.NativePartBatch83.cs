namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private bool nativePartBatch83;
    private readonly Dictionary<(int Consist,int Vehicle),Action> pendingNativeParts83=[];
    /// <summary>Renderer attachment updates, distinct from the source actor's
    /// per-physics-step publication. Diagnostic only, never serialized.</summary>
    public long NativePartPublications83 {get;private set;}

    /// <summary>Desktop rendering adapter. A fixed-step catch-up loop has no
    /// intervening render. Keep the source actor state and readback current on
    /// every step, then apply only each car's final GPU attachment transforms.
    /// Contacts use NativeDrawnVehicleContacts, not these renderer matrices.
    /// Explicit single-step diagnostic/save/cold callers stay immediate.</summary>
    public void BeginNativePartBatch83()
    {
        if(nativePartBatch83||pendingNativeParts83.Count!=0)
            throw new InvalidOperationException("An actor attachment batch is already active.");
        nativePartBatch83=true;
    }
    public void EndNativePartBatch83()
    {
        if(!nativePartBatch83)throw new InvalidOperationException("No actor attachment batch is active.");
        nativePartBatch83=false;
        try
        {
            foreach(var refresh in pendingNativeParts83.Values)refresh();
        }
        finally{pendingNativeParts83.Clear();}
    }
}
