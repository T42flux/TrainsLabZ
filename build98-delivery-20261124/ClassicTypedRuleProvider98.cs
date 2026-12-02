namespace TrainzLab.Engine;

/// <summary>An exact compiled source provider for a typed rule receiver.</summary>
public sealed class ClassicTypedRuleProvider98
{
    public string ScriptAsset { get; init; } = "";
    public string BaselineLibrarySha256 { get; init; } = "";
    public byte[] BaselineLibrary { get; init; } = [];
    public byte[] OriginalLibrary { get; init; } = [];
    public Dictionary<string, string> ExtraConstantMethods { get; init; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> OriginalCompiler { get; init; } = new(StringComparer.Ordinal);

    internal bool Matches(CompiledSessionProgram83 program)
    {
        if (OriginalLibrary is not { Length: > 0 and <= 1024 * 1024 } ||
            BaselineLibrary is not { Length: > 0 and <= 1024 * 1024 } ||
            program.ProgramKey != "typed-provider:" + ScriptAsset + ":" + program.LibrarySha256 ||
            NativeDomainBytes93.Hash(OriginalLibrary) != program.LibrarySha256 ||
            NativeDomainBytes93.Hash(BaselineLibrary) != BaselineLibrarySha256 ||
            program.Methods.Count != 0 || program.UnsupportedCodes.Count != 0 ||
            OriginalCompiler is not { Count: 3 } || !HasOriginalHash("sourceSha256") ||
            !HasOriginalHash("configSha256") || !HasOriginalHash("archiveSha256") ||
            !CompiledSessionRuntime83.HasDirectNativeRule98(program.ScriptClass, BaselineLibrarySha256))
            return false;

        // The typed WorkTable receiver uses all stock operations. The original
        // extension supplies no child relationship icon and this rule owns no children.
        const string signature = "$string@WorkTable::GetChildRelationshipIcon(ScenarioBehavior)";
        return program.ScriptClass == InputTableRule98.Class && program.LibraryScript == "worktable.gs" &&
               InputTableRule98.IsRevision(ScriptAsset) && ScriptAsset != InputTableRule98.Asset &&
               ExtraConstantMethods is { Count: 1 } &&
               ExtraConstantMethods.TryGetValue(signature, out var icon) && icon == "none" &&
               ClassicRuleByteContract98.Extends(BaselineLibrary, OriginalLibrary, program.LibraryScript,
                   InputTableRule98.Class, signature, icon);
    }

    private bool HasOriginalHash(string name) =>
        OriginalCompiler.TryGetValue(name, out string? value) && value is { Length: 64 } && value.All(Uri.IsHexDigit);

    internal bool Binds(CompiledSessionProgram83 program, CompiledSessionRuleDescriptor83 rule) =>
        ScriptAsset == rule.ResolvedScriptAsset && program.ScriptClass == rule.ScriptClass &&
        program.LibrarySha256 == rule.LibrarySha256 && program.ContentSha256 == rule.ProgramSha256 &&
        program.LibraryScript == rule.LibraryScript && rule.Children.Count == 0;

    internal static bool RequiredFor(CompiledSessionRuleDescriptor83 rule) =>
        rule.ScriptClass == InputTableRule98.Class &&
        (rule.ResolvedScriptAsset is not (InputTableRule98.Asset or InputTableRule98.LegacyAsset) ||
         !CompiledSessionRuntime83.HasDirectNativeRule98(rule.ScriptClass, rule.LibrarySha256));
}
