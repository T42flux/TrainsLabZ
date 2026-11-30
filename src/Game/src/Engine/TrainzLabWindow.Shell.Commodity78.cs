using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildCommodityIndustry78Scenario(bool cold)
    {
        void Step(string name,Action? action=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=action,Done=done,MaxFrames=max});
        void Check(string name,Func<bool> test)=>Step(name,()=>RecordShellCheck(name,test(),
            JsonSerializer.Serialize(new{notice=_driverNotice,vm=_gslHost?.Status,result=_commodityPickerLastResult78})));
        void Click(string id)=>Step("USA commodity actual UI click "+id,()=>ShellSyntheticClick(id));
        const string coal="44179:60013";
        string[] vehicles=[];
        string? framed=null;
        ProductRestrictionResult78? observed=null;
        string metadata=Path.Combine(_options.StateDir??".","commodity78-industry-vehicles.json");
        Step("load actual USA Free Drive for the source industry product list",()=>BeginShellLoad(
            _shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100007")));
        Step("wait actual USA industry VM",done:()=>_shellState==ShellStateKind.Driver&&_gslHost is{Available:true},max:4800);
        Step("pause USA product input",()=>PauseShell("industry commodity input acceptance"));
        if(cold)
        {
            Step("fresh process restores ordinary source product filter save",()=>
            {
                vehicles=JsonSerializer.Deserialize<string[]>(File.ReadAllText(metadata))??throw new InvalidDataException("Missing industry vehicle identities.");
                LoadShellSession();
            });
            Check("fresh ordinary save restores the owned Coal restriction",()=>
                _nativeSession is{Suspended:false,Origin:NativeNormalSessionOrigin.Restored}&&
                _gslHost!.ProductRestriction78("read",vehicles[0],out observed,out _)&&
                observed is{Mode:"restricted"}&&observed.Products.SequenceEqual(new[]{coal}));
        }
        Click("hud-tools");
        Step("open actual USA tools commodity entry",()=>
        {
            if(!ActivateToolbarEntry("Show commodity picker"))throw new InvalidDataException("Original commodity tools row was not laid out.");
        });
        Check("USA source Industry exposes the original Coal name and icon",()=>
            _commodityPickerProducts78.Any(p=>p.Kuid==coal&&p.Name=="Coal"&&p.Icon=="hud_commodity78_product_44179_60013.png"));
        if(!cold)
        {
            Step("resolve real compatible and incompatible physical vehicle owners",()=>
            {
                var world=_sim!.NativeWorld!;
                var cars=world.MovementWorldOrder.Where(c=>_sim!.TryCurrentQuickDriveVehicle(c.SourceKey,out _,out _)).ToArray();
                var compatible=cars.First(c=>c.Dynamics.Products?.Queues.Any(q=>q.ProductKuid==coal)==true);
                var incompatible=cars.First(c=>c.Dynamics.Products?.Queues.All(q=>q.ProductKuid!=coal)==true);
                vehicles=[compatible.SourceKey,incompatible.SourceKey];
            });
        }
        void Frame(int index)=>Step("frame actual USA product receiver "+index,()=>
        {
            var car=_sim!.NativeWorld!.MovementWorldOrder.Single(c=>c.SourceKey==vehicles[index]);
            var consist=_scene!.Consists[car.SourceConsistIndex];
            var part=consist.Parts[consist.VehiclePartStarts[car.SourceVehicleIndex]];
            Vector3 centre=Vector4.TransformRow(new Vector4((part.LocalMin+part.LocalMax)*.5f,1),part.Model).Xyz;
            _driverCameraMode="Commodity industry input render fixture";ExitFreeCamera();
            _camera!.Position=centre+new Vector3(22,10,22);_camera.LookAt(centre);
            _uiFixturePointer=null;_uiFixtureDown=null;
            framed=CommodityVehicleAt78(new(ClientSize.X*.5f/(_ui?.Scale??1),ClientSize.Y*.5f/(_ui?.Scale??1)));
            if(framed!=vehicles[index])throw new InvalidDataException("The drawn product receiver is not the expected actual vehicle: "+framed);
        });
        void Tap()=>Step("apply selected product by the shared drawn-vehicle pointer path",()=>
        {
            Vector2 point=new(ClientSize.X*.5f/(_ui?.Scale??1),ClientSize.Y*.5f/(_ui?.Scale??1));
            HandleUiPointer(point,true,true);HandleUiPointer(point,false,false);
        });
        Click("commodity78-product-"+coal);Frame(0);Tap();
        Check("compatible hopper accepts the original compiled Coal restriction",()=>
            _commodityPickerLastResult78 is{Accepted:true,Mode:"restricted"} result&&result.Vehicle==vehicles[0]&&
            result.Products.SequenceEqual(new[]{coal}));
        Frame(1);Click("commodity78-default");Tap();
        Click("commodity78-product-"+coal);Tap();
        Check("incompatible vehicle rejects Coal without inventing a product queue",()=>
            _commodityPickerLastResult78 is{Accepted:false,Mode:"default"} result&&result.Vehicle==vehicles[1]&&
            _gslHost!.ProductRestriction78("read",vehicles[1],out observed,out _)&&observed is{Mode:"default"});
        if(!cold)
        {
            Step("ordinary USA save keeps original dynamic Industry and vehicle filter owners",()=>
            {
                // The inspection camera above is a transient rendering fixture,
                // never a durable camera owner. Restore an actual public mode
                // before exercising the ordinary save/cold-load contract.
                SelectDriverCamera("Chase view");
                if(!SaveShellSession())throw new InvalidDataException("Ordinary industry product save failed: "+_shellMessage);
                File.WriteAllText(metadata,JsonSerializer.Serialize(vehicles));
            });
            Step("capture original viewport source Coal picker",()=>CaptureUiReference74("commodity78-usa-coal"));
        }
        Click("commodity78-close");
        Check("USA modeless picker closes without retiring the session",()=>!_commodityPickerOpen78&&_gslHost is{Available:true});
    }

    private void BuildCommodity78Scenario(bool cold)
    {
        void Step(string name,Action? action=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=action,Done=done,MaxFrames=max});
        void Check(string name,Func<bool> test)=>Step(name,()=>RecordShellCheck(name,test(),
            JsonSerializer.Serialize(new{notice=_driverNotice,vm=_gslHost?.Status,result=_commodityPickerLastResult78})));
        void Click(string id)=>Step("Commodity actual UI click "+id,()=>ShellSyntheticClick(id));
        string? vehicle=null;ProductRestrictionResult78? observed=null;
        string metadata=Path.Combine(_options.StateDir??".","commodity78-wagon.json");
        Step("load original Outback Free Drive for wagon filter",()=>BeginShellLoad(
            _shellMenu!.Sessions("outback-australia").Single(s=>s.AuthoredProfileId=="447264-100021")));
        Step("wait actual wagon-filter VM",done:()=>_shellState==ShellStateKind.Driver&&_gslHost is{Available:true},max:4800);
        Step("pause actual wagon-filter input",()=>PauseShell("commodity input acceptance"));
        if(cold)
        {
            Step("fresh process restores exact ordinary wagon-filter save",()=>
            {
                vehicle=JsonSerializer.Deserialize<string>(File.ReadAllText(metadata))??throw new InvalidDataException("Missing wagon-filter identity.");
                LoadShellSession();
            });
            Check("fresh ordinary save retains the original compiled Stop filter",()=>
                _nativeSession is{Suspended:false,Origin:NativeNormalSessionOrigin.Restored}&&
                _gslHost!.ProductRestriction78("read",vehicle!,out observed,out _)&&observed is{Mode:"stop"});
        }
        else
        {
            Click("hud-tools");
            Step("open modeless commodity picker from original tools entry",()=>
            {
                // Toolbar controls deliberately carry no text; its source row
                // model owns the visible label and its corresponding hit ID.
                if(!ActivateToolbarEntry("Show commodity picker"))
                    throw new InvalidDataException("Original commodity tools row was not laid out.");
            });
            Check("commodity picker uses its original modeless controls",()=>_commodityPickerOpen78&&
                !DriverUiOwnsInput&&new[]{"commodity78-stop","commodity78-default","commodity78-close"}.All(
                    id=>_shellControls.Any(c=>c.Id==id&&c.Enabled)));
            Step("capture original viewport commodity picker",()=>CaptureUiReference74("commodity78-instructions"));
        }
        void FrameWagon()=>Step("frame the real wagon mesh for a world click",()=>
        {
            if(!_commodityPickerOpen78)ToggleCommodityPicker78();
            var car=vehicle is null?_sim!.Trains.First(t=>!t.Consumed&&t.Vehicles.Count>1).Vehicles[1]:
                _sim!.NativeWorld!.MovementWorldOrder.Single(c=>c.SourceKey==vehicle);
            var consist=_scene!.Consists[car.SourceConsistIndex];var part=consist.Parts[consist.VehiclePartStarts[car.SourceVehicleIndex]];
            Vector3 centre=Vector4.TransformRow(new Vector4((part.LocalMin+part.LocalMax)*.5f,1),part.Model).Xyz;
            _driverCameraMode="Commodity input render fixture";ExitFreeCamera();
            _camera!.Position=centre+new Vector3(22,10,22);_camera.LookAt(centre);
            _uiFixturePointer=null;_uiFixtureDown=null;
            vehicle=CommodityVehicleAt78(new(ClientSize.X*.5f/(_ui?.Scale??1),ClientSize.Y*.5f/(_ui?.Scale??1)))
                ??throw new InvalidDataException("The actual rendered wagon was not pickable.");
        });
        void TapWagon()=>Step("click the drawn wagon through common pointer routing",()=>
        {
            Vector2 point=new(ClientSize.X*.5f/(_ui?.Scale??1),ClientSize.Y*.5f/(_ui?.Scale??1));
            HandleUiPointer(point,true,true);HandleUiPointer(point,false,false);
        });
        if(!cold)
        {
            Click("commodity78-stop");FrameWagon();TapWagon();
            Check("actual wagon click executes original compiled Stop",()=>_commodityPickerLastResult78 is{Mode:"stop"} result&&
                result.Vehicle==vehicle&&_gslHost!.ProductRestriction78("read",vehicle!,out observed,out _)&&observed is{Mode:"stop"});
        }
        else FrameWagon();
        Click("commodity78-default");TapWagon();
        Check("Default clears only the clicked wagon's actual source filter",()=>
            _commodityPickerLastResult78 is{Mode:"default"} result&&result.Vehicle==vehicle&&
            _gslHost!.ProductRestriction78("read",vehicle!,out observed,out _)&&observed is{Mode:"default"});
        if(!cold)
        {
            Click("commodity78-stop");TapWagon();
            Step("save current Stop through the ordinary session owner",()=>
            {
                SelectDriverCamera("Chase view");
                if(!SaveShellSession())throw new InvalidDataException("Ordinary commodity save failed: "+_shellMessage);
                File.WriteAllText(metadata,JsonSerializer.Serialize(vehicle));
            });
            Check("ordinary save retains live Stop without clearing modeless UI",()=>_commodityPickerOpen78&&
                _gslHost!.ProductRestriction78("read",vehicle!,out observed,out _)&&observed is{Mode:"stop"});
        }
        Click("commodity78-close");
        Check("close retires only the picker",()=>!_commodityPickerOpen78&&_sim is not null&&_gslHost is{Available:true});
    }
}
