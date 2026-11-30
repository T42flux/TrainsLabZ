using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Original QuickDriveBrowser has two independent Interface help IDs. Both
    // placement pages share one ID; closing the main browser uses the other.
    private const string QuickDrivePlacementHelpId111="ShowHelpPopupHowToPlaceATrain";
    private const string QuickDriveReopenHelpId111="ShowHelpPopupOpenQd";
    private enum QuickDriveHelpPage111 {Welcome,Derailment,Placement,Reopen}
    private readonly record struct QuickDriveHelpRequest111(QuickDriveHelpPage111 Page,bool ShowOpenInstruction);
    private readonly Queue<QuickDriveHelpRequest111> _quickDriveHelpQueue111=new();
    private readonly HashSet<string> _quickDriveHiddenHelp111=new(StringComparer.Ordinal);
    private QuickDriveHelpPage111 _quickDriveHelpPage111;
    private bool _quickDriveHelpShowOpen111;
    private bool _quickDriveTipDontShow111,_quickDriveHelpPreferencesLoaded111;
    private string? _quickDriveHelpPreferencePath111;
    private byte[]? _quickDriveHelpPreferenceBytes111;
    private bool _quickDriveHelpPreferenceWritable111=true;
    private DriverAssignment? _quickDriveVehicleDriver111;
    private TrainSim? _quickDriveNestedWorld111;
    private bool _quickDriveConsistListOpen111;
    private float _quickDriveVehicleScroll111;
    private SceneAssets? _quickDriveListNameAssets98;
    private string[]? _quickDriveListNames98;
    private bool QuickDriveNestedOpen111
    {
        get
        {
            if(_quickDriveNestedWorld111 is not null&&!ReferenceEquals(_quickDriveNestedWorld111,_sim))CloseQuickDriveNested111();
            return _quickDriveVehicleDriver111 is not null||_quickDriveConsistListOpen111||_userConsistEditorOpen89;
        }
    }
    private bool QuickDriveEditingPolicyAllows111
    {
        get
        {
            if(_sim?.NativeWorld is null||_sim.NativeWorldRefusal is not null)return false;
            if(!_options.Vm)return true;
            if(_gslHost is not{Available:true}host)return false;
            if(host.IsInProcess83)return TryReadCompiledQuickDriveEditingPolicy104(host,out bool preplanned,out _)&&!preplanned;
            try
            {
                using var doc=JsonDocument.Parse(host.CaptureSessionRuntime());
                var rules=doc.RootElement.GetProperty("ruleStates").EnumerateArray()
                    .Where(row=>row.GetProperty("className").GetString()=="QuickDrive").ToArray();
                return rules.Length==1&&rules[0].GetProperty("fields").TryGetProperty("m_isPrePlannedSession",out var flag)&&
                    (flag.ValueKind==JsonValueKind.False||flag.ValueKind==JsonValueKind.Number&&flag.TryGetDouble(out double value)&&value==0);
            }
            catch(Exception error)when(error is JsonException or InvalidOperationException or KeyNotFoundException){return false;}
        }
    }

    private string QuickDriveHelpId111=>_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen?
        QuickDriveReopenHelpId111:QuickDrivePlacementHelpId111;
    private void LoadQuickDriveHelpPreferences111()
    {
        if(_quickDriveHelpPreferencesLoaded111)return;
        _quickDriveHelpPreferencesLoaded111=true;
        _quickDriveHelpPreferencePath111=PlayerDataLayout98.SettingsFile(_options.StateDir,"source-help-popups111.json");
        try
        {
            if(!File.Exists(_quickDriveHelpPreferencePath111))return;
            byte[] bytes=File.ReadAllBytes(_quickDriveHelpPreferencePath111);
            _quickDriveHelpPreferenceBytes111=bytes;
            if(bytes.Length>4096)throw new InvalidDataException("Help preferences exceed their format limit.");
            using var doc=JsonDocument.Parse(bytes);var root=doc.RootElement;
            if(root.ValueKind!=JsonValueKind.Object||root.EnumerateObject().Count()!=2||
                root.GetProperty("schema").GetString()!="source-help-popups111/1"||
                root.GetProperty("hidden").ValueKind!=JsonValueKind.Array)
                throw new InvalidDataException("Foreign help preference schema.");
            var ids=root.GetProperty("hidden").EnumerateArray().Select(v=>v.GetString()??"").ToArray();
            if(ids.Length>2||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length||
                ids.Any(id=>id is not(QuickDrivePlacementHelpId111 or QuickDriveReopenHelpId111)))
                throw new InvalidDataException("Foreign help preference identity.");
            foreach(string id in ids)_quickDriveHiddenHelp111.Add(id);
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or InvalidOperationException or KeyNotFoundException)
        {_quickDriveHelpPreferenceWritable111=false;Console.WriteLine("QuickDrive help preferences preserved: "+error.Message);}
    }
    private bool SaveQuickDriveHelpPreferences111()
    {
        if(!_quickDriveHelpPreferenceWritable111||_quickDriveHelpPreferencePath111 is not{}path)return false;
        string? temp=null;
        try
        {
            byte[]? disk=File.Exists(path)?File.ReadAllBytes(path):null;
            if((disk is null)!=(_quickDriveHelpPreferenceBytes111 is null)||disk is not null&&!disk.SequenceEqual(_quickDriveHelpPreferenceBytes111!))
                throw new InvalidDataException("Help preferences changed outside their current owner.");
            byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(new{schema="source-help-popups111/1",
                hidden=_quickDriveHiddenHelp111.OrderBy(v=>v,StringComparer.Ordinal).ToArray()});
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);temp=path+".new-"+Guid.NewGuid().ToString("N");
            File.WriteAllBytes(temp,bytes);File.Move(temp,path,true);temp=null;_quickDriveHelpPreferenceBytes111=bytes;
            return true;
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if(error is InvalidDataException)_quickDriveHelpPreferenceWritable111=false;
            Console.WriteLine("QuickDrive help preferences preserved: "+error.Message);
            return false;
        }
        finally{if(temp is not null)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    private void InitializeQuickDriveHelp115()
    {
        // StartupOptions' control-choice Browser is a different original owner.
        if(_compiledControlSelectionCheckpoint83 is not null||_quickDriveTipAutoShown)return;
        // InitMainBrowser consumes first-show even when populated, preplanned,
        // or suppressed. Closing/reopening this rule does not re-arm it.
        _quickDriveTipAutoShown=true;
        // These starts fill the world after the editable-route constructor.
        // Evaluate the empty-world guide after accounting for their starting fleet.
        if (_browserPendingRestore is null &&
            (_shellLoad?.Session?.Id == RosworthFreeDrive922.SessionId ||
             _scene?.Assets is { MapId: NorthbayFreeDrive98.MapId,
                 RouteQuickDrive115: { RouteKuid: NorthbayFreeDrive98.MapKuid } } ||
             _scene?.Assets is { RouteQuickDrive115: not null } assets && HighlandC41FreeDrive98.HasBootstrap(assets)))
            return;
        if(_sim is not{}world||world.Trains.Any(train=>!train.Consumed)||
            world.ActiveCloneManagers.Any(world.IsSplitCloneActive))return;
        // Original FIRSTPAGE selects NEWTRAINPAGE for an editable empty world.
        if(QuickDriveEditingPolicyAllows111)_quickDriveTab=2;
        // NewBrowser's actual constructor starts visible (IElement+0x60=1).
        // Its script help calls precede SetWindowVisible(true), but that does
        // not make it hidden. Initial directions omit the reopen instruction.
        ShowQuickDrivePlacementHelpForVisibility115(false,true);
    }
    private void ObserveQuickDriveDerailment98()
        => ShowQuickDrivePlacementHelp111(true);

    private void ShowQuickDrivePlacementHelp111(bool derailed)
        => ShowQuickDrivePlacementHelpForVisibility115(derailed, _quickDriveOpen && !_quickDriveMinimized);
    private void ShowQuickDrivePlacementHelpForVisibility115(bool derailed,bool browserVisible)
    {
        if(!QuickDriveEditingPolicyAllows111)return;
        QueueQuickDriveHelp111(derailed?QuickDriveHelpPage111.Derailment:QuickDriveHelpPage111.Welcome);
        QueueQuickDriveHelp111(QuickDriveHelpPage111.Placement,!browserVisible);
    }
    private void QueueQuickDriveHelp111(QuickDriveHelpPage111 page,bool showOpen=false)
    {
        LoadQuickDriveHelpPreferences111();
        string id=page==QuickDriveHelpPage111.Reopen?QuickDriveReopenHelpId111:QuickDrivePlacementHelpId111;
        if(_quickDriveHiddenHelp111.Contains(id))return;
        var request=new QuickDriveHelpRequest111(page,showOpen);
        // Native ShowHelpPopup preserves the active page and deduplicates the
        // complete (HTML, Asset, ID) request, including pending requests.
        if(_quickDriveTipOpen&&_quickDriveHelpPage111==page&&_quickDriveHelpShowOpen111==showOpen||
            _quickDriveHelpQueue111.Contains(request))return;
        _quickDriveHelpQueue111.Enqueue(request);
        if(!_quickDriveTipOpen)ShowNextQuickDriveHelp111();
    }
    private void ShowNextQuickDriveHelp111()
    {
        while(_quickDriveHelpQueue111.Count>0)
        {
            var request=_quickDriveHelpQueue111.Dequeue();
            _quickDriveHelpPage111=request.Page;_quickDriveHelpShowOpen111=request.ShowOpenInstruction;
            if(_quickDriveHiddenHelp111.Contains(QuickDriveHelpId111))continue;
            _quickDriveTipDontShow111=false;_quickDriveTipOpen=true;return;
        }
        _quickDriveTipOpen=false;
    }
    private void ClearQuickDriveHelp111(){_quickDriveTipOpen=false;_quickDriveHelpQueue111.Clear();_quickDriveTipDontShow111=false;}
    private void AdvanceQuickDriveHelp111()
    {
        if(_quickDriveTipDontShow111)
        {_quickDriveHiddenHelp111.Add(QuickDriveHelpId111);_quickDriveTipsDismissed=true;SaveQuickDriveHelpPreferences111();}
        _quickDriveTipOpen=false;ShowNextQuickDriveHelp111();
    }
    private void CloseQuickDriveHelp111()=>AdvanceQuickDriveHelp111();
    private void CloseQuickDriveFromUser111()
    {
        CloseQuickDrive();QueueQuickDriveHelp111(QuickDriveHelpPage111.Reopen);
    }
    // The native HTML HelpPopup grows/recenters after measuring its body.
    // This local desktop font-flow adapter retains the measured short pages;
    // it is not a claim of exact native long-page outer chrome/raster parity.
    private float QuickDriveHelpGrowth111
    {
        get
        {
            if(_quickDriveHelpPage111!=QuickDriveHelpPage111.Placement)return 0;
            float top=_quickDriveHelpShowOpen111?300f:118f;
            int lines=0;
            foreach(string paragraph in QuickDriveHelpText111["helppopup-howto-placetrain-directions"].Split("<br>",StringSplitOptions.None))
            {
                if(paragraph.Length==0){lines++;continue;}
                string line="";
                foreach(string word in paragraph.Split(' ',StringSplitOptions.RemoveEmptyEntries))
                {
                    string next=line.Length==0?word:line+" "+word;
                    if(line.Length>0&&_ui!.AndroidTextWidth(next,2.4f)>1404f){lines++;line=word;}
                    else line=next;
                }
                if(line.Length>0)lines++;
            }
            return MathF.Ceiling(MathF.Max(0,top+lines*38.4f-560f));
        }
    }
    private void DrawQuickDriveHelpContent111(float x,float y,float width,float height,float s)
    {
        bool reopen=_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen;
        // Original reopen and Welcome captures share visible content x798
        // at outer703. The Welcome8-line measurement also needs3px downward.
        // These local desktop ink anchors do not claim native HTML point parity.
        float left=x+95*s,top=y+(reopen?122:_quickDriveHelpPage111==QuickDriveHelpPage111.Welcome?121:118)*s,
            bodyWidth=width-210*s,pitch=38.4f*s;
        float Paragraph(string key,float yy,float available)
        {
            foreach(string line in QuickDriveHelpText111[key].Split("<br>",StringSplitOptions.None))
                yy=line.Length==0?yy+pitch:DrawQuickDriveNativeWrapped(left,yy,available,line,ShellInk,s,pitch);
            return yy;
        }
        _ui!.BeginClip(x+80*s,y+90*s,width-160*s,(470+QuickDriveHelpGrowth111)*s);
        try
        {
            switch(_quickDriveHelpPage111)
            {
                case QuickDriveHelpPage111.Reopen:
                    top=Paragraph("helppopup-on-close-main-browser-1",top,bodyWidth)+9.6f*s;
                    top=Paragraph("helppopup-on-close-main-browser-2",top,bodyWidth-510*s);
                    if(Art("hud_qd1184_open111.jpg")is UiImage image)
                        _ui.Image(image,x+1011*s,y+166*s,504*s,156*s,Vector4.One);
                    Paragraph("helppopup-on-close-main-browser-3",y+448*s,bodyWidth);
                    break;
                case QuickDriveHelpPage111.Welcome:
                    top=Paragraph("helppopup-howto-placetrain-welcome",top,bodyWidth)+pitch;
                    top=Paragraph("helppopup-howto-placetrain-notrains",top,bodyWidth)+pitch;
                    Paragraph("helppopup-howto-placetrain-common-1",top,bodyWidth);
                    break;
                case QuickDriveHelpPage111.Derailment:
                    top=Paragraph("helppopup-howto-placetrain-derailed",top,bodyWidth)+pitch;
                    Paragraph("helppopup-howto-placetrain-common-1",top,bodyWidth);
                    break;
                case QuickDriveHelpPage111.Placement:
                    if(_quickDriveHelpShowOpen111)
                    {
                        top=Paragraph("helppopup-howto-placetrain-open-qd",top,bodyWidth-510*s);
                        if(Art("hud_qd1184_open111.jpg")is UiImage image2)
                            _ui.Image(image2,x+width-610*s,y+118*s,504*s,156*s,Vector4.One);
                        top=MathF.Max(top,y+300*s);
                    }
                    Paragraph("helppopup-howto-placetrain-directions",top,bodyWidth);
                    break;
            }
        }
        finally{_ui.EndClip();}
    }
    private void CloseQuickDriveNested111()
    {
        _quickDriveVehicleDriver111=null;_quickDriveConsistListOpen111=false;_userConsistEditorOpen89=false;
        _userConsistNameFocused89=false;_quickDriveNestedWorld111=null;_quickDriveVehicleScroll111=0;
        _quickDriveVehicleRowsWorld98=null;_quickDriveVehicleRows98=[];
    }
    private void ResetQuickDrivePopups111()
    {
        ClearQuickDriveHelp111();CloseQuickDriveNested111();CloseSelectDriverModal();CloseQuickDriveRouteDelete();
        _quickDriveTipAutoShown=false;
        _quickDriveListNameAssets98=null;_quickDriveListNames98=null;
    }

    // Asset checkbox semantics are independent of train selection. Original
    // RemoveDriverAsset snapshots and removes every actor for the same Asset.
    private void ToggleQuickDriveDriverAsset111(DriverAssignment definition)
    {
        if(!QuickDriveRouteEditingAllowed()||_sim is null)return;
        if(_gslHost is not{Available:true}host){PlayerMessage("The source driver runtime is unavailable.");return;}
        var actors=_sim.NativeDrivers.Drivers.Where(d=>d.SourceVmOwned&&d.Kuid==definition.Kuid).ToArray();
        if(actors.Length==0)
        {
            if(!host.CreateDriver(definition.Kuid,out _,out string? createError))PlayerMessage(createError??"The source driver constructor refused.");
            else _sessionDirty=true;
            return;
        }
        foreach(var actor in actors)
        {
            if(actor.VehicleKey is not null&&!host.SetDriverLocation(actor,null,out string? locationError))
            {PlayerMessage(locationError??"The source driver location was refused.");return;}
            if(!host.RemoveDriver(actor,out string? removeError))
            {PlayerMessage(removeError??"The source driver removal was refused.");return;}
            _sessionDirty=true;
        }
    }
    private void OpenQuickDriveVehicle111(DriverAssignment definition)
    {
        if(!QuickDriveRouteEditingAllowed()||_sim is null)return;
        var actor=_sim.NativeDrivers.Drivers.FirstOrDefault(d=>d.SourceVmOwned&&d.Kuid==definition.Kuid);
        if(actor is null)return;
        CloseQuickDriveNested111();_quickDriveNestedWorld111=_sim;_quickDriveVehicleDriver111=actor;
    }
    private sealed record QuickDriveVehicleRow111(NativeQuickDriveRouteTarget Target,TrainVehicle Car,string Group,bool First);
    private TrainSim? _quickDriveVehicleRowsWorld98;
    private (long Update,long WorldFrame,long Membership,int Generation) _quickDriveVehicleRowsStamp98;
    private List<QuickDriveVehicleRow111> _quickDriveVehicleRows98=[];
    private List<QuickDriveVehicleRow111> QuickDriveVehicleRows111()
    {
        if(_sim is not { } sim)return [];
        var stamp=(uiUpdateStamp931,sim.NativeWorld?.CompletedFrames??-1,
            NativeManagerMembers<TrainVehicle>.MutationVersion931,sim.MembershipGeneration);
        if(ReferenceEquals(_quickDriveVehicleRowsWorld98,sim)&&_quickDriveVehicleRowsStamp98==stamp)
            return _quickDriveVehicleRows98;
        var rows=new List<QuickDriveVehicleRow111>();
        foreach(var target in sim.QuickDriveRouteTargets())
        {
            if(!sim.TryQuickDriveRouteMembers(target,out var members))continue;
            string id=target.Manager is Train train?RouteConsistNumber(train).ToString():target.ManagerIdentity.ToString();
            bool first=true;
            foreach(var car in members.Where(car=>car.Spec.OriginalDccDisabledByte==0))
            {rows.Add(new(target,car,"Train "+id+" - "+members[0].Name,first));first=false;}
        }
        _quickDriveVehicleRowsWorld98=sim;_quickDriveVehicleRowsStamp98=stamp;
        return _quickDriveVehicleRows98=rows;
    }
    private void SelectQuickDriveVehicle111(QuickDriveVehicleRow111 row)
    {
        if(_sim is null||_quickDriveVehicleDriver111 is not{}driver||!ReferenceEquals(_quickDriveNestedWorld111,_sim)||
            !_sim.NativeDrivers.Drivers.Any(d=>ReferenceEquals(d,driver))||
            !_sim.TryQuickDriveRouteMembers(row.Target,out var members)||!members.Any(c=>ReferenceEquals(c,row.Car))||
            !QuickDriveRouteEditingAllowed())return;
        if(_gslHost is not{Available:true}host){PlayerMessage("The source driver runtime is unavailable.");return;}
        if(!host.SetDriverLocation(driver,row.Car.SourceKey,out string? error))
        {PlayerMessage(error??"The source driver location was refused.");return;}
        _sessionDirty=true;CloseQuickDriveNested111();
    }
    private string[] QuickDriveConsistListNames111()
    {
        if(_scene?.Assets is not { } assets)return [];
        if(ReferenceEquals(_quickDriveListNameAssets98,assets)&&_quickDriveListNames98 is { } names)return names;
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"catalog","quickdrive_consists.json")));
        var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="original-quickdrive-consists/1")throw new InvalidDataException("Foreign original consist list provider.");
        string name=root.GetProperty("listName").GetString()??"";
        if(name.Length is 0 or >512)throw new InvalidDataException("The installed consist provider has no name.");
        // Keep the authenticated installed provider intact; user authoring has a separate identity/store.
        var loaded=UserConsistListNames89(name);
        _quickDriveListNameAssets98=assets;
        return _quickDriveListNames98=loaded;
    }
    private void OpenQuickDriveConsistList111()
    {if(!QuickDriveRouteEditingAllowed())return;CloseQuickDriveNested111();_quickDriveNestedWorld111=_sim;_quickDriveConsistListOpen111=true;}
    private void SelectQuickDriveConsistList111(string name)
    {
        if(!QuickDriveRouteEditingAllowed()||!QuickDriveConsistListNames111().Contains(name,StringComparer.Ordinal))return;
        EnsureQuickDriveSavedConsists();_userConsistListSelected89=name==UserConsistList89;_quickDriveNewTrainScroll=0;CloseQuickDriveNested111();
    }
    private (float X,float Y,float W,float H,float S) QuickDriveNestedBounds111(float w,float h)
    {
        // Both original helper scripts request a 300x200 style-1 Browser
        // with 36/47/41/45 frame insets. Keep the usual anchor when it fits.
        float metricHeight=RemainingMobileScale87?MobileUiMetricHeight87(h):h;
        return RemainingFloatingBounds87(w,h,(300f+36f+41f)*2.4f,(200f+47f+45f)*2.4f,
            MathF.Max(.2f,metricHeight/1440f),w/3f,h/3f);
    }
    private void LayoutQuickDriveNested111(float w,float h)
    {
        if(!QuickDriveNestedOpen111)return;
        _shellControls.Clear();var(x,y,width,height,s)=QuickDriveNestedBounds111(w,h);
        void Hit(string id,float px,float py,float ww,float hh,Action action)
        {DriverButton(id,"",x+px*s,y+py*s,ww*s,hh*s,action);_shellControls[^1].HitOnly=true;}
        Hit("quick-popup-close",width/s-89,5,60,60,CloseQuickDriveNested111);
        if(_userConsistEditorOpen89){LayoutUserConsistEditor89(w,h);return;}
        if(_quickDriveConsistListOpen111)
        {
            var names=QuickDriveConsistListNames111();
            _quickDriveConsistListScroll88=Math.Clamp(_quickDriveConsistListScroll88,0,QuickDriveNestedMaximum88);
            for(int i=0;i<names.Length;i++){string name=names[i];float row=185+i*48-_quickDriveConsistListScroll88;
                float start=MathF.Max(185,row),end=MathF.Min(height/s-80,row+45);
                if(end>start)Hit("quick-list-select-"+i,110,start,650,end-start,()=>SelectQuickDriveConsistList111(name));}
            Hit("quick-user-consist-create",110,185+names.Length*48,650,45,OpenUserConsistEditor89);
            if(QuickDriveNestedMaximum88>0){
                Hit("quick-popup-scrollup",width/s-100,155,45,45,()=>SetQuickDriveNestedScroll88(QuickDriveNestedScroll88-48));
                Hit("quick-popup-scrolldown",width/s-100,height/s-110,45,45,()=>SetQuickDriveNestedScroll88(QuickDriveNestedScroll88+48));}
            return;
        }
        var rows=QuickDriveVehicleRows111();float total=rows.Sum(r=>r.First?125f:86.4f);
        float view=height/s-265;_quickDriveVehicleScroll111=Math.Clamp(_quickDriveVehicleScroll111,0,MathF.Max(0,total-view));
        float top=195-_quickDriveVehicleScroll111;
        for(int i=0;i<rows.Count;i++)
        {
            var row=rows[i];if(row.First)top+=38.4f;
            float start=MathF.Max(185,top),end=MathF.Min(height/s-80,top+80);
            if(end>start)Hit("quick-vehicle-select-"+i,110,start,650,end-start,()=>SelectQuickDriveVehicle111(row));
            top+=86.4f;
        }
        if(total>view)
        {
            Hit("quick-popup-scrollup",width/s-100,155,45,45,()=>_quickDriveVehicleScroll111=MathF.Max(0,_quickDriveVehicleScroll111-86.4f));
            Hit("quick-popup-scrolldown",width/s-100,height/s-110,45,45,()=>_quickDriveVehicleScroll111=MathF.Min(total-view,_quickDriveVehicleScroll111+86.4f));
        }
    }
    // Actual lyrWindowFrame66fd88 caption extent (6704d0..670528).
    // Its font service returns source-width3x; the existing Android advance
    // is already the resulting native width. Preserve both integer halves.
    private void DrawQuickDriveHelperTitle116(float x,float y,float width,string title,float scale)
    {
        float density=2.4f*scale;
        int frameWidth=(int)MathF.Round(width/density);
        float advance=_ui!.AndroidTextWidth(title,1f);
        int half=(int)MathF.Truncate(advance)/2,center=frameWidth/2;
        SkinSlice("hud_standard-dialog.png",x+(center-25-half)*density,y,
            (50+2*half)*density,21*density,93,154,128,21,10,0,10,0,density);
        _ui.AndroidText(x+(frameWidth-advance)*.5f*density,y+3*density,
            title,Vector4.One,density);
    }
    private void DrawQuickDriveNested111(float w,float h)
    {
        if(!QuickDriveNestedOpen111)return;
        var(x,y,width,height,s)=QuickDriveNestedBounds111(w,h);
        string title=_userConsistEditorOpen89?"User consist":_quickDriveConsistListOpen111?"Select consist list":"Select Vehicle";
        NativeBrowserFrame(x,y,width,height,2.4f*s);
        DrawQuickDriveHelperTitle116(x,y,width,title,s);
        // Style1's source frame already paints the inset panel; these
        // simple HTML tables declare no extra background-style child.
        DrawUiAtlasButton("quick-popup-close",x+width-89*s,y+5*s,60*s,100);
        if(_userConsistEditorOpen89){DrawUserConsistEditor89(w,h);return;}
        QuickDriveNativeText(x+110*s,y+117*s,_quickDriveConsistListOpen111?"Available consist lists:":"Select a consist from the following list: ",ShellInk,s);
        if(_quickDriveConsistListOpen111)
        {
            var names=QuickDriveConsistListNames111();
            _ui!.BeginClip(x+90*s,y+185*s,width-180*s,height-265*s);
            try{for(int i=0;i<names.Length;i++)QuickDriveNativeText(x+110*s,y+(195+i*48-_quickDriveConsistListScroll88)*s,names[i],ShellInk,s);}
            finally{_ui.EndClip();}
            QuickDriveNativeText(x+110*s,y+(195+names.Length*48)*s,"Create user consist...",ShellInk,s);
            DrawQuickDriveNestedScrollbar88();return;
        }
        var rows=QuickDriveVehicleRows111();float top=195-_quickDriveVehicleScroll111;
        _ui.BeginClip(x+90*s,y+185*s,width-180*s,height-265*s);
        try
        {
            if(rows.Count==0)QuickDriveNativeText(x+110*s,y+195*s,"No vehicle",ShellInk,s);
            foreach(var row in rows)
            {
                if(row.First){QuickDriveNativeText(x+110*s,y+top*s,row.Group,ShellInk,s);top+=38.4f;}
                DrawQuickDriveTemplateThumbnail(new(row.Car.Spec.Traincar,true),x+110*s,y+(top+8)*s,76.8f*s,38.4f*s);
                QuickDriveNativeText(x+340*s,y+(top+22)*s,row.Car.Name,ShellInk,s);top+=86.4f;
            }
        }
        finally{_ui.EndClip();}
        DrawQuickDriveNestedScrollbar88();
    }
    private void DrawQuickDriveNestedScrollbar88()
    {
        var knob=ScrollKnobGeometry88("quick-popup",QuickDriveNestedScroll88,QuickDriveNestedMaximum88);
        if(knob.W>0)DriverImage("hud_native_scrollbar.png",knob.X,knob.Y,knob.W,knob.H);
        foreach(string id in new[]{"quick-popup-scrollup","quick-popup-scrolldown"})
            if(_shellControls.FirstOrDefault(c=>c.Id==id)is{}control)
                DrawUiAtlasButton(id,control.X,control.Y,control.W,id.EndsWith("up")?0:25);
    }
}
