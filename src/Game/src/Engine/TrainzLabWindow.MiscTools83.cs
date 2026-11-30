namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _dispatchingSourceTools83;
    private int[]? _sourceToolsGroups83;
    private SourceMiscToolsUiContext83 CurrentMiscToolsUiContext83()=>new(_messageWindowVisible,_junctionOverlayVisible,_shellSettings.MetricUnits,_decoupleMode);
    private bool SourceToolsManaged83=>_gslHost?.MiscTools83State is{Managed:true};
    // DriverMode3d56ac -> WorldState442bc8 only publishes when its actual
    // message window is absent. Called once at each real history append;
    // generic UI setters/provider callbacks never re-publish this notification.
    private void NotifySourceDriverHistory83()
    {
        if(!SourceToolsManaged83||_messageWindowVisible)return;
        var world=_sim??throw new InvalidOperationException("Source history has no physical world.");
        var graph=world.SourceTrackGraph??throw new InvalidOperationException("Source history has no canonical WorldState actor.");
        var router=world.SourcePostedRouter??throw new InvalidOperationException("Source history has no shared GSContext router.");
        if(!router.Post(graph.WorldIdentity,0,"Interface-Event","New-Driver-Message"))
            throw new InvalidOperationException("Original driver-history notification was not posted.");
    }

    // Common update hook after the host's accepted reply and before sampling
    // the next frame input. Paint/hover never changes source or settings state.
    private void PrepareSourceMiscTools83()
    {
        ReconcileCabAccessPanel89();
        if(_gslHost is not{}host)return;
        if(host.IsInProcess83)BindDirectMiscCameraWindow83(host);
        if(host.MiscTools83State is{}page)
        {
            foreach(var effect in page.Effects.Where(e=>e.Seq>host.MiscTools83Applied))
            {
                switch(effect.Operation)
                {
                    case "messageWindowVisible":SetDriverMessageWindowVisible(effect.Flag!.Value);break;
                    case "junctionOverlayVisible":_junctionOverlayVisible=effect.Flag!.Value;break;
                    case "metric":
                        _shellSettings.MetricUnits=effect.Flag!.Value;ApplyShellSettings();_shellSettings.Save(_options.StateDir);break;
                    case "decoupleMode":
                        // Existing physical marker/selection owner remains the
                        // desktop admission adapter; its actual result is sent
                        // back in the next context, never assumed successful.
                        SourceToolsDecoupleEffects++;
                        if(CouplingDiag)Console.WriteLine(
                            "coupling-diag: source-tools decoupleMode effect=" +
                            effect.Flag!.Value + " current=" + _decoupleMode);
                        if(_decoupleMode!=effect.Flag!.Value)ToggleDecoupleMode();break;
                    case "blink":_driverMessageBlink.Request(DriverMessageClock,effect.Duration!.Value);break;
                    default:throw new InvalidDataException("Unknown source tools UI effect.");
                }
                host.AcknowledgeMiscTools83(effect.Seq);
            }
            if(page.Managed)_driverToolsOpen=page.Open;
        }
        host.SetMiscTools83UiContext(CurrentMiscToolsUiContext83());
    }
    private void SourceToolsAction83(string action,ulong? generation=null,int? index=null)
    {
        if(_gslHost is not{}host)return;
        host.SetMiscTools83UiContext(CurrentMiscToolsUiContext83());
        if(!host.ActivateMiscTools83(action,generation,index,out string? error))
            PlayerMessage(error??"The original tools menu changed.");
        PrepareSourceMiscTools83();
    }
    private void ToggleSourceTools83()
    {
        if(!SourceToolsManaged83){ToggleDriverToolbarMenu("tools");return;}
        _dispatchingSourceTools83=true;
        try
        {CloseDriverToolbarMenus();_driverRosterOpen=false;CloseDriverCommandMenu();CancelFreeCameraGesture();SourceToolsAction83("click");}
        finally{_dispatchingSourceTools83=false;}
    }
    private void CloseSourceMiscTools83()
    {
        if(!_dispatchingSourceTools83&&_gslHost?.MiscTools83State is{Managed:true,Open:true}page)
            SourceToolsAction83("close",page.Generation);
    }
    private static string SourceToolsIcon83(string? kuid)
    {
        if(kuid is null)return "";
        string[] parts=kuid.Split(':');
        if(parts.Length!=3)throw new InvalidDataException("Invalid source tool icon.");
        return "hud_source_kuid_"+parts[0]+"_"+parts[1]+"_icon.png";
    }
    private bool TryBuildSourceToolbarEntries83()
    {
        if(_gslHost?.MiscTools83State is not{Managed:true,Open:true}page){_sourceToolsGroups83=null;return false;}
        _toolbarEntries.Clear();List<int> groups=[];int group=0,count=0;
        foreach(var row in page.Rows)
        {
            if(row.Kind=="separator"){groups.Add(count);count=0;group++;continue;}
            string icon=SourceToolsIcon83(row.Icon);
            if(icon.Length>0&&Art(icon)is null)throw new InvalidDataException("Original tools icon is absent: "+row.Icon);
            ulong generation=page.Generation;int originalIndex=row.Index;
            bool enabled=true;string? reason=null;
            if(row.Label=="Enable decouple mode")
                ResolveDecoupleEntryGating(out enabled,out reason);
            Action select=()=>SourceToolsAction83("select",generation,originalIndex);
            if(row.Label=="Enable decouple mode")
                select=()=>{
                    SourceToolsDecoupleRequests++;
                    SourceToolsAction83("select",generation,originalIndex);
                    // SourceToolsAction83 synchronously applies the original
                    // SetDecoupleMode effect. A second toggle would undo it.
                    if(CouplingDiag)Console.WriteLine(
                        "coupling-diag: source-tools decouple row selected"+
                        " mode="+DecoupleModeActive);
                };
            _toolbarEntries.Add(new ToolbarEntry(row.Label,icon,group,select,enabled,reason));count++;
        }
        groups.Add(count);_sourceToolsGroups83=groups.ToArray();return true;
    }
}
