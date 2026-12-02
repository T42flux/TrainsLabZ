"""Bind the exact Halt Train command to the normal driver queue and checkpoint."""

add("GslHost.HaltTrain98.cs")

edit("GslHost.InProcessDriverLeaf83.cs",
    '''        if(command.Kuid=="-3:10090")return ApplyInProcessWaitTimer96(driver,command,phase);''',
    '''        if(command.Kuid=="-3:10090")return ApplyInProcessWaitTimer96(driver,command,phase);
        if(command.Kuid==HaltTrain98.Asset)return ApplyHaltTrain98(driver,command,phase);''')
edit("GslHost.InProcessDriverDomain83.cs",
    '''        ObserveOriginalTriggerWaits83(delivery);''',
    '''        ObserveOriginalTriggerWaits83(delivery);
        ObserveHaltTrain98(delivery);''')
edit("GslHost.InProcessDriverHandback115.cs",
    '''        else if(leaf.Kuid=="57344:80001"&&directTriggerWaits83.ContainsKey(driver.IdentityKey))''',
    '''        else if(leaf.Kuid==HaltTrain98.Asset&&directHaltTrainWaits98.TryGetValue(driver.IdentityKey,out var halt))
        {
            if(driver.VehicleKey!=halt.Vehicle||driver.NativeScriptIdentity!=halt.DriverIdentity||
               !SameExecutingCommandProperties83(leaf.Properties,halt.Properties))
                throw new InvalidDataException("Halt Train handback lost its captured source command.");
            identity=halt.Manager; // The original completion uses its captured Train receiver.
        }
        else if(leaf.Kuid=="57344:80001"&&directTriggerWaits83.ContainsKey(driver.IdentityKey))''')
edit("GslHost.InProcessDriverMenu83.cs",
    '''                case "66277:80005":rows.Add(BuildOriginalUncoupleMenu99(kuid));break;''',
    '''                case "66277:80005":rows.Add(BuildOriginalUncoupleMenu99(kuid));break;
                case HaltTrain98.Asset:
                    if(located is not null)rows.Add(Leaf(CommandStringInProcess83(kuid,"menu-command-text"),kuid,new{}));
                    break;''')
edit("DriverAssignment.cs",
    '''    public static string Label(string key,JsonElement props)
    {
        string n=''',
    '''    public static string Label(string key,JsonElement props)
    {
        if (key == HaltTrain98.Asset) return HaltTrain98.MenuLabel;
        string n=''')
edit("GslHost.InProcessRequestCheckpoint83.cs",
    '''        Dictionary<uint,DirectSplitWait98>? SplitWaits98=null);''',
    '''        Dictionary<uint,DirectSplitWait98>? SplitWaits98=null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        Dictionary<string,DirectHaltTrainWait98>? HaltTrainWaits98=null);''')
edit("GslHost.InProcessRequestCheckpoint83.cs",
    '''        Dictionary<uint,DirectSplitWait98> SplitWaits98);''',
    '''        Dictionary<uint,DirectSplitWait98> SplitWaits98,
        Dictionary<string,DirectHaltTrainWait98> HaltTrainWaits98);''')
edit("GslHost.InProcessRequestCheckpoint83.cs",
    '''            directSplitWaits98.Count == 0 ? null : new(directSplitWaits98));''',
    '''            directSplitWaits98.Count == 0 ? null : new(directSplitWaits98),
            directHaltTrainWaits98.Count == 0 ? null : new(directHaltTrainWaits98,StringComparer.Ordinal));''')
edit("GslHost.InProcessRequestCheckpoint83.cs",
    '''            PrepareSplitWaits98(saved.SplitWaits98,active,saved.WaitTimers96,saved.Observed));''',
    '''            PrepareSplitWaits98(saved.SplitWaits98,active,saved.WaitTimers96,saved.Observed),
            PrepareHaltTrainWaits98(saved.HaltTrainWaits98,active,saved.Observed));''')
edit("GslHost.InProcessRequestCheckpoint83.cs",
    '''directWaitTimers96,directUntilTimes99,inProcessDriverQueueUnstarted98,_namedDecouples98,directSplitWaits98);''',
    '''directWaitTimers96,directUntilTimes99,inProcessDriverQueueUnstarted98,_namedDecouples98,directSplitWaits98,directHaltTrainWaits98);''')
edit("GslHost.InProcessRequestCheckpoint83.cs",
    '''        directSplitWaits98=state.SplitWaits98;''',
    '''        directSplitWaits98=state.SplitWaits98;
        directHaltTrainWaits98=state.HaltTrainWaits98;''')
