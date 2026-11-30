namespace TrainzLab.Engine;

internal enum AuthoredListKind98 { Progressive, Random, Reset }

internal interface IAuthoredListState98
{
    int ChildCount { get; }
    int Cursor { get; set; }
    int ProgressMode { get; }
    bool Paused { get; }
    bool Complete { get; }
    void SetPaused(bool paused);
    void SetComplete();
    void ClearCompletion();
    bool ChildComplete(int index);
    bool ChildWasComplete(int index);
    void ResetChild(int index);
    void PauseChild(int index, bool paused);
    int ChooseChild(int count);
}

/// <summary>List callback decisions. The caller owns child lifetimes, messages and saved state.</summary>
internal static class AuthoredListRule98
{
    internal static int AdvanceProgressMode(int mode) => (mode + 1) % 3;

    internal static void Pause(AuthoredListKind98 kind, IAuthoredListState98 state, bool paused)
    {
        if (state.Paused == paused)
            return;

        state.SetPaused(paused);
        if (kind == AuthoredListKind98.Progressive)
        {
            PauseProgressive(state, paused);
            return;
        }

        if (paused)
        {
            for (int index = 0; index < state.ChildCount; index++)
                state.PauseChild(index, true);
            return;
        }

        ResetChildren(state);
        if (kind == AuthoredListKind98.Reset)
            for (int index = 0; index < state.ChildCount; index++)
                state.PauseChild(index, false);
        UpdateChildren(kind, state);
    }

    internal static void Reset(AuthoredListKind98 kind, IAuthoredListState98 state)
    {
        state.ClearCompletion();
        if (kind == AuthoredListKind98.Random)
            state.Cursor = -1;
        else
            ResetChildren(state);
    }

    internal static void UpdateChildren(AuthoredListKind98 kind, IAuthoredListState98 state)
    {
        if (kind == AuthoredListKind98.Progressive)
        {
            int cursor = state.Cursor;
            if (cursor >= 0 && cursor < state.ChildCount && state.ChildComplete(cursor))
            {
                state.PauseChild(cursor, true);
                state.Cursor = cursor + 1;
                state.SetComplete();
            }
            return;
        }

        if (state.Complete)
            return;

        if (kind == AuthoredListKind98.Random)
        {
            UpdateRandom(state);
            return;
        }

        for (int index = 0; index < state.ChildCount; index++)
        {
            if (state.ChildComplete(index))
                state.ResetChild(index);
            state.PauseChild(index, false);
        }
    }

    private static void PauseProgressive(IAuthoredListState98 state, bool paused)
    {
        int cursor = state.Cursor;
        if (cursor >= 0 && cursor < state.ChildCount)
        {
            if (!paused)
            {
                state.ResetChild(cursor);
                state.PauseChild(cursor, false);
            }
            else if (state.ChildComplete(cursor))
            {
                state.SetComplete();
            }
            return;
        }

        if (!paused)
            return;

        switch (state.ProgressMode)
        {
            case 0:
                state.Cursor = 0;
                ResetChildren(state);
                break;
            case 1 when state.ChildCount > 0:
                state.Cursor = state.ChildCount - 1;
                state.ResetChild(state.Cursor);
                break;
            case 2:
                state.SetComplete();
                break;
        }
    }

    private static void UpdateRandom(IAuthoredListState98 state)
    {
        if (state.ChildCount == 0)
            return;

        int cursor = state.Cursor;
        if (cursor < 0)
        {
            cursor = state.ChooseChild(state.ChildCount);
            if ((uint)cursor >= (uint)state.ChildCount)
                throw new InvalidDataException("Random list selected a missing child.");
            state.Cursor = cursor;
            state.PauseChild(cursor, false);
        }
        else if (cursor < state.ChildCount && !state.ChildWasComplete(cursor))
        {
            state.PauseChild(cursor, true);
            state.SetComplete();
        }
    }

    private static void ResetChildren(IAuthoredListState98 state)
    {
        for (int index = 0; index < state.ChildCount; index++)
            state.ResetChild(index);
    }
}
