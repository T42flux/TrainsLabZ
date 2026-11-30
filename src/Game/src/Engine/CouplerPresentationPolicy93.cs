namespace TrainzLab.Engine;

internal static class CouplerPresentationPolicy93
{
    internal static bool Visible(bool map)=>!map;
    internal static bool Interactive(bool map,bool manualMode,bool queuedCommand)
        =>!map&&(manualMode||queuedCommand);
    internal static bool SettleAfterTap(bool queuedCommand)=>!queuedCommand;
}
