using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private IReadOnlyList<QuickDriveSavedConsist>? _quickDriveSavedConsists;
    private IReadOnlyDictionary<string,QuickDriveVehicleTemplate>? _quickDriveVehicleTemplates;
    private TrainzLab.Assets.SceneAssets? _quickDriveTemplateAssets;
    private float _quickDriveNewTrainScroll;
    private QuickDriveSavedConsist? _quickDrivePlacementConsist;
    private NativeQuickDriveRouteDescriptor? _quickDrivePlacementRoute;
    private Train? _quickDriveLastPlacedTrain;
    private IReadOnlyList<TrainVehicle> _quickDriveLastPlacedCars=[];
    private bool _quickDrivePlacementForward=true;
    private TrainSim? _quickDrivePlacementWorld;
    private DriverAssignment? _quickDriveCreatedDriver;
    private TrainSim? _quickDriveCreatedDriverWorld;
    private DriverAssignment? _quickDriveReverseCreatedDriver;
    private int _quickDriveReverseTrainId;
    private bool _quickDriveReopenPending;
    private long _quickDriveOperationsToken;
    private double _quickDriveOperationsDeadline;
    private TrainSim? _quickDriveOperationsWorld;
    private bool _quickDriveReversePending;
    private double _quickDriveReverseDeadline;
    private uint _quickDriveReverseManagerIdentity;
    private NativeTrackCoordinate _quickDriveReverseCoordinate;
    private TrainSim? _quickDriveReverseWorld;
    private bool _quickDrivePlacementOpen,_quickDrivePlacementCatching;
    private string _quickDrivePlacementComment="Click on the track where you want the consist to be placed.";
    internal bool QuickDrivePlacementOpen=>_quickDrivePlacementOpen&&EnsureQuickDrivePlacementWorldOwnership();
    internal bool QuickDrivePlacementCatching=>QuickDrivePlacementOpen&&_quickDrivePlacementCatching;
    internal IReadOnlyList<QuickDriveSavedConsist> QuickDriveNewTrainRows=>BuildQuickDriveNewTrainRows();

    private bool EnsureQuickDrivePlacementWorldOwnership()
    {
        if(_quickDrivePlacementWorld is null||ReferenceEquals(_quickDrivePlacementWorld,_sim))return true;
        // Browser geometry is not a source save of these live object pointers.
        // Loading another world invalidates every retained placement/driver owner.
        _quickDrivePlacementOpen=_quickDrivePlacementCatching=false;
        _quickDrivePlacementConsist=null;_quickDrivePlacementRoute=null;_quickDrivePlacementUser89=null;_quickDriveLastPlacedTrain=null;_quickDriveLastPlacedCars=[];
        _quickDriveCreatedDriver=null;_quickDriveCreatedDriverWorld=null;
        _quickDriveReverseCreatedDriver=null;_quickDriveReversePending=false;_quickDriveReverseWorld=null;
        _quickDriveReopenPending=false;_quickDriveOperationsToken=0;_quickDriveOperationsWorld=null;
        _quickDrivePlacementWorld=null;
        return false;
    }

    private void EnsureQuickDriveSavedConsists()
    {
        var assets=_scene?.Assets??throw new InvalidOperationException("No loaded scene for original consist assets.");
        if (ReferenceEquals(_quickDriveTemplateAssets, assets) && _quickDriveSavedConsists is not null &&
            _quickDriveVehicleTemplates is not null) return;
        using var timing = new LoadTiming("QuickDrive placement catalogue binding");
        var prepared = RosworthPlacementAssets97f11.TryGet(assets);
        var consists = prepared?.Consists ?? QuickDriveConsistCatalog.Load(Path.Combine(assets.AssetsDir,"catalog","quickdrive_consists.json"));
        var models = assets.PreparedVehicles98.Count == 0 && prepared is not null ? prepared.Models :
            QuickDriveVehicleTemplates.Load(assets, Path.Combine(assets.AssetsDir, "catalog", "quickdrive_vehicle_templates.json"));
        _quickDriveSavedConsists = consists; _quickDriveVehicleTemplates = models; _quickDriveTemplateAssets = assets;
        _userConsistStockRows89 = null;
    }

    private IReadOnlyList<QuickDriveSavedConsist> BuildQuickDriveNewTrainRows()
    {
        EnsureQuickDriveSavedConsists();
        if(_userConsistListSelected89)return UserConsistRows89();
        // Original AreConsistAssetsAvailable: every descriptor must resolve to
        // an installed vehicle with a name. Never fill a missing model with a
        // nearby type or copy the active train's live state.
        if(!_quickDriveSavedConsists!.Any(c=>c.SurveyorOrder>=0))
            throw new InvalidDataException("No original Surveyor consist-query membership producer.");
        return _quickDriveSavedConsists!.Where(c=>c.SurveyorOrder>=0&&c.Vehicles.Count>0&&c.Vehicles.All(v=>
            _quickDriveVehicleTemplates!.TryGetValue(v.Kuid,out var model)&&model.Name.Length>0)).OrderBy(c=>c.SurveyorOrder).ToArray();
    }

    private const float QdNewViewTop=135f,QdNewViewBottom=1161f;
    private const float QdNewRowTop=430f,QdNewRowPitch=115.2f,QdNewTextX=502f;
    private float QuickDriveNewTrainMaxScroll(int count)
        =>MathF.Max(0,QdNewRowTop+count*QdNewRowPitch-QdNewViewBottom);

    private void LayoutQuickDriveNewTrain(float x,float y,float scale)
    {
        var rows=BuildQuickDriveNewTrainRows();
        float max=QuickDriveNewTrainMaxScroll(rows.Count);
        _quickDriveNewTrainScroll=Math.Clamp(_quickDriveNewTrainScroll,0,max);
        var (listTop,listHeight)=QuickDriveConsistListHit98(_quickDriveNewTrainScroll);
        if(listHeight>0)
        {
            DriverButton("quick-consist-list-name","",x+442.5f*scale,y+listTop*scale,760*scale,listHeight*scale,OpenQuickDriveConsistList111);
            _shellControls[^1].HitOnly=true;
        }
        for(int i=0;i<rows.Count;i++)
        {
            var row=rows[i];float top=QdNewRowTop+i*QdNewRowPitch-_quickDriveNewTrainScroll;
            float visibleTop=MathF.Max(QdNewViewTop,top-8),bottom=MathF.Min(QdNewViewBottom,top+QdNewRowPitch-8);
            if(bottom<=visibleTop)continue;
            DriverButton("quick-newtrain-"+i,"",x+500*scale,y+visibleTop*scale,720*scale,(bottom-visibleTop)*scale,
                ()=>BeginQuickDriveRow89(row));
            _shellControls[^1].HitOnly=true;
        }
        DriverButton("quick-newtrain-scrollup","",x+QdDrvScrollX*scale,y+QdScrollTop*scale,
            QdDrvScrollW*scale,QdDrvScrollW*scale,()=>_quickDriveNewTrainScroll=MathF.Max(0,_quickDriveNewTrainScroll-96),"hud_toolbar_hit.png");
        DriverButton("quick-newtrain-scrolldown","",x+QdDrvScrollX*scale,y+(QdScrollBottom-QdDrvScrollW)*scale,
            QdDrvScrollW*scale,QdDrvScrollW*scale,()=>_quickDriveNewTrainScroll=MathF.Min(max,_quickDriveNewTrainScroll+96),"hud_toolbar_hit.png");
    }

    private static (float Top,float Height) QuickDriveConsistListHit98(float scroll)
    {
        float y=160f-scroll;
        float top=MathF.Max(QdNewViewTop,y);
        return (top,MathF.Max(0,MathF.Min(QdNewViewBottom,y+52f)-top));
    }

    private void DrawQuickDriveNewTrain(float x,float y,float scale)
    {
        var rows=BuildQuickDriveNewTrainRows();var ui=_ui!;
        float scroll=_quickDriveNewTrainScroll;
        ui.BeginClip(x+QdPageWellRect.X*scale,y+QdNewViewTop*scale,QdPageWellRect.W*scale,(QdNewViewBottom-QdNewViewTop)*scale);
        void Text(float px,float py,string text)=>QuickDriveNativeText(x+px*scale,y+(py-scroll)*scale,text,ShellInk,scale);
        Text(442.5f,135,"Add a new train from the consist list :");
        Text(442.5f,174,_userConsistListSelected89?UserConsistList89:"SurveyorList");
        Text(442.5f,213,"Consist lists can be edited using the global");
        Text(442.5f,251.4f,"consist list editor available under trainz");
        Text(442.5f,289.8f,"settings : Main menu - Options - Global");
        Text(442.5f,328.2f,"Consist List.");
        Text(442.5f,366.6f,"Pick a consist from the list below.");
        for(int i=0;i<rows.Count;i++)
        {
            float top=QdNewRowTop+i*QdNewRowPitch-scroll;
            if(top+QdNewRowPitch<QdNewViewTop||top>QdNewViewBottom)continue;
            if(_shellControls.FirstOrDefault(c=>c.Id=="quick-newtrain-"+i)is{} control)DrawUiRowState(control);
            QuickDriveNativeText(x+QdNewTextX*scale,y+top*scale,rows[i].Name,ShellInk,scale);
            for(int j=0;j<Math.Min(4,rows[i].Vehicles.Count);j++)
                DrawQuickDriveTemplateThumbnail(rows[i].Vehicles[j],x+(QdNewTextX-4f+j*168f)*scale,
                    y+(top+35.4f)*scale,168*scale,57.6f*scale);
        }
        ui.EndClip();
        DrawQuickDriveScrollbar(x,y,scale,"quick-newtrain",scroll,QuickDriveNewTrainMaxScroll(rows.Count));
    }

    private void DrawQuickDriveTemplateThumbnail(QuickDriveSavedVehicle descriptor,float x,float y,float width,float height)
    {
        if(_quickDriveVehicleTemplates is null||!_quickDriveVehicleTemplates.TryGetValue(descriptor.Kuid,out var model))return;
        string? filename=_driverTrainIcons.FirstOrDefault(p=>string.Equals(p.Key.Trim(),model.Name.Trim(),StringComparison.OrdinalIgnoreCase)).Value;
        if(filename is null||Art(filename)is not UiImage icon)return;
        _ui!.ImageRegion(icon,x,y,width,height,descriptor.Facing?0:icon.Width,0,
            descriptor.Facing?icon.Width:-icon.Width,icon.Height,Vector4.One);
    }

    private void BeginQuickDrivePlacement(QuickDriveSavedConsist consist)
        =>BeginQuickDrivePlacement98(consist);

    private void BeginQuickDrivePlacement98(QuickDriveSavedConsist consist,NativeQuickDriveRouteDescriptor? route=null,
        NativeUserConsistDefinition89? user=null)
    {
        EnsureQuickDrivePlacementWorldOwnership();
        if(_quickDriveReversePending||!QuickDriveRouteEditingAllowed())return;
        EnsureQuickDriveSavedConsists();
        _quickDrivePlacementWorld=_sim;
        CancelQuickDriveTrackPointer88();
        Console.WriteLine($"quickdrive88: selected original consist {consist.Kuid} '{consist.Name}' sha={consist.SourceSha256} vehicles={consist.Vehicles.Count}; current managers={_sim?.NativeWorld?.Managers.Count}");
        _quickDrivePlacementRoute=route;_quickDrivePlacementUser89=user;
        if(!ReferenceEquals(_quickDriveCreatedDriverWorld,_sim))_quickDriveCreatedDriver=null;
        _quickDrivePlacementConsist=consist;
        _quickDrivePlacementOpen=true;
        ArmQuickDrivePlacement98();
        CloseQuickDrive();CloseDriverToolbarMenus();
        SelectDriverCamera("Free roaming view");
    }

    private void ArmQuickDrivePlacement98()
    {
        _quickDriveLastPlacedTrain=null;
        _quickDriveLastPlacedCars=[];
        _quickDrivePlacementForward=true;
        _quickDrivePlacementCatching=true;
        _quickDrivePlacementComment="Click on the track where you want the consist to be placed.";
    }

    private void CloseQuickDrivePlacement()
    {
        if(!EnsureQuickDrivePlacementWorldOwnership())return;
        // Source CloseBrowser posts OperationsComplete+.5. The VM-enabled
        // path reopens only when the retained actual router token is delivered.
        // A pending reverse retains its consist, coordinate and driver identity.
        _quickDriveOperationsToken=0;
        if(_options.Vm)
        {
            if(_gslHost is not {Available:true} host)
                throw new InvalidOperationException("The placement message router is unavailable.");
            _quickDriveOperationsToken=host.PostQuickDriveOperationsComplete();
        }
        else _quickDriveOperationsDeadline=_clock+.5;
        _quickDriveOperationsWorld=_sim;_quickDriveReopenPending=true;
        _quickDrivePlacementOpen=_quickDrivePlacementCatching=false;
        if(!_quickDriveReversePending){_quickDrivePlacementConsist=null;_quickDrivePlacementRoute=null;_quickDrivePlacementUser89=null;}
        _quickDriveLastPlacedTrain=null;_quickDriveLastPlacedCars=[];
    }

    private void RemoveQuickDrivePlacementDriver(DriverAssignment? driver)
    {
        if(driver is null||_sim is null)return;
        // World.RemoveDriverCharacter targets this exact retained instance,
        // including a driver subsequently moved to a different consist.
        if(driver.SourceVmOwned)
        {
            if(_sim.NativeDrivers.Drivers.Any(current=>ReferenceEquals(current,driver)))
            {
                string? error=null;
                if(_gslHost is not {Available:true} host||!host.RemoveDriver(driver,out error))
                    throw new InvalidOperationException(error??"The source placement driver could not be removed.");
            }
            if(ReferenceEquals(_quickDriveCreatedDriver,driver))_quickDriveCreatedDriver=null;
            return;
        }
        foreach(var train in _sim.Trains)
            if(ReferenceEquals(train.Driver,driver))train.Driver=null;
        driver.Running=false;driver.VehicleKey=null;
        if(_driverPool.TryGetValue(driver.IdentityKey,out var pooled)&&ReferenceEquals(pooled,driver))
            _driverPool.Remove(driver.IdentityKey);
        if(ReferenceEquals(_quickDriveCreatedDriver,driver))_quickDriveCreatedDriver=null;
    }

    /// <summary>The input owner passes the actual source track-search click.
    /// A screen/world nearest projection is not a substitute for this input.</summary>
    internal bool HandleQuickDrivePlacementTrackClick(NativeTrackCoordinate coordinate)
    {
        if(!QuickDrivePlacementCatching||_quickDrivePlacementConsist is null)return false;
        CreateQuickDriveConsist(coordinate);
        return true;
    }

    private void CreateQuickDriveConsist(NativeTrackCoordinate coordinate)
        => CreateQuickDriveConsist(coordinate, null);

    private void CreateQuickDriveConsist(NativeTrackCoordinate coordinate, NativeRailPoseMap? startupRailPoses)
    {
        if(!EnsureQuickDrivePlacementWorldOwnership())return;
        string stage88="source-template/factory";
        try
        {
            if(_sim is null||_scene is null||_quickDrivePlacementConsist is null)throw new InvalidOperationException("No active native Driver session.");
            var plan=_quickDrivePlacementUser89 is{} user
                ?NativeQuickDrivePlacement.PrepareUser89(_sim,_scene.Assets,user,_quickDriveVehicleTemplates!,coordinate,_quickDrivePlacementForward,startupRailPoses)
                :_quickDrivePlacementRoute is{} route
                ?NativeQuickDrivePlacement.Prepare(_sim,_scene.Assets,route,coordinate,_quickDrivePlacementForward)
                :NativeQuickDrivePlacement.Prepare(_sim,_scene.Assets,_quickDrivePlacementConsist,_quickDriveVehicleTemplates!,coordinate,_quickDrivePlacementForward);
            stage88="native-manager/resource-admission/publication";
            if(!TryAdmitQuickDrivePlacement(plan,out string reason))throw new InvalidOperationException(reason);
            Console.WriteLine($"quickdrive88: admitted manager={plan.Train.NativeIdentity} cars={plan.Train.Vehicles.Count} origin={plan.Origin.SourceSha256}");
            _quickDriveLastPlacedTrain=plan.Train;_quickDriveLastPlacedCars=plan.Train.Vehicles.ToArray();_quickDrivePlacementCatching=false;
            if(!ReferenceEquals(_quickDriveCreatedDriverWorld,_sim))_quickDriveCreatedDriver=null;
            _quickDriveCreatedDriverWorld=_sim;
            // Original m_newDriver changes only when creation assigned one.
            if(plan.Train.Driver is {} createdDriver)_quickDriveCreatedDriver=createdDriver;
            _quickDrivePlacementComment=reason.Length==0?"New consist created successfully.":reason;_sessionDirty=true;
        }
        catch(Exception exception)when(exception is InvalidDataException or InvalidOperationException or TimeoutException)
        {
            Console.WriteLine($"quickdrive88: failed stage={stage88} source={coordinate}: {exception}");
            _quickDrivePlacementComment="Could not create new consist there. Please try somewhere else.";
            PlayerMessage(exception.Message);
        }
    }

    private void PostCommittedQuickDriveDeletion98(int trainId, DriverAssignment? driver, bool postNotification)
    {
        if(_gslHost is not {Available:true} host)return;
        try
        {
            host.PostQuickDriveDeleted(trainId,driver?.Kuid,_gslState,postNotification:postNotification,
                createdDriverIdentityKey:driver?.IdentityKey);
        }
        catch(Exception error)when(error is InvalidDataException or InvalidOperationException)
        {PlayerMessage(error.Message);}
    }

    private void DeleteQuickDriveLastConsist()
    {
        if(!EnsureQuickDrivePlacementWorldOwnership()||_sim is null||_quickDriveLastPlacedTrain is null)return;
        int trainId=_sim.Trains.IndexOf(_quickDriveLastPlacedTrain);
        var createdDriver=ReferenceEquals(_quickDriveCreatedDriverWorld,_sim)?_quickDriveCreatedDriver:null;
        if(!_sim.TryDeleteQuickDrivePlacement(_quickDriveLastPlacedCars,_quickDriveLastPlacedTrain,out string reason))
        {PlayerMessage(reason);return;}
        RemoveQuickDrivePlacementDriver(createdDriver);
        ArmQuickDrivePlacement98();
        _sessionDirty=true;
        PostCommittedQuickDriveDeletion98(trainId,createdDriver,postNotification:true);
    }

    private void ReverseQuickDriveLastConsist()
    {
        if(!EnsureQuickDrivePlacementWorldOwnership()||_sim is null||_quickDriveLastPlacedTrain is null)return;
        NativeTrackCoordinate coordinate;
        try{coordinate=_sim.QuickDriveReverseTrackSearch(_quickDriveLastPlacedTrain,_quickDrivePlacementForward);}
        catch(Exception exception)when(exception is InvalidDataException or InvalidOperationException)
        {PlayerMessage(exception.Message);return;}
        if(!_sim.TryDeleteQuickDrivePlacement(_quickDriveLastPlacedCars,_quickDriveLastPlacedTrain,out string reason))
        {PlayerMessage(reason);return;}
        _quickDriveReverseManagerIdentity=_quickDriveLastPlacedTrain.NativeIdentity;
        _quickDriveReverseTrainId=_sim.Trains.IndexOf(_quickDriveLastPlacedTrain);
        _quickDriveReverseCreatedDriver=ReferenceEquals(_quickDriveCreatedDriverWorld,_sim)?_quickDriveCreatedDriver:null;
        _quickDriveLastPlacedTrain=null;_quickDriveLastPlacedCars=[];
        _quickDriveReverseCoordinate=coordinate;_quickDriveReverseWorld=_sim;
        _quickDriveReverseDeadline=_clock+2;_quickDriveReversePending=true;
        _quickDrivePlacementCatching=false;_sessionDirty=true;
    }

    /// <summary>The source reverse thread waits for the actual Deleted
    /// message or its two-second WaitDeletedClock. The input owner pumps this
    /// on its source session clock; no immediate replacement is published.</summary>
    internal void AdvanceQuickDrivePlacementLifecycle()
    {
        if(!EnsureQuickDrivePlacementWorldOwnership())return;
        if(_quickDriveReopenPending)
        {
            if(!ReferenceEquals(_quickDriveOperationsWorld,_sim))_quickDriveReopenPending=false;
            else
            {
                bool delivered=_quickDriveOperationsToken!=0
                    ?_gslHost is {Available:true} completionHost&&completionHost.IsQuickDriveOperationsCompleteDelivered(_quickDriveOperationsToken)
                    :_clock>=_quickDriveOperationsDeadline;
                if(delivered){_quickDriveReopenPending=false;_quickDriveOperationsToken=0;OpenQuickDriveOptions();}
            }
        }
        if(!_quickDriveReversePending)return;
        if(!ReferenceEquals(_quickDriveReverseWorld,_sim))
        {_quickDriveReversePending=false;_quickDriveReverseWorld=null;_quickDriveReverseCreatedDriver=null;return;}
        bool deleted=_sim!.QuickDriveDeletedMessagePosted(_quickDriveReverseManagerIdentity);
        if(!deleted&&_clock<_quickDriveReverseDeadline)return;
        if(!deleted)Console.WriteLine("ConsistDataHandler: no Train/Deleted message received after2.0sec; source WaitDeletedClock path.");
        _quickDriveReversePending=false;_quickDriveReverseWorld=null;
        var removedDriver=_quickDriveReverseCreatedDriver;
        RemoveQuickDrivePlacementDriver(removedDriver);_quickDriveReverseCreatedDriver=null;
        // Reverse does not send ConsistDeleted. It removes its retained driver
        // only after the actual Deleted message or the source timeout.
        PostCommittedQuickDriveDeletion98(_quickDriveReverseTrainId,removedDriver,postNotification:false);
        _quickDrivePlacementForward=!_quickDrivePlacementForward;
        _quickDrivePlacementCatching=true;
        CreateQuickDriveConsist(_quickDriveReverseCoordinate);
        if(!_quickDrivePlacementOpen)_quickDrivePlacementCatching=false;
    }

    // Measured original20-06-24 outer frame. Browser config240x200 is its
    // client area; the native frame's rigid insets are additional dimensions.
    private (float X,float Y,float W,float H,float S) QuickDrivePlacementBounds(float w,float h)
    {
        float scale=MathF.Min(h/1440f,w/3020f);
        if(RemainingMobileScale87)
        {
            scale=MathF.Min(MobileUiMetricHeight87(h)/1440f,MobileUiMetricWidth87(w)/3020f);
            scale=RemainingFixedScale87(w,h,760,698,scale);
            return RemainingFloatingBounds87(w,h,760,698,scale,35*scale,127*scale);
        }
        return(35*scale,127*scale,760*scale,698*scale,scale);
    }

    private void LayoutQuickDrivePlacement(float w,float h)
    {
        if(!EnsureQuickDrivePlacementWorldOwnership()||!_quickDrivePlacementOpen)return;
        var(x,y,_,_,s)=QuickDrivePlacementBounds(w,h);
        void Button(string id,float px,float py,float width,float height,Action action)
        {
            DriverButton(id,"",x+px*s,y+py*s,width*s,height*s,action);
            _shellControls[^1].HitOnly=true;
        }
        Button("quick-placement-close",671,5,60,60,CloseQuickDrivePlacement);
        if(!_quickDrivePlacementCatching&&!_quickDriveReversePending)
        {
            Button("quick-placement-again",280,320,400,50,ArmQuickDrivePlacement98);
            if(_quickDriveLastPlacedTrain is not null)
            {
                Button("quick-placement-delete",280,387,400,50,DeleteQuickDriveLastConsist);
                Button("quick-placement-reverse",280,454,400,50,ReverseQuickDriveLastConsist);
            }
        }
    }

    // The original HTML links use a3px word advance in the native14px
    // font; the SetTrainzText labels use the6px N3vFont space. Original
    // 20-06-24 word starts327/414/530 reproduce without stretching glyphs.
    // The HTML whitespace producer binding remains separately unverified.
    private void DrawQuickDrivePlacementHtmlLink(float inkX,float inkY,string text,float scale)
    {
        float density=2.4f*scale;
        int first=text[0]>=32&&text[0]<127?text[0]-32:'?'-32;
        float cursor=inkX-QdNativeLeftBearings[first]*density;
        foreach(string word in text.Split(' '))
        {
            _ui!.AndroidText(cursor,inkY-2*density+scale,word,Vector4.One,density);
            cursor+=_ui.AndroidTextWidth(word,density)+3*density;
        }
    }

    private void DrawQuickDrivePlacement(float w,float h)
    {
        if(!EnsureQuickDrivePlacementWorldOwnership()||!_quickDrivePlacementOpen||_quickDrivePlacementConsist is null)return;
        var(x,y,width,height,s)=QuickDrivePlacementBounds(w,h);var ui=_ui!;
        NativeBrowserFrame(x,y,width,height,2.4f*s);
        // Original loaded placement Browser keeps background-style0/d64=0.
        // Its laid-out body paints no extra well; retain the frame's glass.
        DrawUiAtlasButton("quick-placement-close",x+671*s,y+5*s,60*s,100);
        DrawQuickDriveNativeWrapped(x+95*s,y+122*s,550*s,_quickDrivePlacementConsist.Name,ShellInk,s,38.4f*s);
        DrawQuickDriveNativeWrapped(x+95*s,y+237*s,550*s,_quickDrivePlacementComment,ShellInk,s,38.4f*s);
        for(int j=0;j<Math.Min(5,_quickDrivePlacementConsist.Vehicles.Count);j++)
            DrawQuickDriveTemplateThumbnail(_quickDrivePlacementConsist.Vehicles[j],x+100*s,y+(320+j*38.4f)*s,115.2f*s,38.4f*s);
        if(!_quickDrivePlacementCatching&&!_quickDriveReversePending)DrawQuickDrivePlacementHtmlLink(x+292*s,y+328*s,"Place consist again",s);
        if(!_quickDrivePlacementCatching&&!_quickDriveReversePending&&_quickDriveLastPlacedTrain is not null)
        {
            DrawQuickDrivePlacementHtmlLink(x+292*s,y+395*s,"Delete last consist",s);
            DrawQuickDrivePlacementHtmlLink(x+292*s,y+462*s,"Reverse last consist",s);
        }
    }
}
