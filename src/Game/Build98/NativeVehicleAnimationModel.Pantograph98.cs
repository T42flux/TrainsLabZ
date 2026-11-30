using System.Collections.Concurrent;

namespace TrainzLab.Engine;

/// <summary>Build 98 (user, 28 Nov 2026: "make it universal"). Original electrification is pantographs only: a traincar's
/// `pantograph` KUID (PantographSpec: .pm mesh + anim.kin) is attached at a.pant0 (front, vehicle+0xbc0) and a.pant1
/// (rear, +0xbc4). Train::Update (0x57fb54) pushes Train+0x18c to every car each frame; 0x51fc20 calls
/// SetMeshAnimationState (0x500288) with state&amp;1 on the front and (state&amp;3)&gt;&gt;1 on the rear, per car, with no swap
/// for reversed cars. The port represents each pantograph as a body mesh slot named "pantograph:a.pant0" or
/// "pantograph:a.pant1" (model = the pantograph mesh, animation = its kin, attachment = the car's a.pantN frame);
/// NativeMeshSlotAnimation.SetState is the decoded 0x500288. No stock car has one, so receivers stay absent on every
/// stock car, as in the captured original.</summary>
public sealed partial class NativeVehicleAnimationModel
{
    internal const string PantographSlot98 = "pantograph:a.pant";
    private static readonly ConcurrentDictionary<string, bool> PantographTraincars98 = new(StringComparer.Ordinal);

    internal bool HasPantographs98 => _meshSlots.ContainsKey(PantographSlot98 + "0") || _meshSlots.ContainsKey(PantographSlot98 + "1");

    internal static void MarkPantographTraincar98(string? traincar)
    {
        if (traincar is not null) PantographTraincars98[traincar] = true;
    }

    internal static bool TraincarHasPantographs98(string? traincar) =>
        traincar is not null && PantographTraincars98.ContainsKey(traincar);

    /// <summary>0x51fc20 receiver for one pantograph (0 front, 1 rear): animate to the kin's end (raised) or start
    /// (lowered) at its own rate, continuing from the current frame (0x500288).</summary>
    internal void SetPantograph98(int index, bool raised)
    {
        if (_meshSlots.TryGetValue(PantographSlot98 + index, out var slot)) slot.Holder.SetState(raised);
    }
}
