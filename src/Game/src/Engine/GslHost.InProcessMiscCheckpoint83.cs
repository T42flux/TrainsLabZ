namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record InProcessMiscSaved83(string? SourceSha256,string Context,DirectMiscCamera83 Camera,bool Ready,bool Open,bool Unread,
        bool DisableProduct,bool ResourceObserver,string? SelectedProduct,string? HoverVehicle,ulong Generation,ulong EffectSequence,ulong EffectAck,long IconRevision,
        SourceMiscToolsEffect83[] Effects,SourceMiscToolsRow83[] Rows,SourceResourceBrowser83? Panel,SourceResourceBrowser83? Tooltip,
        int NextBrowser,SourceMiscToolsUiContext83? Input,bool Waybills,bool HasBell,bool BellOn,int Pantographs,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        WaybillSaved98? WaybillWindow=null);
    private InProcessMiscSaved83 CaptureInProcessMisc83()=>new(directMiscSourceSha83,directMiscContext83,directMiscCamera83,directMiscReady83,directMiscOpen83,
        directMiscUnread83,directMiscDisableProduct83,directMiscResourceObserver83,directMiscSelectedProduct83,directMiscHoverVehicle83,directMiscGeneration83,
        directMiscEffectSequence83,MiscTools83Applied,directMiscIconRevision83,directMiscEffects83.Where(e=>e.Seq>MiscTools83Applied).ToArray(),directMiscRows83.ToArray(),
        directMiscPanel83,directMiscTooltip83,directMiscNextBrowser83,miscTools83Input,directMiscWaybills83,directMiscHasBell83,directMiscBellOn83,directMiscPantographs83,CaptureWaybill98());
    private InProcessMiscSaved83 PrepareInProcessMisc83(InProcessMiscSaved83 saved)
    {
        ValidateWaybill98(saved.WaybillWindow);
        if(saved.SourceSha256!=directMiscSourceSha83||saved.Context.Length!=32||saved.Context.Any(c=>!Uri.IsHexDigit(c))||
            saved.Camera.Device is <1 or >3||saved.EffectAck>saved.EffectSequence||saved.Effects.Length>1024||saved.Rows.Length>1024||
            !saved.Open&&saved.Rows.Length!=0||saved.NextBrowser<1000000||(uint)saved.Pantographs>3)
            throw new InvalidDataException("Invalid actual MiscTools source identity/state checkpoint.");
        // The window acknowledges after drawing a published state. Historical
        // /1 captures can consequently retain an already-applied PREFIX until
        // the next source publication. Validate that exact contiguous journal
        // before projecting its pending suffix; never drop an unacked effect.
        ulong sequence=saved.Effects.Length==0?saved.EffectAck:saved.Effects[0].Seq-1;
        if(saved.Effects.Length>0&&(saved.Effects[0].Seq==0||saved.Effects[0].Seq>saved.EffectAck+1))
            throw new InvalidDataException("Saved MiscTools effect queue omitted an unacknowledged effect.");
        foreach(var effect in saved.Effects)
            if(effect.Seq!=++sequence||effect.Operation is not("blink" or "metric" or "messageWindowVisible" or "junctionOverlayVisible" or "decoupleMode")||
                (effect.Operation=="blink"?effect.Flag is not null||effect.Duration is null or <0:effect.Flag is null||effect.Duration is not null))
                throw new InvalidDataException("Saved MiscTools effect queue is not its actual contiguous owner sequence.");
        if(sequence!=saved.EffectSequence)throw new InvalidDataException("Saved MiscTools effect queue is incomplete.");
        if(saved.SelectedProduct is{}product&&!LoadInProcessProducts83().Rows.Any(p=>p.Kuid==product))throw new InvalidDataException("Saved resource selected product is not in its actual Industry list.");
        foreach(var page in new[]{saved.Panel,saved.Tooltip}.OfType<SourceResourceBrowser83>())
            if(page.Id<=0||page.Id>saved.NextBrowser||page.Version<0||page.Rect.Length!=4||page.Rect[2]<=page.Rect[0]||page.Rect[3]<=page.Rect[1]||
                page.Style!=(page.Role=="panel"?0:2)||page.Links.Any(u=>!page.Html.Contains(u,StringComparison.Ordinal)))
                throw new InvalidDataException("Saved resource page has foreign bounds/style/link state.");
        return saved with{Effects=saved.Effects.Where(e=>e.Seq>saved.EffectAck).ToArray()};
    }
    private void PublishInProcessMisc83(InProcessMiscSaved83 saved)
    {
        directMiscContext83=saved.Context;directMiscCamera83=saved.Camera;directMiscReady83=saved.Ready;directMiscOpen83=saved.Open;directMiscUnread83=saved.Unread;
        directMiscDisableProduct83=saved.DisableProduct;directMiscResourceObserver83=saved.ResourceObserver;directMiscSelectedProduct83=saved.SelectedProduct;directMiscHoverVehicle83=saved.HoverVehicle;
        directMiscGeneration83=saved.Generation;directMiscEffectSequence83=saved.EffectSequence;MiscTools83Applied=saved.EffectAck;directMiscIconRevision83=saved.IconRevision;
        directMiscEffects83=saved.Effects.ToList();directMiscRows83=saved.Rows.ToList();directMiscPanel83=saved.Panel;directMiscTooltip83=saved.Tooltip;
        directMiscNextBrowser83=saved.NextBrowser;miscTools83Input=saved.Input;directMiscWaybills83=saved.Waybills;directMiscHasBell83=saved.HasBell;
        RestoreWaybill98(saved.WaybillWindow);
        directMiscBellOn83=saved.BellOn;directMiscPantographs83=saved.Pantographs;PublishInProcessMiscTools83(saved.IconRevision);
    }
    private void BindInProcessMiscCheckpoint83()
    {
        EnsureInProcessMiscTools83();
        BindCheckpointOwner83<InProcessMiscSaved83,InProcessMiscSaved83>(
            "misc-tools","direct-misc-tools83/1",CaptureInProcessMisc83,PrepareInProcessMisc83,CaptureInProcessMisc83,PublishInProcessMisc83);
    }
}
