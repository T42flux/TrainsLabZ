namespace TrainzLab.Engine;

/// <summary>Optional ROOT save member. Compare with a freshly revalidated registry
/// identity before restoring anything; a serialized block is not admission.</summary>
public sealed record UserSessionSaveIdentity93(int Version,string UserId,string RuntimeSessionId,
    string OverlaySha256,string SourceDataSha256,string CatalogueSha256,string NavigationSha256,
    string PublicationSha256,UserSessionBase93 Base)
{
    public static void RequireMatches(UserSessionSaveIdentity93? saved,UserSessionSaveIdentity93? current)
    {
        if(saved is null&&current is null)return;
        if(saved is null||current is null||saved.Version!=1||saved!=current)
            throw new InvalidDataException("Saved user overlay identity differs from the freshly revalidated session; no state was adopted.");
    }
}
