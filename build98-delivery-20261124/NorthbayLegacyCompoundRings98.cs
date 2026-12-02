#if TRAINZLAB_SURVEYOR_90S1
using System.Security.Cryptography;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

internal static class NorthbayLegacyCompoundRings98
{
    // The recorded TS10 subclass suffixes count incident TRK span ends,
    // including multi-track boundaries. The original node and span arrays
    // and exact reference counts were compared in r586-northbay-compound-rings-r1.json.
    private static readonly IReadOnlyDictionary<uint, (SurveyorNativeKuid Key, string Suffix)> Proven =
        new Dictionary<uint, (SurveyorNativeKuid, string)>
        {
            [13] = (new(24103, 134295301), "A89CE43524C0FA867645AC99AF302AEF0E5AD043687BB36FED1860CE6825DEF8"),
            [491] = (new(22006, 30501), "9428D6017B8B5E615D8E479101806C5AD7FBAC0863F98FCA49FEF5A92CD06B65"),
            [553] = (new(24157, 134295301), "142213AB9B377BFD03CA3F67C7E004209D2CE75558807245FFA9E3DE6DA83696"),
            [3121] = (new(24156, 100740869), "60450EC5FBE456A2C90BDBB1C7B839CA5CD88784E01819E4EC9AEF66FB08358D"),
            [5292] = (new(27007, 117140), "93F3C498C1530F82EF3CD0202102FF0454476129F560F9AD31119D044AE5C27D"),
            [13798] = (new(38010, 33640960), "ACC310D1965E59F2C491F8BA552AD31D83E13CD554955839FC0BD0932D1DEB0A"),
            [13808] = (new(38010, 33640960), "8A4675A22EA9999C965BCC2EE3A8B0E0CCA7AF3BF8E4CFDA23EC6D2D0F8DCD9B")
        };

    internal static bool Matches(byte[] record, SurveyorNativeKuid key, int offset)
        => NativeBytes.U32(record, 4) == 0x6d494e44 &&
            Proven.TryGetValue(NativeBytes.U32(record, 0), out var proof) && proof.Key == key &&
            Convert.ToHexString(SHA256.HashData(record.AsSpan(offset))) == proof.Suffix;
}
#endif
