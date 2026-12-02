"""Recheck the pinned map envelope separately from the newly derived local session at editor adoption."""

edit("TrainzLabWindow.SurveyorSavedContext22.cs",
'''    private SurveyorSavedContext22 ResolveSurveyorSavedContextWithCheckpoint98(string directory, bool? sessionScope,''',
'''    private static SurveyorAuthoringDocument93 ApplyClassicSessionDraft98(
        SurveyorAuthoringDocument93 route, SurveyorAuthoringDocument93 draft) => route with
    {
        ClassicLocalSessionId98 = draft.ClassicLocalSessionId98,
        SessionProperties = draft.SessionProperties,
        Rules = draft.Rules,
        RuleGraph = draft.Rules.Length == 0 ? null : draft.RuleGraph,
        MessagePopupText98 = draft.Rules.Length == 0 ? null : draft.MessagePopupText98
    };

    private SurveyorSavedContext22 ResolveSurveyorSavedContextWithCheckpoint98(string directory, bool? sessionScope,''')

edit("TrainzLabWindow.SurveyorSavedContext22.cs",
'''            authoring93 = route with
            {
                ClassicLocalSessionId98 = draft.ClassicLocalSessionId98,
                SessionProperties = draft.SessionProperties,
                Rules = draft.Rules,
                RuleGraph = draft.Rules.Length == 0 ? null : draft.RuleGraph,
                MessagePopupText98 = draft.Rules.Length == 0 ? null : draft.MessagePopupText98
            };''',
'''            authoring93 = ApplyClassicSessionDraft98(route, draft);''')

edit("TrainzLabWindow.SurveyorSavedContext22.cs",
'''        if (newClassicSession98 is not null) content = content with { FreshClassicSessionDraft98 = true };''',
'''        if (newClassicSession98 is not null)
            content = content with { ClassicSessionDraftBaseManifest98 = expectedManifest };''')

edit("TrainzLabWindow.SurveyorEditor90.cs",
'''bool FreshClassicSessionDraft98=false);''',
'''string? ClassicSessionDraftBaseManifest98=null);''')

edit("TrainzLabWindow.SurveyorEditor90.cs",
'''            var current93=SurveyorAuthoringStore93.Open(envelope93);
            if(content.Authoring93 is null||SurveyorAuthoring93.Hash''',
'''            var (current93, nativeDirectory93) = SurveyorAuthoringStore93.OpenEnvelope98(envelope93,
                content.ClassicSessionDraftBaseManifest98);
            if (content.ClassicSessionDraftBaseManifest98 is not null)
            {
                if (content is not { RouteOnly98: true, SessionScope: true, ClassicSource98: { } classic,
                        ClassicLocalSessionId98: { } id, Authoring93: { } draft } ||
                    Path.GetFullPath(nativeDirectory93) != content.Bundle ||
                    current93.ClassicLocalSessionId98 is not null || !classic.Matches(current93) ||
                    draft.ClassicLocalSessionId98 != id || !classic.Matches(draft))
                    throw new InvalidDataException("The local draft no longer matches its original map checkpoint.");
                current93 = ApplyClassicSessionDraft98(current93, draft);
            }
            if(content.Authoring93 is null||SurveyorAuthoring93.Hash''')

edit("TrainzLabWindow.SurveyorEditor90.cs",
'''            if (content.FreshClassicSessionDraft98) editor.SetCheckpointPublicationPending98(true);''',
'''            if (content.ClassicSessionDraftBaseManifest98 is not null) editor.SetCheckpointPublicationPending98(true);''')
