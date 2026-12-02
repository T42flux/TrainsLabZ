"""Bind exact compiled Classic source revisions to implemented typed receivers."""

add("ClassicTypedRuleProvider98.cs")
add("ClassicRuleByteContract98.cs")

edit("CompiledSessionRuntime83.cs", '''    public string? Container { get; init; }
    public string ContentSha256 { get; init; } = "";''', '''    public string? Container { get; init; }
    public ClassicTypedRuleProvider98? TypedProvider { get; init; }
    public string ContentSha256 { get; init; } = "";''')
edit("CompiledSessionRuntime83.cs", '''            if (program.ContentSha256.Length != 64)
                errors.Add("program hash length " + program.ProgramKey);''', '''            if (program.ContentSha256.Length != 64)
                errors.Add("program hash length " + program.ProgramKey);
            if (program.TypedProvider is { } provider && !provider.Matches(program))
                errors.Add("invalid exact typed source provider " + program.ProgramKey);''')
edit("CompiledSessionRuntime83.cs", '''                if (rule.ProgramKey is not null && !programKeys.Contains(rule.ProgramKey))
                    errors.Add(session.SessionId + ": missing program " + rule.ProgramKey);''', '''                if (rule.ProgramKey is not null && !programKeys.Contains(rule.ProgramKey))
                    errors.Add(session.SessionId + ": missing program " + rule.ProgramKey);
                if (ClassicTypedRuleProvider98.RequiredFor(rule))
                {
                    var provider = Programs.FirstOrDefault(program => program.ProgramKey == rule.ProgramKey);
                    if (provider?.TypedProvider is not { } typedSource || !typedSource.Binds(provider, rule))
                        errors.Add(session.SessionId + ": missing exact typed source binding for rule " + rule.RuleIndex);
                }''')
edit("CompiledSessionRuntime83.Authored.cs", '''        if (descriptor.ProgramKey is null && !HasDirectNativeRule98(descriptor.ScriptClass, descriptor.LibrarySha256))''', '''        if (descriptor.ScriptClass == InputTableRule98.Class &&
            ClassicTypedRuleProvider98.RequiredFor(descriptor) &&
            (descriptor.ProgramKey is not { } providerKey || !Catalog.ProgramMap.TryGetValue(providerKey, out var provider) ||
             provider.TypedProvider is not { } typedSource || !typedSource.Matches(provider) || !typedSource.Binds(provider, descriptor)))
            throw new InvalidDataException("InputTable requires its exact verified source provider.");
        if (descriptor.ProgramKey is null && !HasDirectNativeRule98(descriptor.ScriptClass, descriptor.LibrarySha256))''')

edit("InputTableRule98.cs", "using System.Text.Json;", "using System.Globalization;\nusing System.Text.Json;")
edit("InputTableRule98.cs", '''    internal static JsonElement Fresh()''', '''    internal static bool IsRevision(string? asset) =>
        asset is not null && asset.StartsWith(LegacyAsset + ":", StringComparison.Ordinal) &&
        int.TryParse(asset.AsSpan(LegacyAsset.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int version) &&
        version is >= 0 and < 127 && asset == LegacyAsset + ":" + version.ToString(CultureInfo.InvariantCulture);

    internal static JsonElement Fresh()''')

edit("GslHost.InProcessExtraMenus99.cs", '''rule.ResolvedScriptAsset is InputTableRule98.LegacyAsset or InputTableRule98.Asset''',
     '''rule.ResolvedScriptAsset == InputTableRule98.LegacyAsset || InputTableRule98.IsRevision(rule.ResolvedScriptAsset)''')
edit("SurveyorCameraEdit98.cs", '''if (identity == InputTableRule98.Asset)''', '''if (InputTableRule98.IsRevision(identity))''')
edit("SurveyorAuthoring93.cs", '''if (navigationAsset==InputTableRule98.Asset)''', '''if (InputTableRule98.IsRevision(navigationAsset))''')
edit("TrainzLabWindow.SurveyorSession98.cs", '''                if (key==InputTableRule98.Asset)
                {
                    EditInputTable98(draft,rule,visual.Title,profile,RestoreProfile);
                    return;
                }''', '''                if (InputTableRule98.IsRevision(key))
                {
                    EditInputTable98(draft,rule,key!,visual.Title,profile,RestoreProfile);
                    return;
                }''')
edit("SurveyorInputTable98.cs", '''internal void SetInputTable98(SurveyorRule93 rule, IReadOnlyList<string> rows)''',
     '''internal void SetInputTable98(SurveyorRule93 rule, string identity, IReadOnlyList<string> rows)''')
edit("SurveyorInputTable98.cs", '''SetTypedRuleInstance98(rule.SourceKey,InputTableRule98.Asset,JsonSerializer.SerializeToElement(data));''',
     '''SetTypedRuleInstance98(rule.SourceKey,identity,JsonSerializer.SerializeToElement(data));''')
edit("SurveyorInputTable98.cs", '''SurveyorRule93 rule, string title, SvDialog96 profile, Action restore)''',
     '''SurveyorRule93 rule, string identity, string title, SvDialog96 profile, Action restore)''')
edit("SurveyorInputTable98.cs", '''draft.SetInputTable98(rule,rows);''', '''draft.SetInputTable98(rule,identity,rows);''')
