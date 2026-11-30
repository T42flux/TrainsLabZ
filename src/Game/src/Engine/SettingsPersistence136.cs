namespace TrainzLab.Engine
{
    using System;

    /// <summary>Preview may affect real in-process consumers but a pending
    /// settings dialog must not overwrite durable preferences before Apply.</summary>
    public static class SettingsPersistence136
    {
        public static bool PersistPreview(ShellSettings settings,bool nativeDialogPending,bool driverDialogPending,Action<ShellSettings> persist)
        {
            ArgumentNullException.ThrowIfNull(settings);ArgumentNullException.ThrowIfNull(persist);
            if(nativeDialogPending||driverDialogPending)return false;
            persist(settings);return true;
        }
    }
}
