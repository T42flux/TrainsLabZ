using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal static class HighlandC41Physics98
{
    internal const string EngineSha = HighlandProfile4Placement98.C41EngineSha;

    // The body's revisionless reference resolves to the explicitly selected
    // revision 1 in the authored Steaming Chips profile dependencies.
    internal static EngineData Load(byte[] engine)
    {
        if (PreparedLocalVehicleStore98.Hash(engine) != EngineSha)
            throw new InvalidDataException("The C-41 steam enginespec differs from the real Steaming Chips dependency.");
        var config = new SurveyorNativeConfig(engine);
        if (config.ReadKuid("kuid") != new SurveyorNativeKuid(51009, 43955u | (1u << 25)) ||
            config.ReadText("kind") != "steam-engine")
            throw new InvalidDataException("Steaming Chips needs the authored C-41 steam engine.");
        return PreparedGarrattSteam98.ReadSteamEngine98(config, "43955:51009", EngineSha, 4);
    }
}
