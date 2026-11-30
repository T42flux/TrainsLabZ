using System.Security.Cryptography;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    // Use the existing pure terrain decoder, under a lock denying replacement
    // between the fresh descriptor pin check and its path-based read.
    public static TerrainData ReadUserBoardTerrain93(string path,string expectedSha256)
    {
        TrainzLab.Engine.UserSessionRegistry93.NoLinks(path);
        using var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(locked.Length>128L*1024*1024||!Convert.ToHexString(SHA256.HashData(locked)).Equals(expectedSha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Original board terrain pin changed.");
        return LoadTerrain(path);
    }
}
