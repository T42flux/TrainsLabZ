"""Read the exact compact World Origin marker found in stock Classic route OBS."""

edit("SurveyorS1Source.cs", """            if (row.Tag == 0x6d4f424a)
            {
                try { position = SurveyorNativeRecords.ReadActorFrame98(_bytes, row).Position; }""",
    """            if (row.Tag is 0x6d4f424a or 0x6d6f6273)
            {
                try { position = SurveyorNativeRecords.ReadActorFrame98(_bytes, row).Position; }""")
