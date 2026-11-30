using System.Text.Json;

namespace TrainzLab.Engine;

internal static partial class WaitDriverRules98
{
    private const string DriverDefaults = "{\"runonce/\":{\"configassethandler.configprefix\":\"wait-driver-run-once\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1221\",\"version\":127},\"genericboolhandler.boolvalue\":[0]},\"driverchar/\":{\"configassethandler.configprefix\":\"wait-driver-onoff\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1221\",\"version\":127},\"genericboolhandler.boolvalue\":[0]},\"trainfilter/\":{\"trainfilter/specvehicle/\":{\"trainfilter/specvehicle/itemslist\":{}},\"trainfilter/vehicletype/\":{\"trainfilter/vehicletype/itemslist\":{}},\"trainfilter/driver/\":{\"trainfilter/driver/itemslist\":{}},\"trainfilter/filtertrains\":[0],\"trainfilter/usercontroltrains\":[1]},\"scenariobehavior.stateflags\":[1]}";
    internal static readonly Dictionary<string,string> DriverLabels = new(StringComparer.Ordinal)
    {
        ["description"] = "Waits for driver to be on/off a train/vehicle.",
        ["description_html"] = "Waits for driver to be on/off a train/vehicle.",
        ["description_info_true"] = "Waits for a driver to get <i>on</i> a train.",
        ["description_info_false"] = "Waits for a driver to get <i>off</i> a train.",
        ["wait-driver-run-once-html-checkbox"] = "Trigger rule once",
        ["wait-driver-run-once-html-prefix"] = "<table cellspacing=0 cellpadding=0><tr height=1></tr><tr><td width=1></td><td><font color=#000000>",
        ["wait-driver-run-once-html-sufix"] = "</font></td></tr></table>",
        ["wait-driver-onoff-html-property-true"] = "Wait for a driver character to get $0on$1 a train that matches the following criteria:",
        ["wait-driver-onoff-html-property-false"] = "Wait for a driver character to get $0off$1 a train that matches the following criteria:",
        ["wait-driver-onoff-html-prefix"] = "<table cellspacing=0 cellpadding=0><tr><td width=4></td><td><font color=#000000>",
        ["wait-driver-onoff-html-sufix"] = "</font></td></tr></table>",
        ["wait-driver-onoff-html-bool-true"] = "on",
        ["wait-driver-onoff-html-bool-false"] = "off",
    };
    internal const string DriverAsset = "-18:1221:0";
    internal const string DriverClass = "WaitForDriverOnOffTrain";
    internal const string Once = "runonce/";
    internal const string DriverGroup = "driverchar/";

    internal static JsonElement FreshDriver() => JsonSerializer.Deserialize<JsonElement>(DriverDefaults);
    internal static bool RunOnce(JsonElement properties) =>
        CompiledSessionProperties83.Flag(properties.GetProperty(Once), DriverCommandRules98.Bool);
    internal static bool WaitForBoarding(JsonElement properties) =>
        CompiledSessionProperties83.Flag(properties.GetProperty(DriverGroup), DriverCommandRules98.Bool);
}

public sealed partial class GslHost
{
    private void PublishDriverTrainChanged98(DriverAssignment driver, uint previous, uint current)
    {
        if (previous == current || driver.NativeScriptIdentity is not { } receiver || NativePostedRouter is not { } router) return;
        if (previous != 0 && !router.Post(previous, receiver, "Train", "DriverLeft"))
            throw new InvalidOperationException("DriverLeft was refused by the driver router.");
        if (current != 0 && !router.Post(current, receiver, "Train", "DriverBoarded"))
            throw new InvalidOperationException("DriverBoarded was refused by the driver router.");
    }

    private bool MatchDriverTrainPacket98(CompiledRuleEvent83 packet) =>
        DriversInProcess83.Drivers.Any(driver => driver.NativeScriptIdentity == packet.Destination) &&
        ConditionManagers83().Any(manager => ConditionManagerIdentity83(manager) == packet.Source);
}
