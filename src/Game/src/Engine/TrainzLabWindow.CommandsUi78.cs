using OpenTK.Mathematics;
namespace TrainzLab.Engine;
public sealed partial class TrainzLabWindow
{
    private sealed record CommandRow78(string Label,Action? Activate,CommandRow78[]? Children=null,bool Selected=false,string? DisabledReason=null)
    {public bool Separator=>Label.Length==0;}
    private sealed class CommandPanel78(CommandRow78[] rows)
    {
        public CommandRow78[] Rows=rows;
        public float X,Y,W,H,Scroll,MaxScroll;
        public int ParentRow;
        public bool Contains(Vector2 p)=>p.X>=X&&p.X<X+W&&p.Y>=Y&&p.Y<Y+H;
    }
    private readonly List<CommandPanel78> _commandPanels78=[];
    private DriverAssignment? _commandMenuDriver78,_commandMoveDriver78;
    private string? _commandMenuVehicle78,_commandMovePressed78;
    private long _commandMenuGeneration78;
    private bool _commandMenuGesture78,_commandMenuDragging78;
    private Vector2 _commandMenuPress78,_commandMovePress78;
    private CommandPanel78? _commandMenuDragPanel78;
    private float _commandMenuPressScroll78;
    private CommandPanel78? _commandHoverPanel78;
    private int _commandHoverRow78=-1;
    private float _commandHoverAt78;
    private float? _commandMenuClockFixture78;
    private float CommandMenuClock78=>_commandMenuClockFixture78??(float)_shellWall.Elapsed.TotalSeconds;
    private DriverAssignment? _commandDragDriver78;
    private long _commandDragGeneration78;
    private int _commandDragIndex78;
    private string? _commandDragIcon78;
    private Vector2 _commandDragOffset78,_commandDragPoint78;
    private DriverAssignment? _commandMarkerOwner78;
    private readonly Dictionary<int,float> _commandMarkerFlashes78=[];
    private bool _commandMarkerPressed78;
    // Source663970 classifies the48-unit command, the16-unit insertion gap,
    // and the complete terminal64-unit cell. x is relative to the left handle's
    // right edge, including current scroll; y is relative to the bar centre.
    private static (int Kind,int Index) SourceQueueHit78(float x,float y,int count)
    {
        if(y< -24||y>24)return (0,-1);
        int cell=(int)(x-8),index=cell/64,remainder=cell%64;
        if(index==count)return (4,index);
        if(index<0||index>=count)return (0,-1);
        if(remainder<8)return MathF.Abs(y)<=16?(4,index):(0,-1);
        if(remainder<56)return (3,index);
        return MathF.Abs(y)<=16?(4,index+1):(0,-1);
    }
    private (int Kind,int Index) SourceQueuePoint78(Vector2 point)
    {
        if(ActiveUiDriver()is not{}driver||!DriverHudVisible)return (0,-1);
        float w=ShellUiW,h=ShellUiH;
        var bar=DriverAiBounds(w,h);
        if(point.X<_driverOrdersViewportX||point.X>=_driverOrdersViewportX+_driverOrdersViewportW||
           point.Y<bar.Y||point.Y>bar.Y+bar.H)return (0,-1);
        var hit=SourceQueueHit78((point.X-_driverOrdersViewportX+DriverOrderScrollPixels)/DriverDp,
            (point.Y-bar.Y-bar.H/2)/DriverDp,Math.Max(0,driver.Commands.Count-driver.Index));
        return hit.Kind==0?hit:(hit.Kind,hit.Index+driver.Index);
    }
    private void FlashSourceCommandMarker78(int index)
    {
        var driver=ActiveUiDriver();
        if(!ReferenceEquals(driver,_commandMarkerOwner78)){_commandMarkerOwner78=driver;_commandMarkerFlashes78.Clear();}
        _commandMarkerFlashes78[index]=CommandMenuClock78;
    }
    private static float SourceCommandMarkerAlpha78(float clock,float clicked)=>Math.Clamp(1.3f-2*(clock-clicked),0,1);
    private void OpenSourceQueueMarker78(int index)
    {OpenDriverQueueCommandMenu(index);if(_driverCommandMenuOpen)FlashSourceCommandMarker78(index);}
    private void DrawSourceCommandMarkerFeedback78(float viewX,float y,float height,float scale,float scroll)
    {
        var driver=ActiveUiDriver();
        if(!ReferenceEquals(driver,_commandMarkerOwner78)){_commandMarkerOwner78=driver;_commandMarkerFlashes78.Clear();}
        if(driver is null||Art("hud_ai_icons.png")is not{}icons)return;
        foreach(var pair in _commandMarkerFlashes78.ToArray())
        {
            float alpha=SourceCommandMarkerAlpha78(CommandMenuClock78,pair.Value);
            if(alpha<=0){_commandMarkerFlashes78.Remove(pair.Key);continue;}
            // Actual6641b8 white marker crop2,2..18,18. Its timestamp is
            // updated by a marker release or captured drag-over, never hover.
            _ui!.ImageRegion(icons,viewX+(pair.Key-driver.Index)*64*scale-scroll,
                y+height/2-8*scale,16*scale,16*scale,2,2,16,16,new Vector4(1,1,1,alpha));
        }
    }
    private void CancelSourceCommandDrag78()
    {
        if(_commandDragDriver78 is{}driver&&_gslHost is{Available:true}host)
            host.CancelDriverCommandDrag78(driver,_commandDragGeneration78,out _);
        _commandDragDriver78=null;_commandDragIcon78=null;
    }
    private void CancelSourceCommandPointer98()
    {
        CancelSourceCommandDrag78();
        _commandMarkerPressed78=false;_commandMovePressed78=null;
        _commandMenuGesture78=_commandMenuDragging78=false;_commandMenuDragPanel78=null;
        ResetSourceCommandHover78();
    }
    private bool HandleSourceCommandDragPointer78(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(_commandMarkerPressed78)
        {
            _uiPressedControl=null;_shellClickConsumed=true;
            if(!down)
            {
                _commandMarkerPressed78=false;
                var released=SourceQueuePoint78(point);
                if(released.Kind==4)FlashSourceCommandMarker78(released.Index);
            }
            return true;
        }
        if(_commandDragDriver78 is{}dragDriver)
        {
            _commandDragPoint78=point;_uiPressedControl=null;_shellClickConsumed=true;
            if(ActiveUiDriver()?.IdentityKey!=dragDriver.IdentityKey){CancelSourceCommandDrag78();return true;}
            var target=SourceQueuePoint78(point);
            if(down)
            {
                if(target.Kind==4)FlashSourceCommandMarker78(target.Index);
                return true;
            }
            float w=_shellReferenceSize?.X??ClientSize.X,h=_shellReferenceSize?.Y??ClientSize.Y;
            var bar=DriverAiBounds(w,h);
            bool overBar=point.X>=bar.X&&point.X<bar.X+bar.W&&point.Y>=bar.Y&&point.Y<bar.Y+bar.H;
            int? destination=overBar?(target.Kind==4?target.Index:_commandDragIndex78):null;
            string? error=null;
            bool applied=_gslHost is{Available:true}host&&host.DropDriverCommandDrag78(dragDriver,_commandDragGeneration78,destination,out error);
            if(!applied)CancelSourceCommandDrag78();else{_commandDragDriver78=null;_commandDragIcon78=null;_sessionDirty=true;}
            if(!applied)PlayerMessage(error??"The command could not be moved.");
            return true;
        }
        if(DriverOtherUiOwnsInput||_driverRosterOpen||SourceHelpOwnsInput78)return false;
        if(pressed&&down&&hit is{Enabled:true}&&
            (hit.Id=="hud-queue"||hit.Id.StartsWith("hud-queue-marker-",StringComparison.Ordinal)))
        {
            var marker=SourceQueuePoint78(point);
            if(marker.Kind==4){OpenDriverQueueCommandMenu(marker.Index);_commandMarkerPressed78=_driverCommandMenuOpen;}
            _uiPressedControl=null;_shellClickConsumed=true;return true;
        }
        if(!pressed||!down||hit is not{Enabled:true}||!hit.Id.StartsWith("hud-queue-command-",StringComparison.Ordinal)||
           ActiveUiDriver()is not{}driver)return false;
        var selected=SourceQueuePoint78(point);
        if(selected.Kind!=3||selected.Index<driver.Index||selected.Index>=driver.Commands.Count)return false;
        string? startError=null;
        if(_gslHost is not{Available:true}source||!source.StartDriverCommandDrag78(driver,selected.Index,out var generation,out startError))
        {PlayerMessage(startError??"The command could not be picked up.");_shellClickConsumed=true;return true;}
        var command=driver.Commands[selected.Index];
        _commandDragIcon78=command.Icon;
        if(string.IsNullOrWhiteSpace(_commandDragIcon78)&&_commandCatalog.TryGetValue(command.Kuid,out var definition))_commandDragIcon78=definition.Icon;
        float scale=DriverDp,barHeight=DriverAiBounds(_shellReferenceSize?.X??ClientSize.X,_shellReferenceSize?.Y??ClientSize.Y).H;
        float barY=DriverAiBounds(_shellReferenceSize?.X??ClientSize.X,_shellReferenceSize?.Y??ClientSize.Y).Y;
        _commandDragOffset78=point-new Vector2(_driverOrdersViewportX+(16+(selected.Index-driver.Index)*64)*scale-DriverOrderScrollPixels,
            barY+barHeight/2-24*scale);
        _commandDragPoint78=point;_commandDragDriver78=driver;_commandDragGeneration78=generation;_commandDragIndex78=selected.Index;
        _uiPressedControl=null;_shellClickConsumed=true;CancelFreeCameraGesture();_junctionTap.Cancel();return true;
    }
    private void DrawSourceCommandDrag78()
    {
        if(_commandDragDriver78 is null||_commandDragIcon78 is null||Art(_commandDragIcon78)is not{}image)return;
        var topLeft=_commandDragPoint78-_commandDragOffset78;
        _ui!.Image(image,topLeft.X,topLeft.Y,48*DriverDp,48*DriverDp,new Vector4(1,1,1,.5f));
    }
    private void ResetSourceCommandHover78()
    {_commandHoverPanel78=null;_commandHoverRow78=-1;_commandHoverAt78=0;}
    private void TickSourceCommandHover78()
    {
        if(!_driverCommandMenuOpen||_pointerRouter.Cancelled||!_shellFocus||
            _pointerRouter.IsTouch&&!UiPointerDown||_commandMenuGesture78&&_commandMenuDragging78)
        {ResetSourceCommandHover78();return;}
        var panel=_commandPanels78.LastOrDefault(p=>p.Contains(UiPointer));
        if(panel is null||UiPointer.Y<panel.Y+3*DriverDp||UiPointer.Y>=panel.Y+panel.H-3*DriverDp)
        {ResetSourceCommandHover78();return;}
        int depth=_commandPanels78.IndexOf(panel),index=-1;float y=panel.Y+4*DriverDp-panel.Scroll;
        for(int i=0;i<panel.Rows.Length;i++)
        {
            float rh=(panel.Rows[i].Separator?15:30)*DriverDp;
            if(UiPointer.Y>=y&&UiPointer.Y<y+rh){if(!panel.Rows[i].Separator)index=i;break;}
            y+=rh;
        }
        if(!ReferenceEquals(panel,_commandHoverPanel78)||index!=_commandHoverRow78)
        {
            _commandHoverPanel78=panel;_commandHoverRow78=index;_commandHoverAt78=CommandMenuClock78;
            if(_commandPanels78.Count>depth+1&&_commandPanels78[depth+1].ParentRow!=index)
                _commandPanels78.RemoveRange(depth+1,_commandPanels78.Count-depth-1);
            return;
        }
        // Original339124 stores the selected row's entry clock, then opens its
        // child only when that same nonnull selection is strictly older than.5s.
        if(index>=0&&panel.Rows[index].Children is not null&&_commandPanels78.Count==depth+1&&
            CommandMenuClock78>_commandHoverAt78+.5f)ActivateSourceCommandRow78(depth,index);
    }
    private void OpenSourceCommandMenu78(int? index=null)
    {
        if(_shellSettingsOpen||SourceHelpOwnsInput78||DriverConfirmOpen||_driverSaveNameOpen||ActiveUiDriver()is not{}driver)return;
        string? error=null;
        if(_gslHost is not{Available:true}host||!host.OpenDriverMenu78(driver,out var generation,out var items,out var state,out error,index)||state is null)
        {PlayerMessage(error??"The driver menu could not be opened.");return;}
        if(!host.PlayerMenuItems78(driver,out var players,out error))
        {host.CloseDriverMenu78(out _);PlayerMessage(error??"The player list could not be opened.");return;}
        _driverMenuOpen=_driverCameraOpen=_driverFindOpen=_driverToolsOpen=_driverHelpOpen=false;
        CompleteQuickDriveWindow83();
        _quickDriveOpen=false;_driverAuxWindow=null;_driverRosterOpen=false;_driverDccDragging=false;
        _junctionTap.Cancel();CancelFreeCameraGesture();_commandMoveDriver78=null;
        _commandMenuDriver78=driver;_commandMenuGeneration78=generation;
        _commandMenuVehicle78=state.Vehicle??ActiveUiMembers().FirstOrDefault()?.SourceKey;
        var rows=new List<CommandRow78>();
        void Base(string label,string operation)=>rows.Add(new(label,()=>ApplySourceDriverBase78(operation)));
        if(_commandMenuVehicle78 is not null)
        {rows.Add(new("View Details...",()=>{string key=_commandMenuVehicle78!;CloseDriverCommandMenu();OpenSourceVehicleDetails78(key);}));rows.Add(new("",null));}
        if(!state.RunningCommand||!state.RunningQueue)
        {if(state.QueueCount==0&&!state.RunningCommand)Base("Drive","drive");else if(state.QueueCount>0)Base("Continue Schedule","drive");}
        if(state.RunningCommand){Base("Change Direction","reverse");Base("Stop Train","stop");}
        if(state.QueueCount>0){Base("Abandon Schedule","stop-schedule");Base(state.Repeat?"Don't Repeat":"Repeat","toggle-repeat");}
        rows.Add(new("Move to Train...",()=>{var actor=_commandMenuDriver78;CloseDriverCommandMenu();_commandMoveDriver78=actor;}));
        if(state.Vehicle is not null)rows.Add(new("Get off Train",()=>ApplySourceDriverLocation78(null)));
        rows.Add(new("Assign To Player >",null,players.Select(p=>new CommandRow78(p.Label,()=>ApplySourceDriverPlayer78(p.Id),Selected:p.Selected)).ToArray()));
        rows.Add(new("",null));rows.AddRange(items.Select(SourceCommandRow78));
        _commandPanels78.Clear();_commandPanels78.Add(new(rows.ToArray()));
        _driverCommandMenuOpen=true;_driverCommandSubmenu=0;_driverCommandEditIndex=null;
    }
    private CommandRow78 SourceCommandRow78(DriverMenuItem78 row)=>row.Kind switch
    {"separator"=>new("",null),"submenu"=>new(row.Label,null,row.Items.Select(SourceCommandRow78).ToArray()),
        "unsupported"=>new(row.Label,null,DisabledReason:"This command is currently unavailable."),_=>new(row.Label,()=>SelectSourceDriverCommand78(row.Path))};
    private void SelectSourceDriverCommand78(int[] path)
    {
        var driver=_commandMenuDriver78;long generation=_commandMenuGeneration78;string? error=null;
        bool applied=driver is not null&&_gslHost is{Available:true}host&&host.SelectDriverMenu78(driver,generation,path,out error);
        CloseDriverCommandMenu();if(applied)_sessionDirty=true;else PlayerMessage(error??"The command could not be added.");
    }
    private void ApplySourceDriverBase78(string operation)
    {
        var driver=_commandMenuDriver78;string? error=null;
        bool applied=driver is not null&&_gslHost is{Available:true}host&&host.DriverBaseAction78(driver,operation,out error);
        CloseDriverCommandMenu();if(applied)_sessionDirty=true;else PlayerMessage(error??"The driver action could not be applied.");
    }
    private void ApplySourceDriverPlayer78(string player)
    {
        var driver=_commandMenuDriver78;string? error=null;
        bool applied=driver is not null&&_gslHost is{Available:true}host&&host.SetDriverPlayer78(driver,player,out error);
        CloseDriverCommandMenu();if(applied)_sessionDirty=true;else PlayerMessage(error??"The driver assignment could not be changed.");
    }
    private void ApplySourceDriverLocation78(string? vehicle,DriverAssignment? driver=null)
    {
        driver??=_commandMenuDriver78;string? error=null;
        bool applied=driver is not null&&_gslHost is{Available:true}host&&host.SetDriverLocation(driver,vehicle,out error);
        CloseDriverCommandMenu();if(applied){_sessionDirty=true;_driverOrdersScroll=0;}else PlayerMessage(error??"The driver could not move to that location.");
    }
    private static float CommandContentHeight78(CommandRow78[] rows,float d)=>MathF.Max(20,rows.Sum(r=>r.Separator?15:30)+14)*d;
    private void PositionSourceCommandPanels78(float w,float h)
    {
        float d=DriverDp;
        for(int depth=0;depth<_commandPanels78.Count;depth++)
        {
            var panel=_commandPanels78[depth];float full=CommandContentHeight78(panel.Rows,d);
            float naturalWidth=panel.Rows.Select(r=>_ui!.AndroidTextWidth(r.Label,1,0x101u)+(r.Selected?40:0)+26).DefaultIfEmpty(160).Max();
            panel.W=Math.Clamp(naturalWidth,160,250)*d;
            panel.H=MathF.Min(full,MathF.Max(20*d,h-20*d));
            panel.MaxScroll=MathF.Max(0,full-panel.H);panel.Scroll=Math.Clamp(panel.Scroll,0,panel.MaxScroll);
            float preferred=DriverAiPortraitBlock(w,h).Y;
            if(depth==0)panel.X=120*d;
            else
            {
                var parent=_commandPanels78[depth-1];panel.X=parent.X+parent.W-10*d;
                preferred=parent.Y+4*d-parent.Scroll+parent.Rows.Take(panel.ParentRow).Sum(r=>(r.Separator?15:30)*d);
            }
            // Original3470fc translates the complete rectangle in this order.
            // Its final bottom/right translation may move the first edge below
            // the earlier10-unit minimum; it never shrinks the menu height.
            panel.Y=preferred;
            if(panel.X<10*d)panel.X=10*d;
            if(panel.Y<10*d)panel.Y=10*d;
            if(panel.X+panel.W>w-10*d)panel.X=w-10*d-panel.W;
            if(panel.Y+panel.H>h-10*d)panel.Y=h-10*d-panel.H;
        }
    }
    private static string SourceCommandControlId98(int depth,int logical)
        =>depth==0?"cmd-menu-"+logical:"cmd-sub-"+depth+"-"+logical;
    private static (float Y,float H) SourceCommandRowHit98(float row,float rowHeight,float panel,float panelHeight,float density)
    {
        float top=MathF.Max(row,panel+3*density);
        return(top,MathF.Max(0,MathF.Min(row+rowHeight,panel+panelHeight-3*density)-top));
    }
    private void LayoutSourceCommandMenu78(float w,float h)
    {
        if(!_driverCommandMenuOpen||_commandPanels78.Count==0)return;PositionSourceCommandPanels78(w,h);float d=DriverDp;
        for(int depth=0;depth<_commandPanels78.Count;depth++)
        {
            var panel=_commandPanels78[depth];
            string body=depth==0?"cmd-menu-body":"cmd-sub-"+depth+"-body";
            AddControl(new UiControl{Id=body,Text="",X=panel.X,Y=panel.Y,W=panel.W,H=panel.H,HitOnly=true});
            float y=panel.Y+4*d-panel.Scroll;int logical=0;
            for(int i=0;i<panel.Rows.Length;i++)
            {
                var row=panel.Rows[i];float rh=(row.Separator?15:30)*d;int captured=i,level=depth;
                if(!row.Separator)
                {
                    string id=SourceCommandControlId98(depth,logical);
                    var visible=SourceCommandRowHit98(y,rh,panel.Y,panel.H,d);
                    if(visible.H>0)AddControl(new UiControl{Id=id,Text=row.Label,X=panel.X,Y=visible.Y,W=panel.W,H=visible.H,
                        HitOnly=true,Enabled=row.DisabledReason is null,DisabledReason=row.DisabledReason,
                        OnClick=()=>ActivateSourceCommandRow78(level,captured)});
                    logical++;
                }
                y+=rh;
            }
        }
    }
    private void ActivateSourceCommandRow78(int depth,int index)
    {
        if(depth>=_commandPanels78.Count)return;var row=_commandPanels78[depth].Rows[index];
        if(row.Children is{}children)
        {
            if(_commandPanels78.Count>depth+1)_commandPanels78.RemoveRange(depth+1,_commandPanels78.Count-depth-1);
            _commandPanels78.Add(new(children){ParentRow=index});
            _driverCommandSubmenu=depth==0&&row.Label.StartsWith("Couple",StringComparison.Ordinal)?1:depth==0&&row.Label.StartsWith("Decouple",StringComparison.Ordinal)?2:depth+1;
        }
        else row.Activate?.Invoke();
    }
    private void DrawSourceCommandMenu78(float w,float h)
    {
        if(!_driverCommandMenuOpen||_commandPanels78.Count==0)return;PositionSourceCommandPanels78(w,h);float d=DriverDp;
        string? hoveredControl=UiControlAt(UiPointer)?.Id;
        for(int depth=0;depth<_commandPanels78.Count;depth++)
        {
            var panel=_commandPanels78[depth];
            // Source33b3ac uses KUID30501:12021 texture2 (elements), with
            // this caller-specific crop and rigid four-unit borders.
            SkinSlice("hud_elements.png",panel.X,panel.Y,panel.W,panel.H,0,32,128,43,4,4,4,4,d);
            _ui!.BeginClip(panel.X+3*d,panel.Y+3*d,panel.W-6*d,panel.H-6*d);
            float y=panel.Y+4*d-panel.Scroll;int logical=0;
            for(int index=0;index<panel.Rows.Length;index++)
            {
                var row=panel.Rows[index];
                float rh=(row.Separator?15:30)*d;
                if(row.Separator)_ui.Rect(panel.X+3*d,y+7.5f*d,panel.W-6*d,d,new Vector4(0,0,0,.5f));
                else
                {
                    bool hovered=hoveredControl==SourceCommandControlId98(depth,logical++);
                    bool child=depth+1<_commandPanels78.Count&&_commandPanels78[depth+1].ParentRow==index;
                    if(hovered||child)
                    {
                        _ui.Rect(panel.X+3*d,y,panel.W-6*d,rh+d,new Vector4(0,0,0,1));
                        _ui.Rect(panel.X+4*d,y+d,panel.W-8*d,rh-d,new Vector4(.5f,.6f,.7f,.8f));
                    }
                    if(row.Selected)DriverImage("hud_command_menu78_tick.png",panel.X+8*d,y+3*d,24*d,24*d);
                    // Original33a1c8 translates to rowY+15, then its actual
                    // 16px font quad subtracts8. The source font flags are101.
                    _ui.AndroidText(panel.X+(row.Selected?44:12)*d,y+7*d,row.Label,row.DisabledReason is null?Vector4.One:new Vector4(.55f,.6f,.6f,1),d,1,1,0x101u);
                }
                y+=rh;
            }
            _ui.EndClip();
        }
    }
    private bool HandleSourceCommandPointer78(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(_driverCommandMenuOpen)
        {
            if(pressed)
            {
                _commandMenuDragPanel78=_commandPanels78.LastOrDefault(p=>p.Contains(point));_commandMenuGesture78=_commandMenuDragPanel78 is{MaxScroll:>0};_commandMenuDragging78=false;
                _commandMenuPress78=point;_commandMenuPressScroll78=_commandMenuDragPanel78?.Scroll??0;
            }
            if(_commandMenuGesture78&&_commandMenuDragPanel78 is{}panel)
            {
                if(UiMovementExceedsTapSlop98(point,_commandMenuPress78))_commandMenuDragging78=true;
                if(_commandMenuDragging78){panel.Scroll=Math.Clamp(_commandMenuPressScroll78+_commandMenuPress78.Y-point.Y,0,panel.MaxScroll);_uiPressedControl=null;_shellClickConsumed=true;}
                if(!down)_commandMenuGesture78=false;if(_commandMenuDragging78)return true;
            }
            return false;
        }
        if(_commandMoveDriver78 is null||hit is not null)
        {_commandMovePressed78=null;return false;}
        if(pressed){_commandMovePressed78=CommodityVehicleAt78(point);_commandMovePress78=point;if(_commandMovePressed78 is null)return false;CancelFreeCameraGesture();_junctionTap.Cancel();}
        if(_commandMovePressed78 is not{}key)return false;_shellClickConsumed=true;
        if(UiMovementExceedsTapSlop98(point,_commandMovePress78)){_commandMovePressed78=null;return true;}
        if(down)return true;_commandMovePressed78=null;if(CommodityVehicleAt78(point)!=key)return true;
        var actor=_commandMoveDriver78;_commandMoveDriver78=null;IReadOnlyList<TrainVehicle> members=[];
        if(TryPickNativeRouteTarget(point*(_ui?.Scale??1),out var target,out _)&&target is not null&&_sim is not null)_sim.TryQuickDriveRouteMembers(target,out members);
        else if(TryPickDriverTrain(point*(_ui?.Scale??1),out var train)&&train is not null)members=train.Vehicles;
        string? loco=members.FirstOrDefault(v=>v.Spec.OriginalDccDisabledByte==0)?.SourceKey;
        if(loco is null){PlayerMessage("This consist has no locomotive for the driver.");return true;}
        ApplySourceDriverLocation78(loco,actor);return true;
    }
}
