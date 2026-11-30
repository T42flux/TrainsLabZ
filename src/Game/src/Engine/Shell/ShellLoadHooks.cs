namespace TrainzLab.Engine;

/// <summary>
/// record70 w1-shell prototype: progress + cancellation hook for
/// <see cref="TrainzLab.Assets.AssetLoader"/>. Every asset-contract snapshot
/// (which happens at each decoded phase boundary) reports here, so the hook is
/// a real measured progress source rather than a cosmetic timer. The live v35
/// code never installs a hook, so its behaviour is unchanged.
/// </summary>
public static class ShellLoadHooks
{
    public static volatile Action<string, int>? Progress;
    public static CancellationToken Token;

    private static readonly AsyncLocal<bool> Suppressed98 = new();

    internal static IDisposable SuppressForImport98()
    {
        var scope = new ImportScope98(Suppressed98.Value);
        Suppressed98.Value = true;
        return scope;
    }

    private sealed class ImportScope98(bool previous) : IDisposable
    {
        public void Dispose() => Suppressed98.Value = previous;
    }

    public static void Report(string stage, int value)
    {
        if (Suppressed98.Value) return;
        if (Token.IsCancellationRequested)
            throw new OperationCanceledException("shell-load-cancelled");
        Progress?.Invoke(stage, value);
    }
}
