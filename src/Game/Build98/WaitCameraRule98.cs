using System.Text.Json;
using System.Text.Json.Nodes;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine;

internal static partial class WaitCameraRule98
{
    private const string OriginalDefaults = "{\"runoncemode/\":{\"configassethandler.configprefix\":\"wait-camera-run-once\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1218\",\"version\":127},\"genericboolhandler.boolvalue\":[0]},\"cameramode/\":{\"configassethandler.configprefix\":\"wait-camera-view-mode\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1218\",\"version\":127},\"enumeratedpropertyhandler.itemindex\":[-1],\"enumeratedpropertyhandler.itemslist\":{\"0\":\"wait-camera-view-mode-item-internal\",\"1\":\"wait-camera-view-mode-item-external\",\"2\":\"wait-camera-view-mode-item-tracking\",\"3\":\"wait-camera-view-mode-item-roaming\"}},\"waittarget/\":{\"waittarget/enable/\":{\"configassethandler.configprefix\":\"wait-object-enable\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1218\",\"version\":127},\"genericboolhandler.boolvalue\":[0]},\"waittarget/target/\":{\"configassethandler.configprefix\":\"wait-object-target\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1218\",\"version\":127},\"enumeratedgameobjecthandler.gameobjectname\":\"\",\"enumeratedgameobjecthandler.gameobjecttype\":\"traincar\"},\"configassetgrouphandler.configprefix\":\"wait-object-focus\",\"configassetgrouphandler.assetkuid\":{\"kuid\":\"-18:1218\",\"version\":127}},\"scenariobehavior.stateflags\":[1]}";
    internal static readonly string[] ModeLabels = ["Cab View", "External View", "Tracking View", "Free Roaming"];
    internal const string Class = "WaitForCameraViewMode";
    internal const string Asset = "-18:1218:0";
    internal const string ModeGroup = "cameramode/";
    internal const string OnceGroup = "runoncemode/";
    internal const string TargetGroup = "waittarget/";
    internal const string EnableGroup = "waittarget/enable/";
    internal const string VehicleGroup = "waittarget/target/";
    internal const string Enabled = "genericboolhandler.boolvalue";
    internal const string Index = "enumeratedpropertyhandler.itemindex";
    internal const string VehicleName = "enumeratedgameobjecthandler.gameobjectname";
    internal static readonly string[] ViewEvents = ["Internal-View", "External-View", "Tracking-View", "Roaming-View"];

    internal static JsonElement Fresh() => JsonSerializer.Deserialize<JsonElement>(OriginalDefaults);

    internal static bool RunOnce(JsonElement data) => CompiledSessionProperties83.Flag(data.GetProperty(OnceGroup), Enabled);

    internal static bool Matches(JsonElement data, CompiledRuleEvent83 message, Func<string, uint?> resolveVehicle)
    {
        if (message.Major != "Camera") return false;
        var target = data.GetProperty(TargetGroup);
        if (CompiledSessionProperties83.Flag(target.GetProperty(EnableGroup), Enabled))
            return message.Minor == "Target-Changed" &&
                resolveVehicle(CompiledSessionProperties83.Text(target.GetProperty(VehicleGroup), VehicleName)) == message.Source;

        int selected = (int)CompiledSessionProperties83.Number(data.GetProperty(ModeGroup), Index, -1);
        return selected >= 0 && selected < ViewEvents.Length && message.Minor == ViewEvents[selected];
    }
}

public sealed partial class GslHost
{
    private const string CameraLibraryKey98 = "script-library:-16:10240:0";
    private const string CameraLibrarySha98 = "3827aebfdda385bc6b8697bfc457764d85dec019934467184e1bdb9ac9a76a23";

    internal void PostDriverCameraEvent98(string major, string minor, uint target = 0)
    {
        var router = NativePostedRouter;
        if (router is null || !IsInProcess83 || !Available) return;
        uint sender = target != 0 ? target :
            AdmitInProcessServiceActor83(CameraLibraryKey98, "DriverModule", CameraLibrarySha98);
        if (!router.Post(sender, 0, major, minor))
            throw new InvalidOperationException("Driver camera event was refused: " + minor);
    }

    private uint? ResolveWaitCameraVehicle98(string name)
    {
        if (name.Length == 0 || NativeServiceWorld is not { NativeWorld: { } native } world)
            return null;
        return native.MovementWorldOrder.FirstOrDefault(car =>
            DirectSessionObjectName83(car.SourceKey, car.Name) == name &&
            world.TryCurrentQuickDriveVehicle(car.SourceKey, out _, out _))?.NativeIdentity;
    }

    internal void RestartDriverPacketWaits98(double clock)
    {
        if (compiledSessions83 is not { } runtime) return;
        runtime.ScheduleDriverPacketWaitRestore98(clock);
        foreach (string key in directConditions83.Where(pair => CompiledSessionRuntime83.IsDriverPacketWait98(pair.Value.ClassName))
                     .Select(pair => pair.Key).ToArray())
            directConditions83[key] = directConditions83[key] with { Pending = false, ReadyAfter = clock + 1 };
    }
}

public sealed partial class CompiledSessionRuntime83
{
    private const int CameraPollDue98 = 22;
    private const int CameraRestoreDue98 = 23;
    private const int DriverPacketWake98 = 27;

    internal static bool IsDriverPacketWait98(string name) => name is WaitCameraRule98.Class or WaitHudClickRule98.Class or DisabledHudNotifyRule98.Class or WaitDriverRules98.DriverClass or WaitWaybillRule98.Class;

    private static bool DriverPacketWaitOnce98(string name, JsonElement properties) => name switch
    {
        WaitCameraRule98.Class => WaitCameraRule98.RunOnce(properties),
        DisabledHudNotifyRule98.Class => DisabledHudNotifyRule98.RunOnce(properties),
        WaitDriverRules98.DriverClass => WaitDriverRules98.RunOnce(properties),
        WaitWaybillRule98.Class => WaitWaybillRule98.RunOnce(properties),
        _ => WaitHudClickRule98.RunOnce(properties)
    };

    internal static bool CanReceiveCameraWait98(CompiledSessionRuleInstance83 rule) =>
        DirectLocal83(rule, CameraRestoreDue98) == 0 && (rule.Pc != DirectChildren83 || OwnComplete83(rule));

    internal static void RequestDriverPacketWake98(CompiledSessionRuleInstance83 rule) =>
        DirectLocal83(rule, DriverPacketWake98, 1);

    internal void ScheduleDriverPacketWaitRestore98(double clock)
    {
        foreach (var session in _sessions.Values.Where(session => session.State == CompiledSessionState83.Active))
            foreach (var rule in session.Rules.Values.Where(rule => IsDriverPacketWait98(rule.ClassName) &&
                rule.State is CompiledSessionRuleState83.Ready or CompiledSessionRuleState83.Waiting or CompiledSessionRuleState83.Ended))
            {
                if (rule.State == CompiledSessionRuleState83.Ended && !WasComplete83(rule)) continue;
                rule.State = CompiledSessionRuleState83.Waiting;
                DirectLocal83(rule, CameraRestoreDue98, clock + 1);
                if (rule.ClassName != WaitCameraRule98.Class) DirectLocal83(rule, DriverPacketWake98, 0);
            }
    }

    private void WaitForCameraEvent98(CompiledSessionRuleInstance83 rule)
    {
        rule.Pc = DirectCondition83;
        rule.State = CompiledSessionRuleState83.Waiting;
        rule.Wait = new(CompiledSessionWaitKind83.Checkpoint, rule.Id + ":condition", rule.ClockSeconds, null,
            ++Waits, CheckpointId: rule.ClassName);
    }

    private bool StepCameraWaitBoundary98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule,
        JsonElement properties, double clock)
    {
        double restart = DirectLocal83(rule, CameraRestoreDue98);
        if (restart > 0)
        {
            if (clock < restart) return true;
            DirectLocal83(rule, CameraRestoreDue98, 0);
            var descriptor = session.Entry.Rule(rule.RuleIndex)!;
            RetireDirectChildren83(session, descriptor);
            foreach (int child in descriptor.Children)
                ResetDirectSimultaneousChild89(session, session.Entry.Rule(child)!);
            SetDirectComplete83(rule, false); // The fresh original reader keeps WasComplete.
            if (DriverPacketWaitOnce98(rule.ClassName, properties) && WasComplete83(rule))
                FinishDirectRule83(session, rule);
            else WaitForCameraEvent98(rule);
            return true;
        }
        if (rule.Pc != DirectChildren83) return false;

        double tick = DirectLocal83(rule, CameraPollDue98);
        if (!OwnComplete83(rule))
        {
            bool wake = (rule.ClassName is DisabledHudNotifyRule98.Class or WaitDriverRules98.DriverClass or WaitWaybillRule98.Class) && DirectLocal83(rule, DriverPacketWake98) != 0;
            if (wake) DirectLocal83(rule, DriverPacketWake98, 0);
            if (clock >= tick || wake) DirectLocal83(rule, CameraPollDue98, clock + 1);
            return HasDirectTouchRoute89;
        }
        bool requested = rule.ClassName != WaitCameraRule98.Class && DirectLocal83(rule, DriverPacketWake98) != 0;
        if (clock < tick && !requested && !EvaluateDirectCondition83(session, rule, properties)) return true;
        if (requested) DirectLocal83(rule, DriverPacketWake98, 0);
        if (DriverPacketWaitOnce98(rule.ClassName, properties))
        {
            FinishDirectRule83(session, rule);
            return true;
        }

        var parent = session.Entry.Rule(rule.RuleIndex)!;
        RetireDirectChildren83(session, parent);
        foreach (int child in parent.Children)
            ResetDirectSimultaneousChild89(session, session.Entry.Rule(child)!);
        SetDirectComplete83(rule, false);
        DirectLocal83(rule, 4, 0);
        EndDirectConditionCycle83(session, rule, properties);
        WaitForCameraEvent98(rule);
        return true;
    }
}

public sealed partial class TrainzLabWindow
{
    private TrainSim? _publishedCameraWorld98;
    private GslHost? _publishedCameraHost98;
    private int _publishedCameraMode98;
    private uint _publishedCameraTarget98;
    private bool _publishedMap98;

    private void ResetCameraPublication98()
    {
        _publishedCameraWorld98 = null;
        _publishedCameraHost98 = null;
    }

    private void PublishCameraChanges98()
    {
        if (_sim is not { SourcePostedRouter: not null } world || _gslHost is not { IsInProcess83: true, Available: true } host ||
            _shellState is not (ShellStateKind.Driver or ShellStateKind.Paused))
            return;

        int mode = _cameraService.Mode;
        uint target = 0;
        if (_cameraService.MapObjectTarget89 is { } mapObject)
        {
            world.MapObjectIdentities?.TryIdentity(mapObject.RecordId.ToString(System.Globalization.CultureInfo.InvariantCulture), out target);
        }
        else if (ActiveUiMembers() is { Count: > 0 } members)
        {
            string? selectedKey = _activeSelectedVehicleKey ?? ActiveUiDriver()?.VehicleKey;
            target = members[0].NativeIdentity;
            foreach (var member in members)
            {
                if (member.SourceKey != selectedKey) continue;
                target = member.NativeIdentity;
                break;
            }
        }
        bool map = DriverMapVisible;
        if (ReferenceEquals(world, _publishedCameraWorld98) && ReferenceEquals(host, _publishedCameraHost98))
        {
            if (target != _publishedCameraTarget98)
                host.PostDriverCameraEvent98("Camera", "Target-Changed", target);
            if (mode != _publishedCameraMode98)
            {
                string? message = mode switch
                {
                    NativeCameraService.CAMERA_INTERNAL => "Internal-View",
                    NativeCameraService.CAMERA_EXTERNAL => "External-View",
                    NativeCameraService.CAMERA_TRACKING => "Tracking-View",
                    NativeCameraService.CAMERA_ROAMING => "Roaming-View",
                    _ => null
                };
                if (message is not null) host.PostDriverCameraEvent98("Camera", message);
            }
            if (map != _publishedMap98)
                host.PostDriverCameraEvent98("Interface-Event", map ? "MapViewOn" : "MapViewOff");
        }
        _publishedCameraWorld98 = world;
        _publishedCameraHost98 = host;
        _publishedCameraMode98 = mode;
        _publishedCameraTarget98 = target;
        _publishedMap98 = map;
    }

#if TRAINZLAB_SURVEYOR_90S1
    private void EditWaitCamera98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title, SvDialog96 profile,
        Action restore, Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var editor = _surveyorEditor90 ?? throw new InvalidOperationException("Surveyor is closed.");
        var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
        var once = data[WaitCameraRule98.OnceGroup]!.AsObject();
        var mode = data[WaitCameraRule98.ModeGroup]!.AsObject();
        var target = data[WaitCameraRule98.TargetGroup]!.AsObject();
        var enable = target[WaitCameraRule98.EnableGroup]!.AsObject();
        var vehicle = target[WaitCameraRule98.VehicleGroup]!.AsObject();
        var page = HudOptionsPage98(title, profile, restore);
        page.Ok = () =>
        {
            try
            {
                if (!JsonNode.DeepEquals(data, SurveyorSetHtmlPages98.Parse(rule.Instance)))
                    draft.SetTypedRuleInstance98(rule.SourceKey, WaitCameraRule98.Asset, JsonSerializer.SerializeToElement(data));
            }
            finally { restore(); }
        };
        Refresh();

        RuleText98 Link(string id, string caption, Action action, bool? checkedValue = null)
        {
            page.Commands[id] = action;
            return new(caption, new(id, caption, 0), Checked: checkedValue, SourceCheckbox: checkedValue.HasValue);
        }

        RuleText98 Checkbox(string id, string caption, JsonObject group)
        {
            bool value = group[WaitCameraRule98.Enabled]![0]!.GetValue<int>() != 0;
            return Link(id, caption, () =>
            {
                group[WaitCameraRule98.Enabled] = new JsonArray(value ? 0 : 1);
                Refresh();
            }, value);
        }

        void Refresh()
        {
            int index = mode[WaitCameraRule98.Index]![0]!.GetValue<int>();
            string name = vehicle[WaitCameraRule98.VehicleName]!.GetValue<string>();
            var modes = WaitCameraRule98.ModeLabels;
            page.Commands.Clear();
            page.RuleParagraphs98 =
            [
                [Checkbox("runOnceMode/boolValue", "Trigger rule once", once)],
                [new("Wait for the camera to change to the "),
                 Link("cameraMode/itemName", index >= 0 && index < modes.Length ? modes[index] : "click to select", () =>
                   choose("Camera mode", modes, selection =>
                   {
                       mode[WaitCameraRule98.Index] = new JsonArray(selection);
                       Refresh();
                   }, Refresh, Math.Max(index, 0))),
                 new(" camera mode.")],
                [Checkbox("waitTarget/enable/boolValue", "Wait for the camera to target vehicle: ", enable),
                 Link("waitTarget/target/gameObjectName", name.Length == 0 ? "click to select" : name, () =>
                 {
                     var choices = editor.TriggerFilterVehicles98().Select(car => car.Name).ToArray();
                     choose("Target Vehicle", choices, selection =>
                     {
                         vehicle[WaitCameraRule98.VehicleName] = choices[selection];
                         Refresh();
                     }, Refresh, Math.Max(Array.IndexOf(choices, name), 0));
                 })]
            ];
            ShowSurveyorDialog96(page);
        }
    }
#endif
}
