"""Edit the exact retained Highland Control Type, Time and Rate and Weather instances."""

add("HighlandRetainedSessionRules98.cs")

edit("SurveyorAuthoring93.cs",
     '''                string script=rule.TryGetProperty("script",out var s)?s.GetString()??"":"";''',
     '''                string script=rule.TryGetProperty("script",out var s)?s.GetString()??"":"";
                if (script.Length == 0 && HighlandRetainedSessionRules98.Matches(routeId, profileId, sourceSha256))
                    script = rule.GetProperty("scriptClass").GetString() ?? throw new InvalidDataException("Missing original Highland rule class.");''')
edit("SurveyorAuthoring93.cs",
     '''        rules[index]=rule with{Instance=JsonSerializer.SerializeToElement(properties)};
        Commit(_document with{Rules=rules},"Edit source rule property");''',
     '''        rules[index]=rule with{Instance=JsonSerializer.SerializeToElement(properties)};
        if (HighlandRetainedSessionRules98.Applies(_document))
            HighlandRetainedSessionRules98.Validate(rule, rules[index]);
        Commit(_document with{Rules=rules},"Edit source rule property");''')
edit("SurveyorAuthoring93.cs",
     '''            var before=sourceRule.Instance.EnumerateObject().ToArray();var after=rule.Instance.EnumerateObject().ToArray();''',
     '''            if (HighlandRetainedSessionRules98.Applies(actual))
            {
                HighlandRetainedSessionRules98.Validate(sourceRule, rule);
                continue;
            }
            var before=sourceRule.Instance.EnumerateObject().ToArray();var after=rule.Instance.EnumerateObject().ToArray();''')

edit("SurveyorRuleStructure93.cs",
     '''        Commit(draft.Snapshot(),"Edit session");
    }
    public string AddRuleFromAdmittedTemplate93''',
     '''        var next = draft.Snapshot();
        if (HighlandRetainedSessionRules98.Applies(_document))
            ValidateSourceRules(next, _document);
        Commit(next,"Edit session");
    }
    public string AddRuleFromAdmittedTemplate93''')

edit("TrainzLabWindow.SurveyorSession98.cs",
     '''        "-3:10089:0" =>
        [''',
     '''        "-3:10089:0" or HighlandRetainedSessionRules98.WeatherAsset =>
        [''')
edit("TrainzLabWindow.SurveyorSession98.cs",
     '''        "-3:10113:0" =>
        [''',
     '''        "-3:10113:0" or HighlandRetainedSessionRules98.TimeAsset =>
        [''')
edit("TrainzLabWindow.SurveyorSession98.cs",
     '''            page.RuleBlackText98=identity is "-3:10089:0" or "-16:10212:0" or "-16:2033:0" or "-3:10299:0" or "-18:1201:0";''',
     '''            page.RuleBlackText98=identity is "-3:10089:0" or HighlandRetainedSessionRules98.WeatherAsset or "-16:10212:0" or
                "-16:2033:0" or "-3:10299:0" or "-18:1201:0";''')
edit("TrainzLabWindow.SurveyorSession98.cs",
     '''                    "-3:10089:0" => [Weather("description_text","type")],
                    "-3:10113:0" => [Clock("description")],''',
     '''                    "-3:10089:0" or HighlandRetainedSessionRules98.WeatherAsset => [Weather("description_text","type")],
                    "-3:10113:0" or HighlandRetainedSessionRules98.TimeAsset => [Clock("description")],''')
edit("TrainzLabWindow.SurveyorSession98.cs",
     '''            selected=draft.Snapshot().Rules[visible[row].Index].SourceKey;
        };''',
     '''            var rule = draft.Snapshot().Rules[visible[row].Index];
            selected = rule.SourceKey;
            if (retainedRules is not null)
            {
                if (HighlandRetainedSessionRules98.Editable(rule)) profile.Hidden.Remove("BEDT");
                else profile.Hidden.Add("BEDT");
            }
        };''')
edit("TrainzLabWindow.SurveyorSession98.cs",
     '''            if(rule is null)return;
            if(document.RuleGraph is { } graph&&SelectedNode(graph) is { } node&&''',
     '''            if(rule is null)return;
            if (retainedRules is not null)
            {
                if (rule.Kuid == HighlandRetainedSessionRules98.ControlAsset)
                    EditSurveyorSessionMode98(draft, rule, "Control Type", true, profile, RestoreProfile,
                        (caption, options, accept, resume, initial) => Choose(caption, options, accept, resume, initial));
                else if (rule.Kuid == HighlandRetainedSessionRules98.TimeAsset)
                    EditTypedRule(rule, rule.Kuid, "Time and Rate", SessionRulePropertyStrings98("-3:10113:0") ??
                        throw new InvalidDataException("The Time and Rate editor strings are missing."));
                else if (rule.Kuid == HighlandRetainedSessionRules98.WeatherAsset)
                    EditTypedRule(rule, rule.Kuid, "Weather", SessionRulePropertyStrings98("-3:10089:0") ??
                        throw new InvalidDataException("The Weather editor strings are missing."));
                return;
            }
            if(document.RuleGraph is { } graph&&SelectedNode(graph) is { } node&&''')
