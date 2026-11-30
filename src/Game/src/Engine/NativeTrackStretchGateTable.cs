namespace TrainzLab.Engine;

/// <summary>The decoded TrackStretch +0xabc gate table.
///
/// The gate wrapper 0x51d9a0 calls the TrackStretch slot +0xa0 (native 0x600270), which
/// reads the ChunkyTrackSpec flag bytes. The trackstretch-closure study proved those bytes
/// are the SIGN of the asset's authored config `height` property (spec+0x428): height > 0
/// sets +0xa0 (tunnel -> 1.0), height < 0 sets +0xa1 (bridge -> -1.0), a zero/absent height
/// leaves both clear (0.0). A bridge-backed stretch delegates to the TrackBridge override
/// 0x60a548, which returns the same sign of the bridge spec's height.
///
/// The port already owns the typed definitions: NativeAuthoredRouteBinding builds a
/// NativeBridgePortOwner per link with AssetHeight for rBkt bridges and CompositeHeight for
/// composite children (native +0x428). The gate is therefore one sign test on those owners,
/// keyed by the trk record id - which is exactly the port's source-coordinate Edge/handle.
/// No fixture, default or captured value is used.</summary>
public readonly record struct NativeTrackStretchGate(float Word)
{
    /// <summary>0x51d9a0's wrapper test: float bits &gt; 0 (so -1.0 maps to false).</summary>
    public bool Positive => Word > 0f;
}

public sealed class NativeTrackStretchGateTable
{
    public const int CapturedModeConstant = unchecked((int)0x453F7209);

    private readonly Dictionary<uint,float> gates;
    private NativeTrackStretchGateTable(Dictionary<uint,float> gates) => this.gates=gates;

    public int Count => gates.Count;
    public int PositiveCount => gates.Values.Count(g=>g>0f);
    public int NegativeCount => gates.Values.Count(g=>g<0f);
    public int ZeroCount => gates.Values.Count(g=>g==0f);

    public float Gate(uint handle) => gates.TryGetValue(handle,out var gate)?gate:0f;
    /// <summary>Whether the authored route has a record for the handle (bound +0xabc).</summary>
    public bool HasHandle(uint handle) => gates.ContainsKey(handle);
    public NativeTrackStretchGate GateOf(uint handle) => new(Gate(handle));

    /// <summary>Build the table from the bound authored route: for each trk record, the
    /// sign of the bridge height (rBkt asset height, or the composite parent's height for a
    /// child stretch). Stretches without a typed height are the neutral 0.0 gate.</summary>
    public static NativeTrackStretchGateTable Build(NativeAuthoredRouteBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        var table=new Dictionary<uint,float>();
        foreach(var link in binding.Source.Links.Values)
        {
            var owner=binding.Catalog.BridgeOwnerOf(link.Id);
            float? height=owner?.AssetHeight ?? owner?.CompositeHeight;
            float gate=height is not { } value?0f:value>0f?1f:value<0f?-1f:0f;
            table[link.Id]=gate;
        }
        return new(table);
    }
}
