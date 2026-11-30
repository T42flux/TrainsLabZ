namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private const string UserConsistList89="User consists";
    private bool _userConsistListSelected89,_userConsistEditorOpen89,_userConsistNameFocused89;
    private string _userConsistName89="User consist";
    private int _userConsistStockScroll89;
    private readonly List<QuickDriveSavedVehicle> _userConsistDraft89=[];
    private IReadOnlyList<NativeUserConsistDefinition89> _userConsistLibrary89=[];
    private string? _userConsistLibraryPath89,_userConsistAssets89;
    private byte[]? _userConsistModelBytes89;
    private QuickDriveVehicleTemplate[]? _userConsistStockRows89;
    private NativeUserConsistDefinition89? _quickDrivePlacementUser89;
    private void EnsureUserConsists89()
    {
        string assets=_scene?.Assets.AssetsDir??throw new InvalidOperationException("No original stock catalogue is loaded.");
        string path=Path.Combine(PlayerDataLayout98.Settings(_options.StateDir), "user-consists89.json");
        if(_userConsistAssets89==assets&&_userConsistLibraryPath89==path&&_userConsistModelBytes89 is not null)return;
        byte[] models=File.ReadAllBytes(Path.Combine(assets,"catalog","quickdrive_vehicle_templates.json"));
        var library=UserConsistLibrary89.Load(path,models);
        _userConsistAssets89=assets;_userConsistLibraryPath89=path;_userConsistModelBytes89=models;_userConsistLibrary89=library;_userConsistStockRows89=null;
    }
    private string[] UserConsistListNames89(string installed)=>[installed,UserConsistList89];
    private IReadOnlyList<QuickDriveSavedConsist> UserConsistRows89()
    {
        EnsureUserConsists89();
        var assets = _scene!.Assets;
        return _userConsistLibrary89
            .Where(definition => definition.Vehicles.All(car => car.LocalModelSha256 is null || assets.MatchesPreparedVehicle98(car)))
            .Select(definition => new QuickDriveSavedConsist("", definition.Name, definition.Vehicles, definition.DefinitionSha256)).ToArray();
    }
    private void BeginQuickDriveRow89(QuickDriveSavedConsist row)
    {
        if(!_userConsistListSelected89){BeginQuickDrivePlacement(row);return;}
        EnsureUserConsists89();var definition=_userConsistLibrary89.Single(d=>d.DefinitionSha256==row.SourceSha256);
        definition.ValidateModelCatalog(_userConsistModelBytes89!);
        definition.ValidatePreparedModels98(_scene!.Assets);
        if(row.Kuid.Length!=0||row.Name!=definition.Name||!row.Vehicles.SequenceEqual(definition.Vehicles))throw new InvalidDataException("Foreign user consist list row.");
        BeginQuickDrivePlacement98(row,user:definition.Capture());
    }
    private void OpenUserConsistEditor89()
    {
        if(!QuickDriveRouteEditingAllowed())return;
        EnsureQuickDriveSavedConsists();EnsureUserConsists89();CloseQuickDriveNested111();
        _quickDriveNestedWorld111=_sim;_userConsistEditorOpen89=true;_userConsistNameFocused89=false;
        _userConsistName89="User consist";_userConsistDraft89.Clear();_userConsistStockScroll89=0;
    }
    private void SaveUserConsistEditor89()
    {
        if(!_userConsistEditorOpen89||!QuickDriveRouteEditingAllowed())return;
        try
        {
            EnsureUserConsists89();var definition=NativeUserConsistDefinition89.Create(Guid.NewGuid(),_userConsistName89,_userConsistDraft89,_userConsistModelBytes89!);
            // Read current own-app library again before append, preserving definitions created by another owner.
            var current=UserConsistLibrary89.Load(_userConsistLibraryPath89!,_userConsistModelBytes89!);
            var next=current.Append(definition).ToArray();UserConsistLibrary89.Save(_userConsistLibraryPath89!,next,_userConsistModelBytes89!);_userConsistLibrary89=next;
            _userConsistListSelected89=true;_quickDriveNewTrainScroll=0;CloseQuickDriveNested111();
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidDataException)
        {PlayerMessage(error.Message);}
    }
    private bool UserConsistNameOwnsText98=>_userConsistEditorOpen89&&_userConsistNameFocused89&&
        !_shellSettingsOpen&&!_driverSettingsOpen&&!SourceHelpOwnsInput78;
    private bool HandleConsistNameBackspace98()
    {
        static string Backspace(string name)=>name.Length==0?name:name[..System.Globalization.StringInfo.ParseCombiningCharacters(name)[^1]];
        if(GlobalConsistNameOwnsText98){_globalConsistNameText89=Backspace(_globalConsistNameText89);return true;}
        if(UserConsistNameOwnsText98){_userConsistName89=Backspace(_userConsistName89);return true;}
        return false;
    }
    private static string AppendConsistNameText98(string name,string text)
    {
        for(int i=0;i<text.Length;i++)
        {
            if(!System.Text.Rune.TryGetRuneAt(text,i,out var rune)||System.Text.Rune.IsControl(rune))continue;
            int length=rune.Utf16SequenceLength;
            if(name.Length+length>40)break;
            name+=text.Substring(i,length);
            i+=length-1;
        }
        return name;
    }

    private bool HandleUserConsistText89(string text)
    {
        if(!UserConsistNameOwnsText98)return false;
        _userConsistName89=AppendConsistNameText98(_userConsistName89,text);
        return true;
    }
    private QuickDriveVehicleTemplate[] UserConsistStockRows89()=>_userConsistStockRows89??=_quickDriveVehicleTemplates!.Values.OrderBy(v=>v.Name,StringComparer.OrdinalIgnoreCase).ThenBy(v=>v.Kuid,StringComparer.Ordinal).ToArray();
    private void LayoutUserConsistEditor89(float w,float h)
    {
        var(x,y,width,height,s)=QuickDriveNestedBounds111(w,h);var rows=UserConsistStockRows89();
        int visible=8;_userConsistStockScroll89=Math.Clamp(_userConsistStockScroll89,0,Math.Max(0,rows.Length-visible));
        void Button(string id,float px,float py,float ww,float hh,Action action)
        {DriverButton(id,"",x+px*s,y+py*s,ww*s,hh*s,action);_shellControls[^1].HitOnly=true;}
        Button("user-consist-name",100,112,width/s-210,45,()=>_userConsistNameFocused89=true);
        Button("user-consist-name-clear",width/s-150,112,55,45,()=>{_userConsistName89="";_userConsistNameFocused89=true;});
        for(int i=0;i<visible&&i+_userConsistStockScroll89<rows.Length;i++)
        {
            int at=i+_userConsistStockScroll89;var row=rows[at];
            Button("user-stock-" + at, 100, 190 + i * 38, width/s - 240, 36, () =>
            {
                _userConsistNameFocused89 = false;
                if (_userConsistDraft89.Count == 4096) return;
                var local = _scene!.Assets.PreparedVehicles98.FirstOrDefault(vehicle => ReferenceEquals(vehicle.Template, row));
                _userConsistDraft89.Add(new(row.Kuid, true) { LocalModelSha256 = local?.ManifestSha256 });
            });
        }
        Button("user-stock-up",width/s-130,190,45,45,()=>_userConsistStockScroll89=Math.Max(0,_userConsistStockScroll89-visible));
        Button("user-stock-down",width/s-130,height/s-210,45,45,()=>_userConsistStockScroll89=Math.Min(Math.Max(0,rows.Length-visible),_userConsistStockScroll89+visible));
        Button("user-consist-remove-last",100,height/s-145,160,42,()=>{if(_userConsistDraft89.Count>0)_userConsistDraft89.RemoveAt(_userConsistDraft89.Count-1);});
        Button("user-consist-reverse-last",280,height/s-145,160,42,()=>{if(_userConsistDraft89.Count>0){var last=_userConsistDraft89[^1];_userConsistDraft89[^1]=last with{Facing=!last.Facing};}});
        Button("user-consist-save",width/s-240,height/s-145,150,42,SaveUserConsistEditor89);
    }
    private void DrawUserConsistEditor89(float w,float h)
    {
        var(x,y,width,height,s)=QuickDriveNestedBounds111(w,h);
        void Text(float px,float py,string text)=>QuickDriveNativeText(x+px*s,y+py*s,text,ShellInk,s);
        _ui!.BeginClip(x+90*s,y+100*s,width-180*s,height-170*s);
        try{
        Text(100,122,"Name: "+_userConsistName89);Text(width/s-150,122,"Clear");Text(100,165,"Select stock to append; cars: "+_userConsistDraft89.Count);
        var rows=UserConsistStockRows89();int visible=8;
        for(int i=0;i<visible&&i+_userConsistStockScroll89<rows.Length;i++){var row=rows[i+_userConsistStockScroll89];Text(100,200+i*38,row.Name+" ["+row.Kuid+"]");}
        Text(width/s-130,200,"Up");Text(width/s-130,height/s-200,"Down");Text(100,height/s-135,"Remove last");Text(280,height/s-135,"Reverse last");Text(width/s-240,height/s-135,"Save");
        if(_userConsistDraft89.Count>0)Text(100,height/s-85,"Last: "+_userConsistDraft89[^1].Kuid+(_userConsistDraft89[^1].Facing?" forward":" reversed"));
        }finally{_ui.EndClip();}
    }
}
