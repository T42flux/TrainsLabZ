namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    public bool? ReadTutorialCompletion93(string sessionId)
    {
        if (directAchievements83 is not { } owner || owner.Store.Deferred ||
            compiledSessions83?.Catalog.SessionMap.TryGetValue(sessionId, out var entry) != true) return null;
        try { return TutorialCompletion93.ReadValues(owner.Store.Values(), entry.Kuid); }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { return null; }
    }
}
