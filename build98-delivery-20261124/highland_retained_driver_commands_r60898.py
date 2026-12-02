"""Edit the exact Highland Driver Command subset through the stock palette and authoring receiver."""

add("HighlandRetainedDriverCommands98.cs")

edit("HighlandRetainedSessionRules98.cs",
    "    internal static bool Editable(SurveyorRule93? rule) => rule?.Kuid is ControlAsset or TimeAsset or WeatherAsset;",
    '''    internal static bool Editable(SurveyorRule93? rule) =>
        rule?.Kuid is ControlAsset or TimeAsset or WeatherAsset or HighlandRetainedDriverCommands98.Asset;''')
edit("HighlandRetainedSessionRules98.cs",
    '''        for (int index = 0; index < before.Length; ++index)
        {''',
    '''        bool commandRule = original.Kuid == HighlandRetainedDriverCommands98.Asset;
        if (commandRule) HighlandRetainedDriverCommands98.Validate(original.Instance, edited.Instance);
        for (int index = 0; index < before.Length; ++index)
        {''')
edit("HighlandRetainedSessionRules98.cs",
    '''            JsonElement value = after[index].Value;
            if (Maximum(original.Kuid, property) is { } maximum)''',
    '''            JsonElement value = after[index].Value;
            if (commandRule && property is ("commands" or "drivercommandrule.modified")) continue;
            if (Maximum(original.Kuid, property) is { } maximum)''')

edit("SurveyorRuleCommands98.cs",
    "    private static void ValidateDriverCommandSoup98(JsonElement before,JsonElement after)",
    "    internal static void ValidateDriverCommandSoup98(JsonElement before,JsonElement after)")
edit("SurveyorRuleCommands98.cs",
    '''        var graph=RequireRuleAdmission93();
        var node=graph.Nodes.Single(row=>row.SourceKey==sourceKey);
        if(SurveyorRuleStructure93.DescribeTemplate98(graph,node).GetProperty("resolvedScriptAsset").GetString()!="-3:10057:0")
            throw new InvalidOperationException("Only Driver Command uses the editable command list.");
        ValidateDriverCommandKeys98(commands);
        var rule=_document.Rules[node.RuntimeIndex];''',
    '''        bool highland = HighlandRetainedSessionRules98.Applies(_document);
        int index;
        if (highland)
        {
            index = Array.FindIndex(_document.Rules, rule => rule.SourceKey == sourceKey && rule.Kuid == HighlandRetainedDriverCommands98.Asset);
            if (index < 0) throw new InvalidOperationException("Select the original Highland Driver Command rule.");
        }
        else
        {
            var graph=RequireRuleAdmission93();
            var node=graph.Nodes.Single(row=>row.SourceKey==sourceKey);
            if(SurveyorRuleStructure93.DescribeTemplate98(graph,node).GetProperty("resolvedScriptAsset").GetString()!="-3:10057:0")
                throw new InvalidOperationException("Only Driver Command uses the editable command list.");
            index = node.RuntimeIndex;
        }
        ValidateDriverCommandKeys98(commands);
        var rule=_document.Rules[index];''')
edit("SurveyorRuleCommands98.cs",
    '''        rules[node.RuntimeIndex]=rule with{Instance=JsonSerializer.SerializeToElement(properties)};
        Commit(_document with{Rules=rules},"Edit available Driver Commands");''',
    '''        rules[index]=rule with{Instance=JsonSerializer.SerializeToElement(properties)};
        if (highland) HighlandRetainedSessionRules98.Validate(rule, rules[index]);
        Commit(_document with{Rules=rules},"Edit available Driver Commands");''')

edit("TrainzLabWindow.SurveyorDriverRule98.cs",
    '''        var used=SurveyorAuthoring93.DecodeDriverCommands98(rule.Instance.GetProperty("commands")).ToList();''',
    '''        if (rule.Kuid == HighlandRetainedDriverCommands98.Asset && HighlandRetainedSessionRules98.Applies(draft.Snapshot()))
        {
            _ = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(Path.Combine(_options.AssetsDir, "ui", HighlandRetainedDriverCommands98.HaltIcon),
                1024 * 1024, HighlandRetainedDriverCommands98.HaltIconSha);
            rows = rows.Where(row => HighlandRetainedDriverCommands98.Contains(row.Key, row.Version))
                .Append(new(HaltTrain98.Asset, 0, HaltTrain98.MenuLabel, HighlandRetainedDriverCommands98.HaltIcon, false))
                .OrderBy(row => row.Title, StringComparer.OrdinalIgnoreCase).ToArray();
            if (rows.Length != HighlandRetainedDriverCommands98.Count ||
                rows.Select(row => row.Key).Distinct(StringComparer.Ordinal).Count() != rows.Length)
                throw new InvalidDataException("The exact Highland Driver Command palette is incomplete.");
        }
        var used=SurveyorAuthoring93.DecodeDriverCommands98(rule.Instance.GetProperty("commands")).ToList();''')
edit("TrainzLabWindow.SurveyorSession98.cs",
    '''                else if (rule.Kuid == HighlandRetainedSessionRules98.WeatherAsset)
                    EditTypedRule(rule, rule.Kuid, "Weather", SessionRulePropertyStrings98("-3:10089:0") ??
                        throw new InvalidDataException("The Weather editor strings are missing."));
                return;''',
    '''                else if (rule.Kuid == HighlandRetainedSessionRules98.WeatherAsset)
                    EditTypedRule(rule, rule.Kuid, "Weather", SessionRulePropertyStrings98("-3:10089:0") ??
                        throw new InvalidDataException("The Weather editor strings are missing."));
                else if (rule.Kuid == HighlandRetainedDriverCommands98.Asset)
                    EditSurveyorDriverCommands98(draft, rule, "Driver Command", SessionRulePropertyStrings98("-3:10057:0") ??
                        throw new InvalidDataException("The Driver Command editor strings are missing."), profile, RestoreProfile);
                return;''')
