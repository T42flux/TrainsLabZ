using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _driverRosterOpen;
    private int _driverRosterPage;
    private NativeDriverRosterMotion? _driverRosterMotion;
    private float _driverRosterMotionHeight;
    private int _driverRosterMotionFrame=-1;
    private float _driverRosterOpenTarget;
    private int _driverRosterVisibleRows;
    private int _driverRosterLayoutCapacity98;
    private readonly Dictionary<int,(float PlateY,float PortraitY,float TrainY)> _driverRosterDrawnRows=new();
    private readonly Dictionary<string,(float X,float Y,float W,float H)> _driverRosterDrawnHeaderRects=new();
    private float DriverRosterMotionOffset=>_driverRosterMotion is {} motion?(motion.Position-_driverRosterOpenTarget)*DriverDp:0;
    private double _pauseGlowStarted;
    private double? _pauseGlowFixtureSeconds;

    private Train[] DriverRosterTrains() => _sim?.Trains.Where(t=>
        !t.Consumed && t.Vehicles.Count>0 && t.Driver is not null).ToArray() ?? Array.Empty<Train>();
    private sealed record RouteDriverRosterRow(NativeQuickDriveRouteTarget Target,int Index,DriverAssignment Driver,IReadOnlyList<TrainVehicle> Vehicles);
    private RouteDriverRosterRow[] rosterRows931=[];
    private long uiUpdateStamp931;
    private TrainSim? rosterWorld931;
    private (long Frame,long WorldFrame,long Membership,int Generation) rosterStamp931;
    private RouteDriverRosterRow[] CurrentDriverRosterRows()
    {
        if(_sim is null){rosterWorld931=null;return [];}
        var stamp=(uiUpdateStamp931,_sim.NativeWorld?.CompletedFrames??-1,
            NativeManagerMembers<TrainVehicle>.MutationVersion931,_sim.MembershipGeneration);
        if(ReferenceEquals(rosterWorld931,_sim)&&rosterStamp931==stamp)return rosterRows931;
        var rows=new List<RouteDriverRosterRow>();
        foreach(var target in _sim.QuickDriveRouteTargets())
        {
            var driver=_sim.QuickDriveRouteDriver(target);if(driver is null)continue;
            if(!_sim.TryQuickDriveRouteMembers(target,out var members))continue;
            int index=target.Manager is Train train?train.ConsistIndex:_sim.Trains.Count+
                _sim.ActiveCloneManagers.Where(_sim.IsSplitCloneActive).ToList().IndexOf((NativeManagerClone)target.Manager);
            rows.Add(new(target,index,driver,members));
        }
        rosterWorld931=_sim;rosterStamp931=stamp;return rosterRows931=rows.ToArray();
    }

    private bool CanToggleDriverRoster98() => _driverRosterOpen || CurrentDriverRosterRows().Length != 0;

    private void ToggleDriverRoster()
    {
        // The original delegates when its real roster is empty. The placeholder
        // portrait never creates a driver or takes over QuickDrive assignment.
        if(!CanToggleDriverRoster98())return;
        bool open=!_driverRosterOpen;
        CloseDriverToolbarMenus();
        _quickDriveOpen=_driverFindOpen=false;_driverAuxWindow=null;
        CloseDriverCommandMenu();CancelFreeCameraGesture();
        _driverDccDragging=false;_driverRosterPage=0;_driverRosterOpen=open;
        // Input follows layout. Set the live target before the first opening paint.
        if (open && _driverRosterLayoutCapacity98 > 0)
        {
            int count = Math.Min(_driverRosterLayoutCapacity98, CurrentDriverRosterRows().Length);
            _driverRosterOpenTarget = DriverRosterOpenPosition98(_driverRosterMotionHeight, count);
        }
    }

    private static float DriverRosterOpenPosition98(float height, int count)
        => MathF.Max(0, height - count * 64 - 100);

    // Recovered ai_driver_bg_repeat atlas: the visible plate is x3..74,y4..57
    // inside its128x64 transparent canvas. Do not stretch that canvas into a
    // portrait block. The original expanded selector uses one such row/driver.
    private (float X,float Y,float S,int Capacity) DriverRosterBounds(float w,float h)
    {
        float s=DriverDp;
        var block=DriverAiPortraitBlock(w,h);
        // Reference IMG_20261022_180115: two 60-unit rows, with the
        // 50-unit up/down header above them. Keep the bottom portrait separate.
        return (0,block.Y-38*s, s, Math.Min(2,Math.Max(1,(int)((block.Y-92*s)/(60*s)))));
    }

    private static string DriverRosterControlId98(int index,uint managerIdentity,bool split)
        =>split?FormattableString.Invariant($"driver-roster-select-native-{managerIdentity}"):
            FormattableString.Invariant($"driver-roster-select-{index}");

    private void LayoutDriverRoster(float w,float h)
    {
        var (x,bottom,s,capacity)=DriverRosterBounds(w,h);
        _driverRosterLayoutCapacity98 = capacity;
        // Same original logical display-height adapter as the other HUD
        // surfaces. The current two-row layout remains its own measured
        // desktop geometry; only the source motion offset is applied here.
        float height=MathF.Round(h/s),clock=(float)_shellWall.Elapsed.TotalSeconds,closed=height-104;
        if(_driverRosterMotion is null||_driverRosterMotionHeight!=height)
        {_driverRosterMotion=new(closed,0,clock);_driverRosterMotionHeight=height;_driverRosterMotionFrame=(int)_debugTotalFrames;}
        if(DriverOtherUiOwnsInput || !DriverPortraitVisible98)
        {
            _driverRosterOpen=false;_driverRosterMotion=new(closed,0,clock);_driverRosterMotionFrame=(int)_debugTotalFrames;_driverRosterVisibleRows=0;return;
        }
        if (!_driverRosterOpen && _driverRosterMotion.Position == closed)
        {
            _driverRosterVisibleRows = 0;
            return;
        }
        var trains=CurrentDriverRosterRows();
        _driverRosterPage=Math.Clamp(_driverRosterPage,0,Math.Max(0,(trains.Length-1)/capacity));
        int first=_driverRosterPage*capacity,count=Math.Min(capacity,trains.Length-first);
        _driverRosterOpenTarget = DriverRosterOpenPosition98(height, count);
        // Input/update queries only publish the last committed painted pose.
        // The source transition belongs to the painter, below.
        _driverRosterVisibleRows=Math.Clamp((int)((height-_driverRosterMotion.Position-100)/64),0,count);
        if(!_driverRosterOpen||_driverRosterVisibleRows==0)return;
        bottom+=DriverRosterMotionOffset;
        if(trains.Length>capacity)
        {
            float top=bottom-count*60*s-50*s;
            // Original448ebc:24+24 header rectangles followed by a2-unit gap.
            AddControl(new UiControl{Id="driver-roster-up",Text="",X=x,Y=top,W=72*s,H=24*s,HitOnly=true,
                Enabled=_driverRosterPage>0,OnClick=()=>_driverRosterPage--});
            AddControl(new UiControl{Id="driver-roster-down",Text="",X=x,Y=top+24*s,W=72*s,H=24*s,HitOnly=true,
                Enabled=first+count<trains.Length,OnClick=()=>_driverRosterPage++});
        }
        for(int row=0;row<_driverRosterVisibleRows;row++)
        {
            var train=trains[first+row];
            float y=bottom-(count-row)*60*s;
            AddControl(new UiControl {Id=DriverRosterControlId98(train.Index,train.Target.ManagerIdentity,train.Target.Manager is NativeManagerClone),
                Text=train.Driver.Name,
                X=x+3*s,Y=y+10*s,W=65*s,H=58*s,HitOnly=true,
                OnClick=()=>SelectRosterTarget(train.Target)});
        }
    }

    private void SelectRosterTrain(Train train)
    {
        if(_sim is null || train.Consumed || train.Vehicles.Count==0 || train.Driver is null)return;
        int index=_sim.Trains.IndexOf(train);if(index<0)return;
        // Original 0x44a544 selects the driver without collapsing bar+e9.
        SelectActiveTrain(index);_driverOrdersScroll=0;
    }
    private void SelectRosterTarget(NativeQuickDriveRouteTarget target)
    {
        if(_sim is null||!_sim.TryQuickDriveRouteMembers(target,out var members)||_sim.QuickDriveRouteDriver(target) is null)return;
        if(target.Manager is Train train)SelectRosterTrain(train);
        else SelectNativeClone98(target,members,null);
    }

    // Original448ebc reads DriverCommands+6c's first node, then58d808
    // executes that DriverScheduleCommand.GetIcon. Sixteen shipped getters
    // return the parent command asset; Navigate/DriveTo return their Industry.
    // Empty queues draw nothing. Null/invalid GetIcon uses source -3:10213.
    private string? DriverRosterCommandIcon83(DriverAssignment? driver)
    {
        if(driver is null||driver.Index<0||driver.Index>=driver.Commands.Count)return null;
        var command=driver.Commands[driver.Index];
        const string invalid="hud_command_n3_10213.png";
        if(command.Kuid is "-3:10058" or "-3:11058")
        {
            string name=command.Properties.ValueKind==System.Text.Json.JsonValueKind.Object&&
                command.Properties.TryGetProperty("industryName",out var value)?DriverAssignment.Scalar(value):"";
            var industry=_sim?.IndustrySource83?.Industries.FirstOrDefault(i=>i.Name==name)
                ??_sim?.PortalSource83?.Industries.FirstOrDefault(i=>i.Name==name);
            // Industry thumbnails come from the original asset records;
            // PortalTunnel -> BasePortal -> Industry is the source ancestry.
            // hud aliases preload with the other original HUD artwork.
            return industry?.Kuid switch
            {
                "86311:45052"=>"hud_command_industry_86311_45052.png",
                "-19:10165"=>"hud_command_industry_n19_10165.png",
                "-3:10192"=>"hud_command_industry_n3_10192.png",
                _=>invalid,
            };
        }
        if(!_commandCatalog.TryGetValue(command.Kuid,out var definition))return invalid;
        return string.IsNullOrWhiteSpace(command.Icon)?definition.Icon??invalid:command.Icon;
    }

    private Dictionary<string,string>? _driverTrainAssetIcons83;
    // Original448ebc requests the assigned train's first car asset preview.
    // Instance labels may be renamed and original names can end in whitespace;
    // the shipped index joins exact source KUID -> original metadata -> PNG.
    private string? DriverTrainPreviewImage83(TrainVehicle? vehicle)
    {
        if(vehicle is null)return null;
        _driverTrainAssetIcons83??=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(
            File.ReadAllText(Path.Combine(_options.AssetsDir,"ui","hud_train_asset_icons83.json")))??new();
        return _driverTrainAssetIcons83.GetValueOrDefault(vehicle.Spec.Traincar);
    }

    private void DrawDriverRoster(float w,float h)
    {
        _driverRosterDrawnRows.Clear();
        _driverRosterDrawnHeaderRects.Clear();
        // Original448ebc advances inside its actual painter. Desktop updates
        // can run at320Hz while VSync draws at60: layout polling must not add
        // source steps. Reference FBOs are observations of the committed pose.
        // The original ceil updater itself depends on paint cadence; this
        // consumer deliberately does not invent a fixed Android tick rate.
        if(_shellReferenceSize is null&&_driverRosterMotion is {} motion&&
            _driverRosterMotionFrame!=(int)_debugTotalFrames)
        {
            motion.Advance((float)_shellWall.Elapsed.TotalSeconds,_driverRosterOpen?_driverRosterOpenTarget:_driverRosterMotionHeight-104);
            _driverRosterMotionFrame=(int)_debugTotalFrames;
            _shellControls.RemoveAll(c=>c.Id.StartsWith("driver-roster-"));
            LayoutDriverRoster(w,h);
        }
        if(_driverRosterVisibleRows==0 || DriverOtherUiOwnsInput || Art("hud_ai_driver_bg_repeat.png") is not {} plate)return;
        var trains=CurrentDriverRosterRows();var (x,bottom,s,capacity)=DriverRosterBounds(w,h);
        int first=_driverRosterPage*capacity,count=Math.Min(capacity,trains.Length-first);
        bottom+=DriverRosterMotionOffset;
        if(trains.Length>capacity)
            foreach(string id in new[]{"driver-roster-up","driver-roster-down"})
            {
                var c=_shellControls.FirstOrDefault(c=>c.Id==id);
                string state=c is not null&&UiDown(c)?"on":c is not null&&UiHover(c)?"over":"off";
                string direction=id.EndsWith("up")?"up":"down";
                float top=bottom-count*60*s-50*s;
                bool enabled=c?.Enabled??(direction=="up"?_driverRosterPage>0:first+count<trains.Length);
                var rect=(X:x,Y:top+(direction=="up"?0:24*s),W:72*s,H:24*s);
                _driverRosterDrawnHeaderRects[id]=rect;
                DriverImage("hud_ai_scroll"+direction+"_"+state+".png",rect.X,rect.Y,rect.W,rect.H,
                    enabled?Vector4.One:new Vector4(.6f,.6f,.6f,1));
            }
        // Original448ebc paints every repeated plate before the row artwork.
        // Native28c2d4 outputs x=-2..126, full128x64 source UVs.
        for(int row=0;row<Math.Min(count,_driverRosterVisibleRows);row++)
            _ui!.Image(plate,x-2*s,bottom-(count-row)*60*s,128*s,64*s,Vector4.One);
        for(int row=0;row<Math.Min(count,_driverRosterVisibleRows);row++)
        {
            var train=trains[first+row];float y=bottom-(count-row)*60*s;
            _driverRosterDrawnRows[train.Index]=(y,y+10*s,y+36*s);
            // Original0x448ebc draws the driver+cc portrait at logical
            // x3..35,yrow+10..42. The PC/touch adapter admits the full visible
            // row (portrait, adjacent tile and train), not only the old22px hotspot.
            if(train.Driver?.Portrait is string portrait)
                DriverImage(portrait,x+3*s,y+10*s,32*s,32*s);
            // The same genuine driver+fc script flag as the selected plate;
            // the expanded painter uses its separate32px quad at row+2.
            if(train.Driver is {AlertIcon:true}&&Art("hud_ai_driver_alert.png") is {} alert)
                _ui!.Image(alert,x,y+2*s,32*s,32*s,Vector4.One);
            if(DriverRosterCommandIcon83(train.Driver) is string commandImage)
                DriverImage(commandImage,x+35*s,y+8*s,33*s,32*s);
            string? file=DriverTrainPreviewImage83(train.Vehicles.FirstOrDefault());
            if(file is not null && Art(file) is {} icon)
                // Original0x448ebc ->0x708cb0/0x707508 uses the full128x64
                // trainpreview at logical2..66,yrow+36..68. Keeping the
                // transparent atlas padding preserves the train's proportions.
                _ui!.Image(icon,x+2*s,y+36*s,64*s,32*s,Vector4.One);
        }
    }
}
