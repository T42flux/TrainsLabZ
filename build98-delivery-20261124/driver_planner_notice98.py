"""Publish original Driver history for proven source-graph planner failures."""

edit("GslHost.CompiledAi83.cs",
     '''        CompiledAiStep83[] steps = plan.Steps
            .Select(step => new CompiledAiStep83(step.Method, step.Receiver, step.Direction))''',
     '''        if (IsInProcess83 && !plan.Found)
            ReportInProcessPlanFailure98(world, request.ManagerIdentity, plan);
        CompiledAiStep83[] steps = plan.Steps
            .Select(step => new CompiledAiStep83(step.Method, step.Receiver, step.Direction))''')

edit("GslHost.CompiledAi83.cs",
     '''    private CompiledAiBlock83? ReadCompiledAiBlock83(CompiledAiRequest83 request)''',
     '''    private void ReportInProcessPlanFailure98(TrainSim world, uint managerId, NativeDriverNavigationPlan83.Result plan)
    {
        if (plan.Stage == "no source path")
        {
            world.DriverMessageEvents.Post("$msg_driverspec_worldstate_dest_check_2", managerId);
            return;
        }
        if (plan.Stage != "unowned source junction" || world.SourceTrackGraph is not { } graph) return;
        var previous = plan.Steps.LastOrDefault(step => step.Method == "DriverTakeJunction" &&
            graph.TryJunction(step.Receiver, out var junction) && !junction.Source.TopologyOnly922);
        if (previous is null)
        {
            world.DriverMessageEvents.PostMissingNavigationLever98(managerId, null);
            return;
        }
        if (ConditionObjectName83(previous.Receiver) is { } name)
            world.DriverMessageEvents.PostMissingNavigationLever98(managerId, name);
    }

    private CompiledAiBlock83? ReadCompiledAiBlock83(CompiledAiRequest83 request)''')

edit("NativeWorldDriverMessages.cs",
     '''    private const string LocalDecoupleFormat = "$train_fmt_msg_consist_decoupled";

    public sealed record Event(string FormatKey,uint ConsistId,uint FormattingFlag)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public uint? SecondConsistId { get; init; }
    }''',
     '''    private const string LocalDecoupleFormat = "$train_fmt_msg_consist_decoupled";
    private const string MissingLeverFormat = "$msg_driverspec_worldstate_dest_check_3";
    private const string MissingLeverAfterFormat = "$msg_driverspec_worldstate_dest_check_3a";

    public sealed record Event(string FormatKey,uint ConsistId,uint FormattingFlag)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public uint? SecondConsistId { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? JunctionName98 { get; init; }
    }''')

edit("NativeWorldDriverMessages.cs",
     '''    private void Post(Event entry)''',
     '''    internal void PostMissingNavigationLever98(uint consistId, string? previousJunctionName)
        => Post(new Event(previousJunctionName is null ? MissingLeverFormat : MissingLeverAfterFormat, consistId, 1)
            { JunctionName98 = previousJunctionName });

    private void Post(Event entry)''')

edit("NativeWorldDriverMessages.cs",
     '''           (entry.FormatKey==LocalDecoupleFormat)!=entry.SecondConsistId.HasValue)
            throw new InvalidDataException("Invalid saved original driver-message formatting inputs.");''',
     '''           (entry.FormatKey==LocalDecoupleFormat)!=entry.SecondConsistId.HasValue ||
           (entry.FormatKey==MissingLeverAfterFormat)!=(entry.JunctionName98 is not null) ||
           (entry.JunctionName98?.Contains('\\0') ?? false))
            throw new InvalidDataException("Invalid saved original driver-message formatting inputs.");''')

edit("NativeDriverMessageText.cs",
     '''        // Original 0x86f704 stores a 32-bit signed integer in the formatting pack.''',
     '''        if (message.JunctionName98 is { } junctionName)
            return text.Replace("$(JUNCTION_NAME)", junctionName, StringComparison.Ordinal);
        // Original 0x86f704 stores a 32-bit signed integer in the formatting pack.''')
