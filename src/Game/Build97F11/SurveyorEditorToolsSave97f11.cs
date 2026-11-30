#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    private long _publishedToolsRevision97f11;
    internal bool HasUnpublishedEditorTools97f11 => Extras96.Revision != _publishedToolsRevision97f11;
    private JsonElement? _loadedTools97f11;
    private string? _legacyToolsEnvelope97f11;

    internal void BindEditorTools97f11(string? envelope, byte[]? originalRouteObs = null, string? originalProfileObs = null)
    {
        _legacyToolsEnvelope97f11 = envelope;
        RefreshEditorTools97f11(force: true);
        BindLegacyCameraMirrors98(originalRouteObs, originalProfileObs);
    }

    internal void PublishEditorTools97f11(SurveyorProperties93? routeProperties = null)
    {
        if (routeProperties is null && _publishedToolsRevision97f11 == Extras96.Revision) return;
        PublishEditorToolsSnapshot97f11(Extras96, routeProperties);
    }

    private void CommitCameraRulerEdit96(Action<SurveyorExtras96> edit)
    {
        var candidate = Extras96.CopyCameraRulerEdit96();
        edit(candidate);
        candidate.Touch();
        PublishEditorToolsSnapshot97f11(candidate, null);
        Extras96 = candidate;
    }

    internal void CommitToolNames98(Action<Dictionary<string, string>> edit, SurveyorProperties93? routeProperties = null,
        SurveyorProperties93? sessionProperties = null)
    {
        var candidate = Extras96.CopyCameraRulerEdit96();
        edit(candidate.Names);
        if (routeProperties is null && sessionProperties is null && candidate.Names.Count == Extras96.Names.Count && candidate.Names.All(pair =>
            Extras96.Names.TryGetValue(pair.Key, out var previous) && previous == pair.Value)) return;
        candidate.Touch();
        PublishEditorToolsSnapshot97f11(candidate, routeProperties, sessionProperties);
        Extras96 = candidate;
    }

    internal void ApplyEnvironmentTools98(Action<Dictionary<string, string>> edit)
    {
        var candidate = Extras96.CopyCameraRulerEdit96();
        edit(candidate.Names);
        bool changed = candidate.Names.Count != Extras96.Names.Count || candidate.Names.Any(pair =>
            !Extras96.Names.TryGetValue(pair.Key, out var previous) || previous != pair.Value);
        _editor.Authoring93.ApplyEnvironmentPreview(changed ? JsonSerializer.SerializeToElement(candidate) : null);
        if (!changed) return;
        candidate.Touch();
        Extras96 = candidate;
        _publishedToolsRevision97f11 = candidate.Revision;
        _loadedTools97f11 = _editor.Authoring93.ToolExtras97f11;
    }

    private void PublishEditorToolsSnapshot97f11(SurveyorExtras96 candidate, SurveyorProperties93? routeProperties,
        SurveyorProperties93? sessionProperties = null)
    {
        _editor.Authoring93.CommitEditorTools97f11(JsonSerializer.SerializeToElement(candidate), routeProperties, sessionProperties);
        _publishedToolsRevision97f11 = candidate.Revision;
        _loadedTools97f11 = _editor.Authoring93.ToolExtras97f11;
    }

    internal void RefreshEditorTools97f11(bool force = false)
    {
        var current = _editor.Authoring93.ToolExtras97f11;
        if (!force && Nullable.Equals(current, _loadedTools97f11)) return;
        Extras96 = current?.Deserialize<SurveyorExtras96>() ?? SurveyorExtras96.Load(_legacyToolsEnvelope97f11);
        _loadedTools97f11 = current;
        _publishedToolsRevision97f11 = Extras96.Revision;
    }
}
#endif
