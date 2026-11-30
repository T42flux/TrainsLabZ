namespace TrainzLab.Engine;

/// <summary>0x580390..0x580440. Raw scalar history stores precede member
/// flag resets, directional queries, contact production and notifications.
/// The query and contact owners can read/mutate the same manager state.</summary>
public static class NativeManagerLimitCycle
{
    public static void Update<T>(NativeManagerState state, IEnumerable<T> members,
        Action<T, byte> rearFlag, Action<T, byte> frontFlag,
        Action<bool> scan, Action produceContacts, Action publishContacts)
    {
        uint oldA = state.CurrentWord288, oldB = state.CurrentWord290;
        state.CurrentWord288 = 0;
        state.CurrentWord290 = 0;
        state.PreviousWord28c = oldA;
        state.PreviousWord294 = oldB;
        foreach (T member in members)
        { rearFlag(member, 0); frontFlag(member, 0); }
        scan(true);
        scan(false);
        produceContacts();
        publishContacts();
    }
}
