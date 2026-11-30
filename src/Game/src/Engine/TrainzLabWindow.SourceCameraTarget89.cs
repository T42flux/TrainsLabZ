using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private object? _sourceMapCameraScene89,_sourceMapCameraObject89;

    private object ApplySourceCameraApi89(JsonElement request)
    {
        if(_scene is null||_camera is null||_gslHost is null||_sim is null)
            return new{accepted=false,applied=false};
        string api=request.GetProperty("api").GetString()??"",key=request.GetProperty("sourceKey").GetString()??"";
        if(api is not("World.SetCamera(MapObject)" or "World.SetCamera(Junction)" or "World.UserSetCamera(GameObject)"))
            throw new InvalidDataException("Unknown original camera API.");
        object? owner=_gslHost.RouteObjects.SingleOrDefault(o=>o.VmKey==key);
        string kuid,kind;
        if(owner is GslRouteObject route){kuid=route.Kuid;kind=route.Kind;}
        else
        {
            var signal=_gslHost.Signals.SingleOrDefault(s=>s.RecordIds.Any(id=>"route:"+id==key));
            if(signal is null)return new{accepted=false,applied=false};
            owner=signal;kuid=signal.Kuid;kind="signal";
        }
        if(api=="World.SetCamera(Junction)"&&kind!="junction_lever")
            throw new InvalidDataException("World.SetCamera(Junction) requires the current original Junction owner.");
        string map=_scene.Assets.MapId,dir=Path.Combine(_options.AssetsDir,"maps",map);
        uint? record;
        record=NativeSourceMapCameraRecord89.Scenery(dir,key,kuid);
        if(record is null&&kind=="turntable")
        {
            using var source=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"special_records.json")));
            record=NativeSourceMapCameraRecord89.Turntable(source.RootElement,key,kuid);
        }
        if(record is null)return new{accepted=false,applied=false};
        var identity=new NativeMapObjectCameraTarget89(map,record.Value);
        bool same=ReferenceEquals(_sourceMapCameraScene89,_scene)&&_cameraService.MapObjectTarget89==identity;
        if(api=="World.UserSetCamera(GameObject)"&&!NativeSourceMapCameraRecord89.UserSelectionAllowed(_cameraService.Flags,same))
            return new{accepted=true,applied=false}; // Original415270 returns the valid-cast bool even if user selection is gated.
        _sourceMapCameraScene89=_scene;_sourceMapCameraObject89=owner;
        _cameraService.PublishMapObjectCameraTarget89(identity);
        // Original414c04/414df8 bind the actual source target, then EXTERNAL2.
        // Preserve the current external orbit, not Find's old invented12/8/12.
        Vector3 offset=_driverCameraOffset;
        SelectDriverCamera("Chase view");_driverCameraOffset=offset;_driverChaseTravel=Vector3.Zero;
        UpdateDriverCamera();PublishCameraOwner();
        return new{accepted=true,applied=true,mapId=map,recordId=record.Value};
    }

    private bool UpdateSourceMapObjectCamera89()
    {
        if(!SourceMapObjectCameraAlive89())return false;
        Vector3 position=_sourceMapCameraObject89 is GslRouteObject route?route.Position:((GslSignalInfo)_sourceMapCameraObject89!).Position;
        // Original555538 copies the MapObject's spatial position without the
        // TrainControls target's extra2m. Map overlay/roaming do not destroy it.
        if(_driverCameraMode=="Chase view")_camera!.TeleportTo(position,_driverCameraOffset);
        else if(_driverCameraMode=="Lineside view")_camera!.LookAt(position);
        else return false;
        return true;
    }

    private bool SourceMapObjectCameraAlive89()
    {
        if(_cameraService.MapObjectTarget89 is null)return false;
        bool alive=ReferenceEquals(_sourceMapCameraScene89,_scene)&&_gslHost is not null&&
            (_sourceMapCameraObject89 is GslRouteObject r&&_gslHost.RouteObjects.Any(o=>ReferenceEquals(o,r))||
             _sourceMapCameraObject89 is GslSignalInfo s&&_gslHost.Signals.Any(o=>ReferenceEquals(o,s)));
        if(!alive){ClearSourceMapObjectCamera89();return false;}
        return true;
    }

    private void ClearSourceMapObjectCamera89()
    {
        _sourceMapCameraScene89=_sourceMapCameraObject89=null;
        _cameraService.PublishMapObjectCameraTarget89(null);
    }

    private bool AcceptSourceFindCamera89(string findKey)
    {
        if(_gslHost is null)return false;
        if(findKey.StartsWith("object:",StringComparison.Ordinal)&&int.TryParse(findKey[7..],out int objectIndex))
        {
            var route=_gslHost.RouteObjects.SingleOrDefault(o=>o.Index==objectIndex);
            return route is not null&&_gslHost.WorldUserSetCamera89(route.VmKey);
        }
        if(findKey.StartsWith("signal:",StringComparison.Ordinal)&&int.TryParse(findKey[7..],out int signalIndex))
        {
            var signal=_gslHost.Signals.SingleOrDefault(s=>s.Index==signalIndex);
            return signal is not null&&signal.RecordIds.Count>0&&_gslHost.WorldUserSetCamera89("route:"+signal.RecordIds[0]);
        }
        return false;
    }
}
