"""Commit a World time draft only when the user accepts a changed time."""

edit("TrainzLabWindow.UiFixBatch98.cs", '''        if (!accept && _environmentTimeBefore98 is { } minutes && _environmentDraft92 is { } draft)
            draft.Minutes = minutes;''', '''        if (_environmentTimeBefore98 is { } minutes && _environmentDraft92 is { } draft)
        {
            if (!accept) draft.Minutes = minutes;
            else if (draft.Minutes != minutes) draft.CalendarChanged = true;
        }''')
edit("TrainzLabWindow.UiFixBatch98.cs", '''        int next = hour * 60 + minute;
        if (next == draft.Minutes) return;
        draft.Minutes = next;
        draft.CalendarChanged = true;''', '''        draft.Minutes = hour * 60 + minute;''')
