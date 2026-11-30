using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private GlobalConsistEditor89? _globalConsistOwner89;
    private byte[]? _globalConsistModels89;
    private string? _globalConsistPath89;
    private IReadOnlyList<NativeUserConsistDefinition89> _globalConsistDefinitions89=[];
    private QuickDriveSavedConsist[] _globalConsistInstalled89=[];
    private (string Kuid,string Name)[] _globalConsistStock89=[];
    private int _globalConsistPage89, _globalConsistLibraryPage98, _globalConsistVehiclePage98;
    private const int GlobalConsistSavedPageSize98=2, GlobalConsistStockPageSize98=8;
    private static int LastConsistPage98(int rows,int pageSize)=>Math.Max(0,(rows-1)/pageSize);
    private const int GlobalConsistVehiclePageSize98=8;
    private void RevealGlobalConsistVehicle98(GlobalConsistEditor89 owner)
        =>_globalConsistVehiclePage98=Math.Max(0,owner.CurrentVehicle)/GlobalConsistVehiclePageSize98;
    private bool _globalConsistNameFocus89;
    private bool _globalConsistDeleteConfirm89;
    private string _globalConsistNameText89="new consist",_globalConsistNotice89="";
    private void OpenGlobalConsistLibrary89()
    {
        try
        {
            string root=_scene?.Assets.AssetsDir??_options.AssetsDir;
            if(!File.Exists(Path.Combine(root,"catalog","quickdrive_vehicle_templates.json")))root=Path.Combine(root,"local");
            byte[] models=File.ReadAllBytes(Path.Combine(root,"catalog","quickdrive_vehicle_templates.json"));
            string path=Path.Combine(PlayerDataLayout98.Settings(_options.StateDir),"user-consists89.json");
            var definitions=UserConsistLibrary89.Load(path,models);
            var installed=QuickDriveConsistCatalog.Load(Path.Combine(root,"catalog","quickdrive_consists.json")).ToArray();
            using var doc=JsonDocument.Parse(models);
            var stock=doc.RootElement.GetProperty("templates").EnumerateArray().Select(r=>(Kuid:r.GetProperty("kuid").GetString()!,Name:r.GetProperty("name").GetString()!))
                .OrderBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).ThenBy(r=>r.Kuid,StringComparer.Ordinal).ToArray();
            _globalConsistModels89=models;
            _globalConsistPath89=path;
            _globalConsistDefinitions89=definitions;
            _globalConsistInstalled89=installed;
            _globalConsistStock89=stock;
            _globalConsistOwner89=new();
            _globalConsistPage89=_globalConsistLibraryPage98=_globalConsistVehiclePage98=0;
            _globalConsistNameFocus89=_globalConsistDeleteConfirm89=false;
            _globalConsistNotice89="";
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            _globalConsistNotice89="Could not open the consist library: "+error.Message;
        }
    }
    private void GlobalConsistSave89()
    {
        try
        {
            if(_globalConsistOwner89 is not { ReadOnly:false } owner)return;
            if(owner.DefinitionId==Guid.Empty||owner.Vehicles.Count==0)
            {
                _globalConsistNotice89="Add at least one vehicle before saving a consist.";
                return;
            }
            owner.SetName(_globalConsistNameText89);
            var definition=owner.Commit(_globalConsistModels89!);
            var current=UserConsistLibrary89.Load(_globalConsistPath89!,_globalConsistModels89!);
            var updated=current.Where(d=>d.Id!=definition.Id).Append(definition).ToArray();
            UserConsistLibrary89.Save(_globalConsistPath89!,updated,_globalConsistModels89!);_globalConsistDefinitions89=updated;
            // Existing QuickDrive consumer must re-read this shared user backend, not hold an obsolete cache.
            _userConsistLibraryPath89=null;_globalConsistNotice89="Saved "+definition.Name;
        }
        catch(Exception error)when(error is InvalidDataException or IOException or UnauthorizedAccessException){_globalConsistNotice89=error.Message;}
    }
    private bool GlobalConsistNameOwnsText98=>_shellSettingsOpen&&_settingsTab==4&&
        _globalConsistOwner89 is { ReadOnly:false }&&_globalConsistNameFocus89&&!_globalConsistDeleteConfirm89&&!SourceHelpOwnsInput78;
    private bool HandleGlobalConsistText89(string text)
    {
        if(!GlobalConsistNameOwnsText98)return false;
        _globalConsistNameText89=AppendConsistNameText98(_globalConsistNameText89,text);
        return true;
    }
    private void AddGlobalConsistStock98(GlobalConsistEditor89 owner,string kuid)
    {
        if(owner.DefinitionId==Guid.Empty)
            owner.New(string.IsNullOrWhiteSpace(_globalConsistNameText89)?"new consist":_globalConsistNameText89);
        owner.Add(kuid);
        RevealGlobalConsistVehicle98(owner);
        _globalConsistNameFocus89=false;
    }
    private static float GlobalConsistRowHeight98(float clientHeight)=>MathF.Max(0,clientHeight)/17f;

    private void LayoutGlobalConsists89(float w,float h)
    {
        var rect=SettingsSourceWellRect(w,h,false);float x=rect.X+12,y=rect.Y+12,width=rect.W-24,height=rect.H-24;
        float line=GlobalConsistRowHeight98(height),half=width*.5f;
        if(line<=0||half<=0)return;
        void Hit(string id,float px,float py,float ww,Action action)=>DriverButton(id,"",x+px,y+py,ww,line,action);
        if(_globalConsistOwner89 is null){Hit("global-library-401543-1182",0,0,width,OpenGlobalConsistLibrary89);return;}
        var owner=_globalConsistOwner89;
        if(_globalConsistDeleteConfirm89)
        {
            Hit("global-remove-no",0,line*4,half,()=>_globalConsistDeleteConfirm89=false);
            Hit("global-remove-yes",half,line*4,half,()=>{owner.RemoveCurrent(true);RevealGlobalConsistVehicle98(owner);_globalConsistDeleteConfirm89=false;});return;
        }
        Hit("global-mainlist",0,line,half,()=>{owner.SelectList(GlobalConsistEditor89.MainList);_globalConsistPage89=0;});
        Hit("global-surveyorlist",half,line,half,()=>{owner.SelectList(GlobalConsistEditor89.SurveyorList);_globalConsistPage89=0;});
        if(owner.ReadOnly)return;
        Hit("global-new-consist",0,line*2,half,()=>{owner.New("new consist");_globalConsistNameText89=owner.Name;_globalConsistVehiclePage98=0;});
        Hit("global-consist-name",0,line*3,half*.75f,()=>_globalConsistNameFocus89=true);
        Hit("global-consist-name-clear",half*.75f,line*3,half*.25f,()=>{_globalConsistNameText89="";_globalConsistNameFocus89=true;});
        int lastSaved=LastConsistPage98(_globalConsistDefinitions89.Count,GlobalConsistSavedPageSize98);
        _globalConsistLibraryPage98=Math.Clamp(_globalConsistLibraryPage98,0,lastSaved);
        int savedFirst=_globalConsistLibraryPage98*GlobalConsistSavedPageSize98;
        float savedWidth=lastSaved>0?half*.76f:half;
        for(int i=0;i<GlobalConsistSavedPageSize98&&savedFirst+i<_globalConsistDefinitions89.Count;i++)
        {
            int at=savedFirst+i;
            var selected=_globalConsistDefinitions89[at];
            Hit("global-open-"+at,half,line*(2+i),savedWidth,()=>
            {owner.Open(selected);_globalConsistNameText89=owner.Name;_globalConsistVehiclePage98=0;});
        }
        if(lastSaved>0)
        {
            Hit("global-saved-prev98",half+savedWidth,line*2,half-savedWidth,
                ()=>_globalConsistLibraryPage98=Math.Max(0,_globalConsistLibraryPage98-1));
            Hit("global-saved-next98",half+savedWidth,line*3,half-savedWidth,
                ()=>_globalConsistLibraryPage98=Math.Min(lastSaved,_globalConsistLibraryPage98+1));
        }
        for(int i=0;i<GlobalConsistStockPageSize98&&_globalConsistPage89*GlobalConsistStockPageSize98+i<_globalConsistStock89.Length;i++)
        {
            int at=_globalConsistPage89*GlobalConsistStockPageSize98+i;
            var stock=_globalConsistStock89[at];
            Hit("global-stock-"+at,0,line*(5+i),half,()=>AddGlobalConsistStock98(owner,stock.Kuid));
        }
        var vehicles=owner.Vehicles;
        int lastVehicle=LastConsistPage98(vehicles.Count,GlobalConsistVehiclePageSize98);
        _globalConsistVehiclePage98=Math.Clamp(_globalConsistVehiclePage98,0,lastVehicle);
        int vehicleFirst=_globalConsistVehiclePage98*GlobalConsistVehiclePageSize98;
        for(int i=0;i<GlobalConsistVehiclePageSize98&&vehicleFirst+i<vehicles.Count;i++)
        {
            int at=vehicleFirst+i;
            Hit("global-vehicle-"+at,half,line*(5+i),half,()=>owner.SelectVehicle(at));
        }
        if(lastVehicle>0)
        {
            Hit("global-vehicle-prev98",half,line*13,half*.5f,
                ()=>_globalConsistVehiclePage98=Math.Max(0,_globalConsistVehiclePage98-1));
            Hit("global-vehicle-next98",half*1.5f,line*13,half*.5f,
                ()=>_globalConsistVehiclePage98=Math.Min(lastVehicle,_globalConsistVehiclePage98+1));
        }
        Hit("global-stock-prev",0,line*13,half*.5f,()=>_globalConsistPage89=Math.Max(0,_globalConsistPage89-1));
        Hit("global-stock-next",half*.5f,line*13,half*.5f,()=>_globalConsistPage89=Math.Min(LastConsistPage98(_globalConsistStock89.Length,GlobalConsistStockPageSize98),_globalConsistPage89+1));
        Hit("global-reverse-current",0,line*14,half,owner.ReverseCurrent);
        Hit("global-remove-current",half,line*14,half,()=>{if(owner.CurrentVehicle>=0)_globalConsistDeleteConfirm89=true;});
        Hit("global-move-up",0,line*15,half*.5f,()=>{owner.MoveCurrent(-1);RevealGlobalConsistVehicle98(owner);});
        Hit("global-move-down",half*.5f,line*15,half*.5f,()=>{owner.MoveCurrent(1);RevealGlobalConsistVehicle98(owner);});
        Hit("global-save-consist",half,line*15,half,GlobalConsistSave89);
    }
    private void DrawGlobalConsists89(float w,float h)
    {
        var rect=SettingsSourceWellRect(w,h,false);float x=rect.X+12,y=rect.Y+12,width=rect.W-24,height=rect.H-24;
        float line=GlobalConsistRowHeight98(height),half=width*.5f,density=line/18;
        if(line<=0||half<=0)return;
        void Text(float px,float py,string text)=>_ui!.AndroidText(x+px,y+py,text,SettingsWhiteInk,density); // build95: white (user)
        _ui!.BeginClip(rect.X,rect.Y,rect.W,rect.H);
        try
        {
            Text(0,0,"Global consist library");
            if(_globalConsistOwner89 is not{}owner){Text(0,line,_globalConsistNotice89);return;}
            if(_globalConsistDeleteConfirm89){Text(0,line*3,"Confirm delete vehicle");Text(0,line*4,"no");Text(half,line*4,"yes");return;}
            Text(0,line,"MainList");Text(half,line,"SurveyorList");
            if(owner.ReadOnly){Text(0,line*3,"Surveyor list is read only");int n=0;foreach(var c in _globalConsistInstalled89.Take(10))Text(0,line*(5+n++),c.Name);return;}
            void Clipped(float px,float py,float available,string text)
            {
                _ui.BeginClip(x+px,y+py,available,line);
                try{Text(px,py,text);}finally{_ui.EndClip();}
            }
            Text(0,line*2,"Add new consist");
            Clipped(0,line*3,half*.75f,_globalConsistNameText89);Text(half*.75f,line*3,"Clear");
            int lastSaved=LastConsistPage98(_globalConsistDefinitions89.Count,GlobalConsistSavedPageSize98);
            int savedFirst=Math.Clamp(_globalConsistLibraryPage98,0,lastSaved)*GlobalConsistSavedPageSize98;
            float savedWidth=lastSaved>0?half*.76f:half;
            for(int i=0;i<GlobalConsistSavedPageSize98&&savedFirst+i<_globalConsistDefinitions89.Count;i++)
                Clipped(half,line*(2+i),savedWidth,_globalConsistDefinitions89[savedFirst+i].Name);
            if(lastSaved>0)
            {
                Text(half+savedWidth,line*2,"Prev");
                Text(half+savedWidth,line*3,"Next");
            }
            Text(0,line*4,"Original stock");Text(half,line*4,"Consist vehicle list");
            for(int i=0;i<8&&_globalConsistPage89*8+i<_globalConsistStock89.Length;i++)Text(0,line*(5+i),_globalConsistStock89[_globalConsistPage89*8+i].Name);
            var vehicles=owner.Vehicles;
            int lastVehicle=LastConsistPage98(vehicles.Count,GlobalConsistVehiclePageSize98);
            int vehicleFirst=Math.Clamp(_globalConsistVehiclePage98,0,lastVehicle)*GlobalConsistVehiclePageSize98;
            for(int i=0;i<GlobalConsistVehiclePageSize98&&vehicleFirst+i<vehicles.Count;i++)
            {
                int at=vehicleFirst+i;
                var vehicle=vehicles[at];
                Text(half,line*(5+i),(at==owner.CurrentVehicle?"> ":"")+vehicle.Kuid+(vehicle.Facing?"":" r"));
            }
            if(lastVehicle>0){Text(half,line*13,"Prev cars");Text(half*1.5f,line*13,"Next cars");}
            Text(0,line*13,"Previous");Text(half*.5f,line*13,"Next");Text(0,line*14,"Reverse current vehicle");Text(half,line*14,"Delete current vehicle");
            Text(0,line*15,"Move up");Text(half*.5f,line*15,"Move down");Text(half,line*15,"Save");Text(0,line*16,_globalConsistNotice89);
        }
        finally{_ui.EndClip();}
    }
}
