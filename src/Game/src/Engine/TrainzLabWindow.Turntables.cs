using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private int _turntableIndex=-1;
    private string? _turntableStateFile;
    private bool _turntableWasMoving;
    private string _turntableMessage="";
    private int _turntableDemoStage;

    private void InitTurntableRuntime()
    {
        if(_scene is null) return;
        _turntableIndex=-1; _turntableStateFile=null;
        if(_gslHost is not null)
        {
            _gslHost.Turntables=_scene.Turntables;
            // M7: reinstall the typed turntable bindings once per state generation; the
            // runtime is a no-op when the binding set is unchanged (install=7/rebuild=0).
            _gslHost.RefreshCompiledTriggerTurntableBindings();
        }
        if(_scene.Turntables.Tables.Count==0) return;
        Console.WriteLine("Turntables: U selects a deck, [ or comma anticlockwise, ] or period clockwise, K locks/unlocks. Stop and fit the whole train on deck first.");
        if(_options.Hidden || _options.TurntableDemoDir is not null) return;
        string map=Path.Combine(_options.AssetsDir,"maps",_scene.Assets.MapId);
        string fingerprint=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(map,"special_records.json"))))[..16];
        string session=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(map,"consists.bin"))))[..16];
        string turntableFolder=_options.StateDir is null&&!_options.ShellMode
            ?Path.Combine(Program.ResolveJaLabDir(_options.AssetsDir),"out","turntables")
            :PlayerDataLayout98.Cache(_options.StateDir,"turntables");
        _turntableStateFile=Path.Combine(turntableFolder,_scene.Assets.MapId+"-"+fingerprint+"-"+session+".json");
        if(_options.ShellMode || !File.Exists(_turntableStateFile)) return;
        try
        {
            using var doc=JsonDocument.Parse(File.ReadAllText(_turntableStateFile));
            if(doc.RootElement.GetProperty("schema").GetString()!="trainzlab-turntables/1")
                throw new InvalidDataException("Unknown turntable persistence schema");
            var pending=new List<(TurntableNetwork.Table Table, TurntableNetwork.DeckState State)>();
            foreach(var row in doc.RootElement.GetProperty("tables").EnumerateArray())
            {
                int offset=row.GetProperty("offset").GetInt32();
                var table=_scene.Turntables.Tables.Single(t=>t.Record.RecordOffset==offset);
                var state=row.GetProperty("state").Deserialize<TurntableNetwork.DeckState>()!;
                if(pending.Any(p=>p.Table==table)) throw new InvalidDataException("Duplicate saved turntable");
                if(!_scene.Turntables.ValidateState(table,state,out string error)) throw new InvalidDataException(error);
                pending.Add((table,state));
            }
            foreach(var saved in pending) _scene.Turntables.RestoreState(saved.Table,saved.State,out _);
            _scene.UpdateTurntables(0);
            Console.WriteLine("turntables: restored map/session state");
        }
        catch(Exception e) { Console.Error.WriteLine("turntables: restore refused: "+e.Message); }
    }

    private void SaveTurntables()
    {
        if(_scene is null || _turntableStateFile is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_turntableStateFile)!);
            string json=JsonSerializer.Serialize(new {schema="trainzlab-turntables/1",
                tables=_scene.Turntables.Tables.Select(t=>new {offset=t.Record.RecordOffset,state=_scene.Turntables.CaptureState(t)})},new JsonSerializerOptions {WriteIndented=true});
            string temp=_turntableStateFile+".tmp";
            File.WriteAllText(temp,json); File.Move(temp,_turntableStateFile,true);
        }
        catch(Exception e) { Console.Error.WriteLine("turntables: save failed: "+e.Message); }
    }

    // Existing desktop U command owns world presentation. It shares the
    // retained camera/service producer instead of the removed QuickDrive footer.
    private bool TrySelectTurntablePresentation()
    {
        if(DriverKeyboardBlocked||_scene is null||_camera is null||_scene.Turntables.Tables.Count==0)return false;
        SelectTurntablePresentation();
        return true;
    }

    // Key edges are sampled once per outer window update. Native deck/VM
    // advancement remains in UpdateTurntableRuntime at every fixed step.
    private void UpdateTurntableInput()
    {
        if(_scene is null)return;
        if(KeyboardState.IsKeyPressed(Keys.U))TrySelectTurntablePresentation();
        if(_turntableIndex>=0)
        {
            var selected=_scene.Turntables.Tables[_turntableIndex];
            TurntableNetwork.CommandResult? result=null;
            bool previous=!DriverKeyboardBlocked && (KeyboardState.IsKeyPressed(Keys.LeftBracket)||KeyboardState.IsKeyPressed(Keys.Comma));
            bool next=!DriverKeyboardBlocked && (KeyboardState.IsKeyPressed(Keys.RightBracket)||KeyboardState.IsKeyPressed(Keys.Period));
            if(previous!=next)
                result=_scene.Turntables.MoveToAdjacentAlignment(selected,next,
                    (IEnumerable<Train>?)_scene.ViewerSim?.Trains ?? Enumerable.Empty<Train>());
            if((!DriverKeyboardBlocked && KeyboardState.IsKeyPressed(Keys.K))) result=_scene.Turntables.SetLocked(selected,!selected.Locked);
            if(result is not null)
            {
                selected.LastReason=result.Reason; _turntableMessage=result.Reason;
                DebugLog.Add(result.Accepted?DebugSeverity.Info:DebugSeverity.Warning,"turntable",result.Reason);
                SaveTurntables();
            }
        }
    }

    private void UpdateTurntableRuntime(float dt)
    {
        if(_scene is null) return;
        if(_gslHost is not null)
        {
            int drained=0,accepted=0,unknown=0;
            foreach(var command in _gslHost.DrainTurntableCommands())
            {
                drained++;
                var table=_scene.Turntables.Tables.SingleOrDefault(t=>t.Record.RecordOffset==command.Offset);
                if(table is null) {unknown++;Console.Error.WriteLine("turntable VM command for unknown source record");continue;}
                var trains=(IEnumerable<Train>?)_scene.ViewerSim?.Trains ?? Enumerable.Empty<Train>();
                var result=command.Method switch {
                    "MoveToStop"=>_scene.Turntables.MoveToAuthoredStop98(table,command.Stop,trains),
                    "MoveToNextStop"=>_scene.Turntables.MoveToAdjacentAuthoredStop98(table,true,trains),
                    "MoveToPrevStop"=>_scene.Turntables.MoveToAdjacentAuthoredStop98(table,false,trains),
                    _=>new TurntableNetwork.CommandResult {Accepted=false,Reason="Unknown turntable command"}};
                table.LastReason=result.Reason;
                if(result.Accepted)accepted++;
                Console.WriteLine($"turntable VM {command.Method}: {result.Reason}");
            }
            _gslHost.NoteCompiledTurntableDrain(drained,accepted,unknown);
        }
        _scene.UpdateTurntables(_options.TurntableDemoDir is null ? dt : 0);
        bool moving=_scene.Turntables.Tables.Any(t=>t.Moving);
        if(_turntableWasMoving && !moving) SaveTurntables();
        _turntableWasMoving=moving;
    }

    private string TurntableHud()
    {
        if(_scene is null || _turntableIndex<0) return "";
        var table=_scene.Turntables.Tables[_turntableIndex];
        return $" | deck {_turntableIndex+1}: {table.YawDeg:F1}° {(table.Moving?"moving":table.Locked?"locked":"aligned")} | {_turntableMessage}";
    }

    private void RenderTurntableDemo()
    {
        if(_options.TurntableDemoDir is null || _scene is null || _camera is null) return;
        Directory.CreateDirectory(_options.TurntableDemoDir);
        var tables=_scene.Turntables;
        if(tables.Tables.Count==0) throw new InvalidDataException("No turntable in demonstration map");
        var table=tables.Tables[_options.TurntableDemoIndex];
        if(_turntableDemoStage==0)
        {
            _camera.TeleportTo(table.Record.Pivot,new Vector3(0,35,45));
            _camera.LookAt(table.Record.Pivot);
            // Use the requested real consist for evidence; never quietly swap
            // in a shorter wagon when the selected train does not fit.
            Train train=_scene.ViewerSim!.Trains.Single(t=>t.ConsistIndex==_options.Consist);
            if(train.Vehicles.Sum(v=>v.Length)>=table.DeckLengthM)
                throw new InvalidOperationException("Selected demonstration consist is longer than the deck: "+train.Name);
            _consistIndex=train.ConsistIndex;
            bool flip=table.EdgeFlipped[0];
            var entry=new TrackPose {Edge=table.FirstEdge,S=flip?_scene.Network.Edge(table.FirstEdge).Length:0,Dir=flip?(sbyte)-1:(sbyte)1};
            var front=_scene.Network.Advance(entry, table.DeckLengthM*.5f-train.Vehicles.Sum(v=>v.Length)*.5f);
            train.PlaceFrontAt(front);
            _scene.ResetConsistPoses(train.ConsistIndex);
            _turntableDemoStage=1;return;
        }
        if(_turntableDemoStage==1)
        {
            SaveScreenshot(Path.Combine(_options.TurntableDemoDir,"deck-before.png"));
            var result=tables.MoveToAdjacentAlignment(table,true,_scene.ViewerSim!.Trains);
            if(!result.Accepted) throw new InvalidOperationException(result.Reason);
            // Advance real runtime with bounded steps, not a screenshot-only transform.
            for(int k=0;k<180;k++) _scene.UpdateTurntables(1f/60);
            _turntableDemoStage=2;return;
        }
        if(_turntableDemoStage==2)
        {
            SaveScreenshot(Path.Combine(_options.TurntableDemoDir,"deck-moving.png"));
            for(int k=0;k<18000 && table.Moving;k++) _scene.UpdateTurntables(1f/60);
            if(table.Moving) throw new TimeoutException("Turntable rotation did not complete");
            _turntableDemoStage=3;return;
        }
        SaveScreenshot(Path.Combine(_options.TurntableDemoDir,"deck-after.png"));
        File.WriteAllText(Path.Combine(_options.TurntableDemoDir,"rendered-state.json"),JsonSerializer.Serialize(
            new {state=tables.CaptureState(table),contained=_scene.ViewerSim!.Trains
                .Where(t=>tables.CheckContainment(table,t)!=TurntableNetwork.Containment.None)
                .Select(t=>new {t.Name,kind=tables.CheckContainment(table,t).ToString(),pose=_scene.Network.PositionAt(t.Vehicles[0].Pose).ToString()})},
            new JsonSerializerOptions {WriteIndented=true}));
        Close();
    }
}
