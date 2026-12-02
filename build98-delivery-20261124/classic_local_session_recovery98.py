"""Keep Classic local session drafts in their own existing Surveyor autosave cohort."""

edit("SurveyorAutosave93.cs",
    "public sealed record SurveyorRecoveryContext93(string RouteId,string SessionId,string SourceSha256)",
    """public sealed record SurveyorRecoveryContext93(string RouteId,string SessionId,string SourceSha256,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? ClassicLocalSessionId98=null)""")
edit("SurveyorAutosave93.cs",
    "    public string Key=>SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(new[]{RouteId,SessionId,SourceSha256}));",
    """    public string Key=>SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(
        ClassicLocalSessionId98 is { } id ? new[]{RouteId,SessionId,SourceSha256,id} : new[]{RouteId,SessionId,SourceSha256}));""")
edit("SurveyorAutosave93.cs",
    "document.SourceSha256!=SourceSha256)throw new InvalidDataException(\"Recovery belongs to a different original route/session/source.\");",
    """document.SourceSha256!=SourceSha256||
        document.ClassicLocalSessionId98!=ClassicLocalSessionId98)throw new InvalidDataException("Recovery belongs to a different route or session.");""")
edit("TrainzLabWindow.SurveyorEditorSettings93.cs",
    "new SurveyorRecoveryContext93(document.RouteId,document.SessionId,document.SourceSha256);",
    "new SurveyorRecoveryContext93(document.RouteId,document.SessionId,document.SourceSha256,document.ClassicLocalSessionId98);")
