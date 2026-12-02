"""Render Northbay's reviewed names without changing the rule document schema."""

edit("NorthbayFirstSaveEditor98.cs", '''        internal static SurveyorAuthoringDocument93 Authoring(NorthbayFirstSaveState98 source,''', '''        internal static string RuleTitle(string kuid) => kuid switch
        {
            "-25:1580:127" => "Driver Setup",
            "-25:1585:127" => "Driver Command",
            "60850:89003:1" => "Clean Up Derailed Trains",
            "401543:3203:1" => "Interlocking Tower Path Selection UI",
            _ => "<kuid:" + kuid + ">",
        };

        internal static SurveyorAuthoringDocument93 Authoring(NorthbayFirstSaveState98 source,''')
edit("NorthbayFirstSaveEditor98.cs", '''                (string script, string title) = rule.Kuid switch
                {
                    "-25:1580:127" => ("DriverSetupRule", "Driver Setup"),
                    "-25:1585:127" => ("DriverCommandRule", "Driver Command"),
                    "60850:89003:1" => ("CleanUpDerailedTrains", "Clean Up Derailed Trains"),
                    "401543:3203:1" => (string.Empty, "Interlocking Tower Path Selection UI"),
                    _ => (string.Empty, "<kuid:" + rule.Kuid + ">"),
                };
                return new SurveyorRule93(rule.Id.ToString(CultureInfo.InvariantCulture), script, rule.Kuid,
                    rule.Properties, rule.SourceOffset, rule.Id, title);''', '''                string script = rule.Kuid switch
                {
                    "-25:1580:127" => "DriverSetupRule",
                    "-25:1585:127" => "DriverCommandRule",
                    "60850:89003:1" => "CleanUpDerailedTrains",
                    _ => string.Empty,
                };
                return new SurveyorRule93(rule.Id.ToString(CultureInfo.InvariantCulture), script, rule.Kuid,
                    rule.Properties, rule.SourceOffset, rule.Id);''')
edit("TrainzLabWindow.SurveyorSession98.cs", '''        var retainedRules = editor.HighlandRetainedRuleRows98;
        if (retainedRules is null) desktop.BindAuthoringRuleMetadata93();''', '''        var retainedRules = editor.HighlandRetainedRuleRows98;
        bool northbayFirstSave = _scene?.Assets.NorthbayFirstSave98 is not null;
        if (retainedRules is null && !northbayFirstSave) desktop.BindAuthoringRuleMetadata93();''')
edit("TrainzLabWindow.SurveyorSession98.cs", '''                string label = _scene?.Assets.NorthbayFirstSave98 is not null
                    ? rule.SessionDisplayLabel98 ?? rule.Script : rule.Script;''', '''                string label = northbayFirstSave ? NorthbayFirstSaveEditor98.RuleTitle(rule.Kuid) : rule.Script;''')
