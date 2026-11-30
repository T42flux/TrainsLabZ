using System;
using System.Collections.Generic;
using System.Linq;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Transaction over the EXISTING help owner's dismissed IDs. Persistence
/// may refuse without throwing; confirmation is required before reporting success.</summary>
public static class SurveyorHelpReset93
{
    public static void Apply(ISet<string> actualDismissed,Action persistActualOwner,Func<bool> confirmPersistence)
    {
        ArgumentNullException.ThrowIfNull(actualDismissed);ArgumentNullException.ThrowIfNull(persistActualOwner);ArgumentNullException.ThrowIfNull(confirmPersistence);
        string[] before=actualDismissed.ToArray();actualDismissed.Clear();
        try
        {
            persistActualOwner();
            if(!confirmPersistence())throw new InvalidOperationException("Actual help preference owner refused persistence; dismissed help is preserved.");
        }
        catch
        {
            actualDismissed.Clear();foreach(string id in before)actualDismissed.Add(id);throw;
        }
    }
}
