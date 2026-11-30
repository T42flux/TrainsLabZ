using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _commodityPickerOpen78;
    private int _commodityPickerMode78;
    private string? _commodityPickerPressedVehicle78;
    private Vector2 _commodityPickerPress78;
    private ProductRestrictionResult78? _commodityPickerLastResult78;
    private ProductPickerRow78[] _commodityPickerProducts78=[];
    private ProductPickerRow78? _commodityPickerProduct78;

    private void CancelCommodityVehiclePress98()=>_commodityPickerPressedVehicle78=null;
    private void CloseCommodityPicker98()
    {
        _commodityPickerOpen78=false;
        CancelCommodityVehiclePress98();
    }
    private void ToggleCommodityPicker78()
    {
        if(_commodityPickerOpen78){CloseCommodityPicker98();return;}
        if(_gslHost is not{Available:true} host)
        {PlayerMessage("The commodity picker is unavailable in this session.");return;}
        if(!host.ProductPickerRows78(out var products,out string? error))
        {PlayerMessage(error??"The product list could not be opened.");return;}
        _commodityPickerProducts78=products;
        if(_commodityPickerProduct78 is {} selected&&!products.Any(p=>p.Kuid==selected.Kuid))
        {_commodityPickerProduct78=null;_commodityPickerMode78=0;}
        _commodityPickerOpen78=true;
        _commodityPickerPressedVehicle78=null;
    }

    // Original SetWindowRect(100,100,330,206) is a CLIENT LTRB rectangle.
    // Native NewBrowser frame insets36/46/40/35 produce outer64,54,306,187.
    // At density2.4 the measured original ridges are153.6,129.6..888,578.4.
    private (float X,float Y,float W,float H,float Density) CommodityBounds78()
    {float d=DriverDp;int rows=(Math.Min(36,_commodityPickerProducts78.Length+2)+5)/6;return(64*d,54*d,306*d,(151+36*rows)*d,d);}

    private (float X,float Y) CommodityCell78(int index,float density)
        =>((100+32*(index%Math.Min(6,_commodityPickerProducts78.Length+2)))*density,
           (174+36*(index/Math.Min(6,_commodityPickerProducts78.Length+2)))*density);

    private void LayoutCommodityPicker78(float w,float h)
    {
        if(!_commodityPickerOpen78||DriverConfirmOpen||_driverSaveNameOpen||_shellSettingsOpen)return;
        var b=CommodityBounds78();float d=b.Density;
        AddControl(new UiControl{Id="commodity78-body",Text="",X=b.X,Y=b.Y,W=b.W,H=b.H,HitOnly=true});
        for(int i=0;i<_commodityPickerProducts78.Length;i++)
        {
            var product=_commodityPickerProducts78[i];var cell=CommodityCell78(i,d);
            AddControl(new UiControl{Id="commodity78-product-"+product.Kuid,Text=product.Name,
                X=cell.X,Y=cell.Y,W=32*d,H=32*d,HitOnly=true,
                OnClick=()=>{_commodityPickerProduct78=product;_commodityPickerMode78=3;}});
        }
        var stop=CommodityCell78(_commodityPickerProducts78.Length,d);
        var reset=CommodityCell78(_commodityPickerProducts78.Length+1,d);
        AddControl(new UiControl{Id="commodity78-stop",Text="Stop",X=stop.X,Y=stop.Y,W=32*d,H=32*d,
            HitOnly=true,OnClick=()=>{_commodityPickerProduct78=null;_commodityPickerMode78=1;}});
        AddControl(new UiControl{Id="commodity78-default",Text="Default",X=reset.X,Y=reset.Y,W=32*d,H=32*d,
            HitOnly=true,OnClick=()=>{_commodityPickerProduct78=null;_commodityPickerMode78=2;}});
        AddControl(new UiControl{Id="commodity78-close",Text="Close",X=338*d,Y=56*d,W=25*d,H=25*d,
            HitOnly=true,OnClick=CloseCommodityPicker98});
        // The body owns its rectangle but does not make the surrounding world
        // modal. Only a completed click on an actual vehicle applies a filter.
    }

    private void DrawCommodityPicker78(float w,float h)
    {
        if(!_commodityPickerOpen78)return;
        var b=CommodityBounds78();float d=b.Density,s=d/2.4f;
        NativeBrowserFrame(b.X,b.Y,b.W,b.H,d);
        string image=_commodityPickerMode78==3&&_commodityPickerProduct78 is {} selected?selected.Icon:
            _commodityPickerMode78==1?"hud_commodity78_stop.png":"hud_commodity78_default.png";
        DriverImage(image,102*d,108*d,32*d,32*d);
        string text=_commodityPickerMode78 switch{
            1=>"Click a wagon to prevent the loading of any products.",
            2=>"Click a wagon to remove product restrictions from it.",
            3=>"Click a wagon to restrict it's load to "+_commodityPickerProduct78?.Name+".",
            _=>"Select one of the available products."};
        DrawQuickDriveNativeWrapped(139*d,108*d,188*d,text,Vector4.One,s,14*d);
        for(int i=0;i<_commodityPickerProducts78.Length;i++)
        {var cell=CommodityCell78(i,d);DriverImage(_commodityPickerProducts78[i].Icon,cell.X,cell.Y,32*d,32*d);}
        var stop=CommodityCell78(_commodityPickerProducts78.Length,d);
        var reset=CommodityCell78(_commodityPickerProducts78.Length+1,d);
        DriverImage("hud_commodity78_stop.png",stop.X,stop.Y,32*d,32*d);
        DriverImage("hud_commodity78_default.png",reset.X,reset.Y,32*d,32*d);
        DrawUiAtlasButton("commodity78-close",338*d,56*d,25*d,100);
    }

    private (Vector2 Point,long Frame,long WorldFrame,int Generation,Matrix4 View,float Scale) vehiclePickStamp931;
    private TrainSim? vehiclePickWorld931;
    private bool vehiclePickValid931;
    private string? vehiclePickResult931;
    private string? CommodityVehicleAt78(Vector2 point)
    {
        float scale=_ui?.Scale??1f;
        var stamp=(point,uiUpdateStamp931,_sim?.NativeWorld?.CompletedFrames??-1,
            _sim?.MembershipGeneration??-1,_camera?.ViewMatrix??default,scale);
        if(vehiclePickValid931&&ReferenceEquals(vehiclePickWorld931,_sim)&&vehiclePickStamp931==stamp)return vehiclePickResult931;
        string? result=null;
        if(TryPickNativeRouteTarget(point*scale,out _,out var sourceKey))result=sourceKey;
        else if(TryPickDriverTrain(point*scale,out _))result=_driverTrainPickedVehicleKey;
        vehiclePickValid931=true;vehiclePickWorld931=_sim;vehiclePickStamp931=stamp;return vehiclePickResult931=result;
    }

    private bool CommodityPickerArmed98=>_commodityPickerMode78 is 1 or 2||
        _commodityPickerMode78==3&&_commodityPickerProduct78 is not null;
    private bool HandleCommodityPickerPointer78(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!_commodityPickerOpen78||!CommodityPickerArmed98||DriverUiOwnsInput||DriverMapVisible||hit is not null)
        {CancelCommodityVehiclePress98();return false;}
        if(pressed)
        {
            _commodityPickerPressedVehicle78=CommodityVehicleAt78(point);
            if(_commodityPickerPressedVehicle78 is null)return false;
            _commodityPickerPress78=point;
            _junctionTap.Cancel();CancelFreeCameraGesture();
        }
        if(_commodityPickerPressedVehicle78 is not {} vehicle)return false;
        _shellClickConsumed=true;
        if(UiMovementExceedsTapSlop98(point,_commodityPickerPress78))
        {_commodityPickerPressedVehicle78=null;return true;}
        if(down)return true;
        _commodityPickerPressedVehicle78=null;
        if(CommodityVehicleAt78(point)!=vehicle)return true;
        string action=_commodityPickerMode78 switch{1=>"stop",2=>"default",_=>"restrict"};
        if(_gslHost is {Available:true} host&&host.ProductRestriction78(action,vehicle,out var result,out string? error,_commodityPickerProduct78?.Kuid))
        {_commodityPickerLastResult78=result;_sessionDirty=true;}
        else PlayerMessage("The wagon's product restriction could not be changed.");
        return true;
    }
}
