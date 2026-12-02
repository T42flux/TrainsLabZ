#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

public sealed partial class SurveyorTrackGraph20
{
    private uint? SelectedBridgePeer98(Model model, uint knot, uint current)
    {
        var row = Point(model, knot);
        var occupied = Ports(row).Where(port => port.Handle != uint.MaxValue).ToArray();
        foreach (var port in occupied)
            if (port.Handle != current && _source20?.IsPreferredBridgePeer98(port.Handle) == true)
                return port.Handle;

        byte ownGroup = occupied.Single(port => port.Handle == current).Group;
        int branch = unchecked((sbyte)row[60]);
        uint? last = null;
        foreach (var port in occupied)
        {
            if (port.Handle == current || port.Group == ownGroup) continue;
            last = port.Handle;
            if (branch-- == 0) return last;
        }
        return last;
    }

    private void OrientBridgeChain98(Model model, uint added, Action<NativePortCurveCatalog,byte[]>? captureRebuild)
    {
        var geometry = _source20 ?? throw new InvalidOperationException("Bridge orientation requires live source geometry.");
        AuthoredRouteData? source = null;
        NativePortCurveCatalog? curves = null;

        // 0x60a054 walks the beginning, then the end. Each reversed parent
        // refits before the next parent changes, including along mixed shapes.
        Traverse(true);
        Traverse(false);

        void Traverse(bool alongStart)
        {
            uint current = added;
            var visited = new HashSet<uint> { added };
            while (true)
            {
                var currentRow = Link(model, current);
                uint knot = NativeBytes.U32(currentRow, alongStart ? 28 : 32);
                if (Ports(Point(model,knot)).Count(port => port.Handle != uint.MaxValue) != 2 ||
                    SelectedBridgePeer98(model,knot,current) is not uint peer || !visited.Add(peer))
                    return;

                var row = Link(model,peer);
                // TrackBridge's native constructor 0x609280 sets +0x11d bit
                // 2. The persisted counterpart is the typed rBkt record.
                if (Tag(row) != 0x746b4272) return;
                uint oldStart = NativeBytes.U32(row,28), oldEnd = NativeBytes.U32(row,32);
                if ((alongStart ? oldEnd : oldStart) != knot)
                {
                    if (curves is null)
                        geometry.InspectBridgeCurves98(Encode(model),(data,catalog) =>
                        {
                            source = data;
                            curves = catalog;
                        },snapshotResources:true);

                    NativeBytes.U32(row,28,oldEnd);
                    NativeBytes.U32(row,32,oldStart);
                    var lanes = Children20(row).ToArray();
                    for (int left = 0, right = lanes.Length - 1; left < right; left++, right--)
                    {
                        var a = lanes[left];
                        var b = lanes[right];
                        lanes[left] = (b.End,b.Start,b.Link);
                        lanes[right] = (a.End,a.Start,a.Link);
                    }
                    // The center row of an odd lane count is swapped twice
                    // by the original. Physical lane rows never reverse here.
                    SetChildren20(model,peer,lanes);
                    curves!.ReverseSurveyorBridge98(peer);
                    var owner = source!.Links[peer] with { Start = oldEnd, End = oldStart };
                    RefitCapturedBridge98(model,source,curves,owner,captureRebuild);
                }
                current = peer;
            }
        }
    }

    private void RefitCreatedBridge98(Model model, uint added, Action<NativePortCurveCatalog,byte[]>? captureRebuild)
    {
        var geometry = _source20 ?? throw new InvalidOperationException("Bridge fitting requires live source geometry.");
        geometry.InspectBridgeCurves98(Encode(model),(source,curves) =>
            RefitCapturedBridge98(model,source,curves,source.Links[added],captureRebuild));
    }

    private void RefitCapturedBridge98(Model model, AuthoredRouteData source, NativePortCurveCatalog curves,
        AuthoredRouteLink owner, Action<NativePortCurveCatalog,byte[]>? captureRebuild)
    {
        var installedOffsets = _source20?.LocalBridgeOffsets98(owner.Kuid);
        if (installedOffsets is not null || BridgeGuideGeometry97f11.UsesAuthoredChildren(owner.Kuid))
            RefitBridgeLanes98(model,source,curves,owner, installedOffsets is not null ? installedOffsets :
                BridgeGuideGeometry97f11.ChildOffsets(owner.Kuid,legacyTwoBands:false),
                captureRebuild is null ? null : row => captureRebuild(curves,row));
    }
}
#endif
