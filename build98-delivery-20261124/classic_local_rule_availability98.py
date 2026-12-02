"""Classify installed local-session rules by their existing runtime service owners."""

add("ClassicLocalRuleRequirements98.cs")

edit("CompiledSessionRuntime83.ListResume89.cs",
     """    private static bool IsDirectList89(CompiledSessionRuleInstance83 rule)=>
        rule.ClassName is "OrderedListRule" or "SimultaneousListRule" || AdditionalListKind98(rule.ClassName) is not null;""",
     """    internal static bool HasStandardListHandler89(string className) =>
        className is "OrderedListRule" or "SimultaneousListRule";
    private static bool IsDirectList89(CompiledSessionRuleInstance83 rule) =>
        HasStandardListHandler89(rule.ClassName) || AdditionalListKind98(rule.ClassName) is not null;""")
edit("AuthoredListRuntime98.cs", "private static AuthoredListKind98? AdditionalListKind98", "internal static AuthoredListKind98? AdditionalListKind98")
edit("CompiledSessionRuntime83.Authored.cs", 'if (rule.ClassName == "OrderedListRule" || rule.ClassName == "SimultaneousListRule")',
     "if (HasStandardListHandler89(rule.ClassName))")
edit("CompiledSessionRuntime83.Authored.cs", '''            if (rule.ClassName == "Wait")
            {
                if(TryBeginNativeWaitTime89''', '''            if (HasWaitHandler89(rule.ClassName))
            {
                if(TryBeginNativeWaitTime89''')
edit("CompiledSessionRuntime83.Authored.cs", """    private static bool IsDirectCondition83(string className) => className is""",
     """    internal static bool HasWaitHandler89(string className) => className == "Wait";

    internal static bool IsDirectCondition83(string className) => className is""")
edit("CompiledSessionRuntime83.Authored.cs", """    private void ApplyDirectEffect83(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule, JsonElement properties, double clock)
    {
        CompiledSessionEffectKind83 kind = rule.ClassName switch
        {""", """    internal static CompiledSessionEffectKind83? DirectEffectKind83(string className) => className switch
    {""")
edit("CompiledSessionRuntime83.Authored.cs", """            _ => throw new InvalidDataException("No direct authored class handler: " + rule.ClassName),
        };
        var result = TypedHost83.ApplyAuthoredEffect""", """        _ => null,
    };

    private void ApplyDirectEffect83(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule, JsonElement properties, double clock)
    {
        var kind = DirectEffectKind83(rule.ClassName)
            ?? throw new InvalidDataException("No direct authored class handler: " + rule.ClassName);
        var result = TypedHost83.ApplyAuthoredEffect""")
edit("GslHost.DirectSessionBrowser83.cs", """    public CompiledSessionEffectResult83 ApplyDirectAuthoredBrowser83(CompiledSessionEffectRequest83 request)
    {
        var p=request.Properties;
        if(request.ClassName=="MessagePopupRule")""", """    internal static bool UsesSessionMessage83(string className) => className == "MessagePopupRule";

    public CompiledSessionEffectResult83 ApplyDirectAuthoredBrowser83(CompiledSessionEffectRequest83 request)
    {
        var p=request.Properties;
        if(UsesSessionMessage83(request.ClassName))""")
edit("NativeRouteQuickDriveDefaults115.cs", """    private static Dictionary<string,JsonElement> Properties(string name)""",
     """    internal static bool OwnsService115(string className) => Services.Any(service => service.ClassName == className);

    private static Dictionary<string,JsonElement> Properties(string name)""")

edit("SurveyorGlobalRuleTemplates98.cs", """    internal static HashSet<string> Available(byte[] catalogueBytes)
    {""", """    internal static HashSet<string> AvailableFromCatalogue98(CompiledSessionCatalog83 catalogue)
    {
        static object Binding(CompiledSessionProgram83 program) => new
        {
            program.ProgramKey, program.ScriptClass, program.LibrarySha256, program.ContentSha256, program.UnsupportedCodes,
        };
        return Available(JsonSerializer.SerializeToUtf8Bytes(new
        {
            programs = catalogue.Programs.Select(Binding),
            blockedPrograms = catalogue.BlockedPrograms.Select(Binding),
        }, CompiledSessionCatalog83.JsonOptions));
    }

    internal static HashSet<string> Available(byte[] catalogueBytes)
    {""")

edit("ClassicLocalRules98.cs", '    private const string MessagePopup = "-18:1263:0";\n', "")
edit("ClassicLocalRules98.cs",
     """            graph.Nodes.All(node => node.UserAdded && node.TemplateIndex == -1 && node.GlobalRule98 == MessagePopup);""",
     """            graph.Nodes.All(node => node.UserAdded && node.TemplateIndex == -1 &&
                node.GlobalRule98 is { } template && ClassicLocalRuleRequirements98.HasLocalOwner(template));""")
edit("ClassicLocalRules98.cs", """        var available = new HashSet<string>(StringComparer.Ordinal);
        var template = SurveyorGlobalRuleTemplates98.Descriptor(MessagePopup);
        if (template.Deserialize<CompiledSessionRuleDescriptor83>(Json) is { ProgramKey: { } key } rule &&
            catalogue.ProgramMap.TryGetValue(key, out var program) && program.ContentSha256 == rule.ProgramSha256 &&
            program.LibrarySha256 == rule.LibrarySha256 && program.ScriptClass == rule.ScriptClass &&
            program.UnsupportedCodes.Count == 0)
            available.Add(MessagePopup);""", """        var available = SurveyorGlobalRuleTemplates98.AvailableFromCatalogue98(catalogue);
        available.RemoveWhere(identity => !ClassicLocalRuleRequirements98.HasLocalOwner(identity));""")
edit("ClassicLocalRules98.cs", """        if (document.Rules.Any(rule => new SurveyorMessagePopup98(rule.Instance).Mode != 0) ||
            string.IsNullOrWhiteSpace(document.MessagePopupText98))
            throw new InvalidDataException("Select session text and enter a message in every local Message Popup before driving.");
        var entry = JsonNode.Parse(SurveyorRuleStructure93.ProjectEntry(document).GetRawText())!.AsObject();
        entry["dataSha256"] = save.ManifestSha256;""", """        foreach (var node in graph.Nodes.Where(node =>
            ClassicLocalRuleRequirements98.ForTemplate(node.GlobalRule98!) == ClassicLocalRuleRequirement98.SessionMessage))
        {
            if (new SurveyorMessagePopup98(document.Rules[node.RuntimeIndex].Instance).Mode != 0 ||
                string.IsNullOrWhiteSpace(document.MessagePopupText98))
                throw new InvalidDataException("Select session text and enter a message in every local Message Popup before driving.");
        }
        var entry = JsonNode.Parse(SurveyorRuleStructure93.ProjectEntry(document).GetRawText())!.AsObject();
        var rules = entry["rules"]!.Deserialize<CompiledSessionRuleDescriptor83[]>(Json)!;
        entry["classes"] = JsonSerializer.SerializeToNode(rules.Select(rule => rule.ScriptClass).Distinct(StringComparer.Ordinal), Json);
        entry["programRefs"] = JsonSerializer.SerializeToNode(rules.Select(rule => rule.ProgramKey).OfType<string>().Distinct(StringComparer.Ordinal), Json);
        entry["dataSha256"] = save.ManifestSha256;""")
