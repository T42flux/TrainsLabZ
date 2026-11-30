namespace TrainzLab.Engine
{
    using System;

    public static class SettingsDialogCompletion136
    {
        public static bool TryComplete(bool accept,ShellSettings pending,ShellSettings? original,
            Action<ShellSettings> apply,Action<ShellSettings> persist,out ShellSettings active,out string error)
        {
            active=accept?pending:original??pending;error="";
            try
            {
                apply(active);
                if(accept)persist(active);
                return true;
            }
            catch(Exception failure)
            {
                // Preserve the open draft on failure. Preview remains separate
                // from durable Apply; Cancel never writes preferences to disk.
                active=pending;error=failure.ToString();
                try{apply(pending);}catch(Exception rollback){error+="\nDraft consumer restoration: "+rollback;}
                return false;
            }
        }
    }
}
