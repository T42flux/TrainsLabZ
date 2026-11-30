namespace TrainzLab.Engine;

/// <summary>User-owned storage namespace using the actual achievement owner/schema
/// and original issuer tokens. This is not a fake KUID or a stock progress latch.</summary>
public sealed class UserSessionProgressScope93
{
    public string Namespace { get; }
    public string LedgerPath { get; }
    public string StockLedgerPath { get; }
    private readonly string baseProfileKuid;
    internal UserSessionProgressScope93(OpenedUserSession93 session,string stockLedgerPath)
    {
        Namespace=session.Prepared.RuntimeSessionId;
        baseProfileKuid=session.Prepared.Base.NativeProfileKuid;
        LedgerPath=Path.Combine(session.RegistryRoot,"progress",session.Prepared.UserId,"achievements.json");
        StockLedgerPath=Path.GetFullPath(stockLedgerPath);
        if(UserSessionRegistry93.Within(session.RegistryRoot,StockLedgerPath)||
            string.Equals(LedgerPath,StockLedgerPath,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Stock achievements must remain outside the user registry namespace.");
        UserSessionRegistry93.NoLinks(LedgerPath);
    }
    public Func<string,bool?> TutorialSnapshot()
        =>TutorialCompletion93.SnapshotUser93(this,baseProfileKuid);
    internal void RequireStockOwner(string? actualStockPath,string runtimeSessionId)
    {
        if(actualStockPath is null||runtimeSessionId!=Namespace||
            !string.Equals(Path.GetFullPath(actualStockPath),StockLedgerPath,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("User progress isolation does not match this host's actual stock owner.");
        UserSessionRegistry93.NoLinks(LedgerPath);
    }
}
