namespace TrainzLab.Engine;

/// <summary>The cached-limit update within original 0x56d468, beginning at
/// 0x56d8f4. Track-object query, flag production and car order are owning
/// services. This component consumes their results; it does not identify a
/// blocking object from appearance or replace the original traversal query.</summary>
public static class NativeMovementLimitProducer
{
    /// <summary>The query selects the first car for tip 1, the last for tip 0.
    /// Its physical rear limit is used when that car's control direction equals
    /// the query tip. Supply the chosen car's limits, not the lead's limits.</summary>
    public static bool Consider(NativeMovementLimits limits, float distance,
        ulong objectFlags, float objectSpeed, bool queryTip, bool controlDirection)
    {
        if (!(distance < 30f && distance > -2f) || (objectFlags & 0x8000) == 0)
            return false;
        bool rear = queryTip == controlDirection;
        bool enabled = rear ? limits.RearEnabled : limits.FrontEnabled;
        double remaining = rear ? limits.RearRemaining : limits.FrontRemaining;
        if (enabled && remaining <= (double)distance) return false;

        // Original VFP subtraction rounds to binary32 before widening to double.
        double replacement = distance - 1.2f;
        if (rear)
        {
            limits.RearEnabled = true;
            limits.RearRemaining = replacement;
            limits.RearSpeed = objectSpeed;
        }
        else
        {
            limits.FrontEnabled = true;
            limits.FrontRemaining = replacement;
            limits.FrontSpeed = objectSpeed;
        }
        return true;
    }
}
