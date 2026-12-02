using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Original AddCommandMenuItem providers; properties are the original
    // message handlers' Soup outputs, consumed by the canonical driver queue.
    private DirectDriverMenu83 BuildOriginalUncoupleMenu99(string kuid)
        =>new(CommandStringInProcess83(kuid,"menu_command_name")+" >",Children:
            Enumerable.Range(0,21).Select(index=>new DirectDriverMenu83(index.ToString(CultureInfo.InvariantCulture),kuid,
                ArgumentsInProcess83(new{timeToWait=index}))).ToArray());

    private DirectDriverMenu83? BuildOriginalTriggerMenu99(DriverAssignment driver)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Trigger menu has no live world.");
        if(driver.VehicleKey is not{}vehicle||!world.TryCurrentQuickDriveVehicle(vehicle,out _,out _))return null;
        var targets=RouteObjects.Where(o=>o.Kind=="trigger")
            .Select(o=>(Key:o.VmKey,Name:DirectSessionObjectName83(o.VmKey,o.MapName??o.Name))).ToList();
        if(CurrentSession is{Bound:true}profile)
        {
            targets.AddRange(CurrentNamedProfileObjects15(profile.Id,"trigger","Trigger","-1:6132"));
        }
        if(targets.Count==0)return null;
        var trains=world.NativeWorld?.Managers??throw new InvalidOperationException("Trigger menu has no actual Train list.");
        var locomotives=trains.Select(manager=>manager.Members.FirstOrDefault(car=>car.Spec.OriginalDccDisabledByte==0))
            .Where(car=>car is not null).Select(car=>car!.Name).ToArray();
        var entries=targets.DistinctBy(target=>target.Key).Where(target=>target.Name.Length>0)
            .Select(trigger=>new DirectDriverMenu83(trigger.Name+" >",Children:
                new[]{new DirectDriverMenu83("Any Train","57344:80001",ArgumentsInProcess83(new{TriggerId=trigger.Name,TrainId=""}))}
                .Concat(locomotives.Select(train=>new DirectDriverMenu83(train,"57344:80001",
                    ArgumentsInProcess83(new{TriggerId=trigger.Name,TrainId=train})))).ToArray()));
        return new("Wait for Trigger >",Children:SubdivideDriverMenu98(entries));
    }

    private DirectDriverMenu83? BuildOriginalUntilTimeMenu99(DriverAssignment driver)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Time menu has no live world.");
        if(driver.VehicleKey is not{}vehicle||!world.TryCurrentQuickDriveVehicle(vehicle,out _,out _))return null;
        var rules=CurrentSession is{Bound:true}profile&&compiledSessions83?.Sessions.TryGetValue(profile.Id,out var session)==true
            ?session.Entry.Rules:Array.Empty<CompiledSessionRuleDescriptor83>().AsEnumerable();
        var input=rules.Where(rule=>rule.ResolvedScriptAsset == InputTableRule98.LegacyAsset || InputTableRule98.IsRevision(rule.ResolvedScriptAsset)).Select(rule=>
            ArgumentsInProcess83(rule.Properties??new Dictionary<string,JsonElement>()));
        return BuildOriginalUntilRows99(input);
    }

    private DirectDriverMenu83 BuildOriginalUntilRows99(IEnumerable<JsonElement> inputTables)
    {
        var rows=new List<DirectDriverMenu83>();
        foreach(var (hour,minute) in SourceDriverSchedule98.ReadInputTableTimes(inputTables))
        {
            rows.Add(new(hour+":"+minute+", continue>",Children:
                new[]{("if late","GREATER"),("on time","EQUALS")}.Select(option=>
                    new DirectDriverMenu83(option.Item1,"131986:1091",ArgumentsInProcess83(new{timeHour=hour,timeMinute=minute,flexibility=option.Item2}))).ToArray()));
        }
        // Source constructs a real submenu even when no InputTable time rows exist.
        return new("WaitUntilTime>",Children:rows.ToArray());
    }
}
