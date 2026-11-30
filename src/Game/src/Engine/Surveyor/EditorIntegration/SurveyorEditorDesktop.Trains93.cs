#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.TrainAuthoring;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    private bool _trainMove93,_trainReverse93,_trainPlacementArmed93;private NativeEditorTrainKey93? _trainTemplate93,_trainSelection93;
    private string? _installedConsist98;
    private bool HasConsistTemplate98 => _installedConsist98 is not null ||
        _trainTemplate93 is { } retained && IsRetainedConsistVisible98(retained);

    private bool IsRetainedConsistVisible98(NativeEditorTrainKey93 key)
        => !Extras96.Names.ContainsKey("tpl-hidden:" + key);
    private int _trainTemplatePage93,_trainInstancePage93;

    private void SelectInstalledConsist98(string kuid)
    { _installedConsist98 = kuid; _trainTemplate93 = null; }

    private void SelectRetainedConsist98(NativeEditorTrainKey93 key)
    { _trainTemplate93 = key; _installedConsist98 = null; }
    private int _trainStockPage93,_trainVehicle93;
    private NativeTrainStockKey93? _trainStock93;
    private bool _trainPlaceStock93;
    private readonly Dictionary<string,Action> _trainActions93=new(StringComparer.Ordinal);
    public NativeEditorTrainKey93? SelectedNativeTrain93=>_trainSelection93;
    private void AppendNativeTrainControls93(List<SurveyorS1Control> controls,float width,float height)
    {
        _trainActions93.Clear();if(_panel90!=Panel90.Trains||_authoringOpen93)return;float s=MathF.Min(width/1258,height/720);float x=width-330*s;
        if(_trainSelection93 is{}selectedTrain93&&!_editor.NativeTrains93.Any(t=>t.Key==selectedTrain93))_trainSelection93=null;
        void Button(string id,string text,float y,Action action,bool enabled=true)
        {controls.Add(new(id,text,x+8*s,y*s,310*s,30*s,enabled&&!_modal,false));if(enabled&&!_modal)_trainActions93[id]=action;}
        Button("editor-trains93-add","Add selected native template",138,()=>{_trainMove93=false;_trainPlaceStock93=false;_trainPlacementArmed93=true;},HasConsistTemplate98);
        Button("editor-trains93-move","Move selected train",172,()=>{_trainMove93=true;_trainPlaceStock93=false;_trainPlacementArmed93=true;},_trainSelection93.HasValue);
        Button("editor-trains93-orient","Facing: "+(_trainReverse93?"reverse":"forward"),206,()=>_trainReverse93=!_trainReverse93);
        Button("editor-trains93-delete","Delete selected train",240,()=>{_editor.DeleteNativeTrain93(_trainSelection93!.Value);_trainSelection93=null;},_trainSelection93.HasValue);
        var selected=_trainSelection93 is{}selectedKey?_editor.NativeTrains93.SingleOrDefault(t=>t.Key==selectedKey):null;
        _trainVehicle93=selected is null?0:Math.Clamp(_trainVehicle93,0,selected.Vehicles.Count-1);
        Button("editor-trains93-name","Apply name to vehicle "+(_trainVehicle93+1),274,()=>_editor.RenameNativeTrainVehicle93(_trainSelection93!.Value,_trainVehicle93,Text90("train-name").Text),selected is not null);
        Button("editor-trains93-name-field","Vehicle name: "+Text90("train-name").DisplayText,308,()=>_textFocus90="train-name");
        var templates=_editor.NativeTrainTemplates93.Where(template => IsRetainedConsistVisible98(template.Key)).ToArray();
        int templatePages=Math.Max(1,(templates.Length+2)/3);_trainTemplatePage93=Math.Clamp(_trainTemplatePage93,0,templatePages-1);
        int row=0;foreach(var template in templates.Skip(_trainTemplatePage93*3).Take(3))
        {
            var key = template.Key;
            string name = Extras96.Names.GetValueOrDefault("tpl:" + key, template.Vehicles[0].Name);
            if (string.IsNullOrEmpty(name)) name = template.Vehicles[0].Name;
            Button("editor-trains93-template:" + key, "Template " + key.Id + ": " + name,
                350 + row++ * 32, () => SelectRetainedConsist98(key));
        }
        void Page(string id,string label,float y,bool right,Action action,bool enabled)
        {controls.Add(new(id,label,x+(right?168:8)*s,y*s,150*s,30*s,enabled&&!_modal,false));if(enabled&&!_modal)_trainActions93[id]=action;}
        Page("editor-trains93-template-prev","Previous templates",446,false,()=>_trainTemplatePage93--,_trainTemplatePage93>0);
        Page("editor-trains93-template-next","Next templates",446,true,()=>_trainTemplatePage93++,_trainTemplatePage93+1<templatePages);
        var trains=_editor.NativeTrains93;int trainPages=Math.Max(1,(trains.Count+2)/3);_trainInstancePage93=Math.Clamp(_trainInstancePage93,0,trainPages-1);
        row=0;foreach(var train in trains.Skip(_trainInstancePage93*3).Take(3))
        {var key=train.Key;Button("editor-trains93-select:"+key,"Train "+key.Id+": "+train.Vehicles.FirstOrDefault()?.Name,490+row++*32,()=>{SelectPlacedTrain98(key);_trainPlacementArmed93=false;});}
        Page("editor-trains93-train-prev","Previous trains",586,false,()=>_trainInstancePage93--,_trainInstancePage93>0);
        Page("editor-trains93-train-next","Next trains",586,true,()=>_trainInstancePage93++,_trainInstancePage93+1<trainPages);
        Button("editor-trains93-undo","Undo native train edit",622,_editor.UndoNativeTrain93);Button("editor-trains93-redo","Redo native train edit",656,_editor.RedoNativeTrain93);
        void StockButton(string id,string label,float y,Action action,bool enabled=true)
        {controls.Add(new(id,label,12*s,y*s,310*s,30*s,enabled&&!_modal,false));if(enabled&&!_modal)_trainActions93[id]=action;}
        StockButton("editor-trains93-stock-place","Place selected stock on track",138,()=>{_trainPlaceStock93=true;_trainMove93=false;_trainPlacementArmed93=true;},_trainStock93.HasValue);
        StockButton("editor-trains93-stock-append","Add stock to selected train",172,()=>_editor.AddNativeStockVehicle93(_trainSelection93!.Value,_trainStock93!.Value,ActiveLayer),selected is not null&&_trainStock93.HasValue&&_editor.CanComposeNativeTrain93(selected.Key));
        StockButton("editor-trains93-stock-remove","Remove selected vehicle",206,()=>_editor.RemoveNativeTrainVehicle93(_trainSelection93!.Value,_trainVehicle93),selected is not null&&(selected.Vehicles.Count==1||_editor.CanComposeNativeTrain93(selected.Key)));
        StockButton("editor-trains93-vehicle-next","Selected vehicle "+(_trainVehicle93+1)+" / "+(selected?.Vehicles.Count??0),240,()=>_trainVehicle93=(_trainVehicle93+1)%selected!.Vehicles.Count,selected is not null);
        var stock=_editor.NativeStockPalette93;int stockPages=Math.Max(1,(stock.Count+7)/8);_trainStockPage93=Math.Clamp(_trainStockPage93,0,stockPages-1);int stockRow=0;
        foreach(var item in stock.Skip(_trainStockPage93*8).Take(8)){var key=item.Key;StockButton("editor-trains93-stock:"+key,item.Vehicle.Name+" ["+item.Vehicle.Resource.User+":"+item.Vehicle.Resource.Content+"]",288+stockRow++*34,()=>SelectTrainStock98(key));}
        StockButton("editor-trains93-stock-page","Stock page "+(_trainStockPage93+1)+" / "+stockPages,566,()=>_trainStockPage93=(_trainStockPage93+1)%stockPages,stockPages>1);
    }
    private bool ActivateNativeTrainControl93(string id)
    {if(!_trainActions93.TryGetValue(id,out var action))return false;EndTextEntry90();action();return true;}
    private bool DispatchNativeTrainPointer93(SurveyorWorldRay ray)
    {
        if(_panel90!=Panel90.Trains||_authoringOpen93)return false;
        if(!_trainPlacementArmed93){Status="Choose Add or Move before selecting the native rail position.";return true;}
        bool aboveLayer = false;
        var target = _trainPlaceStock93
            ? _editor.PickStockAdd98(ray, _viewCamera90, _viewSize90, ActiveLayer, out aboveLayer)
            : _editor.PickNativeTrainFrontPlane93(ray);
        if (target is null)
        {
            Status = aboveLayer ? "Choose track on the active layer or below." : "Choose an actual current native rail curve.";
            return true;
        }
        if(_trainPlaceStock93&&_trainStock93 is{}stock)
            _trainSelection93 = _viewCamera90 is null
                ? _editor.PlaceNativeStock93(stock, target.Value, ActiveLayer, _trainReverse93)
                : _editor.PlaceNativeStockFromPointer98(stock, target.Value, ActiveLayer, _trainReverse93);
        else if(_trainMove93){if(_trainSelection93 is{}train)_editor.MoveNativeTrain93(train,target.Value,ActiveLayer,_trainReverse93);}
        else if(_installedConsist98 is { } installed)_trainSelection93=_editor.PlaceInstalledConsist98(installed,target.Value,ActiveLayer,_trainReverse93);
        else if(_trainTemplate93 is{}template && IsRetainedConsistVisible98(template))
            _trainSelection93=_editor.PlaceNativeTrain93(template,target.Value,ActiveLayer,_trainReverse93);
        else
        {
            _trainPlacementArmed93 = false;
            Status = "Choose an available train template.";
        }
        return true;
    }
    public Func<SurveyorWorldRay,NativeTrackCoordinate?>? ResolveNativeTrainFrontPlane93 {get;set;}
}
#endif
