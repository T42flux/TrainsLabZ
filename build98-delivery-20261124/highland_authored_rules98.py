"""Authenticate the original Highland Time, Weather and packed Control Type sources."""

add("HighlandAuthoredRules98.cs")

edit("AuthoredListRuntime98.cs",
    '''        => HasAdditionalListSource98(descriptor) ||''',
    '''        => HighlandAuthoredRules98.SourceRule(descriptor) || HasAdditionalListSource98(descriptor) ||''')
edit("CompiledSessionRuntime83.Authored.cs",
    '''    internal static bool HasDirectNativeRule98(string className, string? librarySha256) =>
        (NavigationRules98.Owns(className)''',
    '''    internal static bool HasDirectNativeRule98(string className, string? librarySha256) =>
        HighlandAuthoredRules98.SourceLibrary(className, librarySha256) ||
        (NavigationRules98.Owns(className)''')
edit("CompiledSessionRuntime83.Authored.cs",
    '''        if (descriptor.ProgramKey is null && !HasDirectNativeRule98(descriptor.ScriptClass, descriptor.LibrarySha256))''',
    '''        bool highlandSource = HighlandAuthoredRules98.SourceRule(descriptor);
        if (HighlandAuthoredRules98.SourceLibrary(descriptor.ScriptClass, descriptor.LibrarySha256) &&
            (!highlandSource || descriptor.ProgramKey is not null || descriptor.ProgramSha256 is not null))
            throw new InvalidDataException("The original Highland rule requires its exact typed source binding.");
        if (descriptor.ProgramKey is null && !HasDirectNativeRule98(descriptor.ScriptClass, descriptor.LibrarySha256))''')
edit("CompiledSessionRuntime83.Authored.cs",
    '''            ProgramSha256 = descriptor.ProgramSha256 ?? contract.LibrarySha256, Method = contract.ActivationMethod,''',
    '''            ProgramSha256 = highlandSource ? descriptor.LibrarySha256! : descriptor.ProgramSha256 ?? contract.LibrarySha256,
            Method = contract.ActivationMethod,''')
edit("CompiledSessionRuntime83.Authored.cs",
    '''            // This rule posts completion before the original world setter.
            if (rule.ClassName == SessionModeRules98.RealismClass)''',
    '''            // The exact Highland Time and Rate source also completes before its setters.
            if (rule.ClassName == SessionModeRules98.RealismClass ||
                (rule.ClassName == HighlandAuthoredRules98.TimeClass && rule.ProgramSha256 == HighlandAuthoredRules98.TimeSha))''')
edit("CompiledAuthoredSessionServices83.cs",
    '''    JsonElement Properties, CompiledSessionEffectKind83 Kind, SourceCameraCall89? CameraCall = null);''',
    '''    JsonElement Properties, CompiledSessionEffectKind83 Kind, SourceCameraCall89? CameraCall = null)
{
    internal string? SourceProgramSha25698 { get; init; }
}''')
edit("CompiledSessionRuntime83.Authored.cs",
    '''        var result = TypedHost83.ApplyAuthoredEffect(new(session.Id, rule.RuleIndex, rule.ClassName, rule.Method, properties, kind));''',
    '''        var result = TypedHost83.ApplyAuthoredEffect(new(session.Id, rule.RuleIndex, rule.ClassName, rule.Method, properties, kind)
            { SourceProgramSha25698 = rule.ProgramSha256 });''')
edit("GslHost.CompiledAuthoredSessionServices83.cs",
    '''                setter("world-time", JsonSerializer.SerializeToElement(new { value = (float)fraction }));''',
    '''                float value = request.SourceProgramSha25698 == HighlandAuthoredRules98.TimeSha
                    ? HighlandAuthoredRules98.TimeFraction(checked((int)hour), checked((int)minutes))
                    : (float)fraction;
                setter("world-time", JsonSerializer.SerializeToElement(new { value }));''')
