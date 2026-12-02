"""Restore empty authored user sessions after verifying the canonical source and publication."""

edit("TrainzLabWindow.UserSessions93.cs",
     '''    private void RequireUserSnapshotBeforeRestore93(UserSessionSaveIdentity93? saved,string path)''',
     '''    private OpenedUserSession93? RequireUserSnapshotBeforeRestore93(UserSessionSaveIdentity93? saved,string path)''')
edit("TrainzLabWindow.UserSessions93.cs",
     '''        UserSessionSaveIdentity93.RequireMatches(saved,plan?.Opened?.SaveIdentity);
        if(plan is null)return;''',
     '''        UserSessionSaveIdentity93.RequireMatches(saved,plan?.Opened?.SaveIdentity);
        if(plan is null)return null;''')
edit("TrainzLabWindow.UserSessions93.cs",
     '''        plan.RestoreLaunch.RequireFreshLease93();
    }
    private void BindUserRestoredWorld93''',
     '''        plan.RestoreLaunch.RequireFreshLease93();
        return plan.Opened;
    }
    private void BindUserRestoredWorld93''')

edit("TrainzLabWindow.Save.cs",
     '''            RequireUserSnapshotBeforeRestore93(doc.UserSession93,ShellSavePath);''',
     '''            var verifiedUserSession93=RequireUserSnapshotBeforeRestore93(doc.UserSession93,ShellSavePath);''')
edit("TrainzLabWindow.Save.cs",
     '''            var candidateState=NormalSessionCandidateService.Build(_scene,_network,doc,UserScenerySoundPlan93);''',
     '''            var candidateState=NormalSessionCandidateService.Build(_scene,_network,doc,UserScenerySoundPlan93,verifiedUserSession93);''')

edit("NormalSessionCandidateService.cs",
     '''    public static Result Build(Scene scene, TrackNetwork network,
        SessionSnapshotDoc doc,UserScenerySoundPosePlan93? soundPose93)
        => BuildCore98(scene.Assets''',
     '''    public static Result Build(Scene scene, TrackNetwork network,
        SessionSnapshotDoc doc,UserScenerySoundPosePlan93? soundPose93)
        => Build(scene,network,doc,soundPose93,null);

    internal static Result Build(Scene scene, TrackNetwork network,
        SessionSnapshotDoc doc,UserScenerySoundPosePlan93? soundPose93,OpenedUserSession93? verifiedUserSession93)
        => BuildCore98(scene.Assets''')
edit("NormalSessionCandidateService.cs",
     '''            crossing => scene.SetCrossingVisual(crossing.Kuid, crossing.Position, crossing.Closed, 0, crossing.NativeOwner98),
            soundPose93);''',
     '''            crossing => scene.SetCrossingVisual(crossing.Kuid, crossing.Position, crossing.Closed, 0, crossing.NativeOwner98),
            soundPose93, verifiedUserSession93);''')
edit("NormalSessionCandidateService.cs",
     '''        SessionSnapshotDoc doc, Action<CrossingVisual>? publishCrossing, UserScenerySoundPosePlan93? soundPose93)''',
     '''        SessionSnapshotDoc doc, Action<CrossingVisual>? publishCrossing, UserScenerySoundPosePlan93? soundPose93,
        OpenedUserSession93? verifiedUserSession93 = null)''')
edit("NormalSessionCandidateService.cs",
     '''                if(migration.RouteSha256!=assets.AuthoredRoute?.Sha256 || migration.VehicleInputsSha256!=sidecar.Sha256)
                    throw new InvalidDataException("Native save migration source fingerprints differ");
            }''',
     '''                if(migration.RouteSha256!=assets.AuthoredRoute?.Sha256 || migration.VehicleInputsSha256!=sidecar.Sha256)
                    throw new InvalidDataException("Native save migration source fingerprints differ");
                if (migration.EditedDomains93 is null && verifiedUserSession93?.SaveIdentity == doc.UserSession93 &&
                    verifiedUserSession93?.SaveIdentity.Base is { } source && assets.AuthoredSession is { } profile)
                {
                    verifiedEditedUserSource = source.RuntimeRouteId == assets.MapId &&
                        source.NativeRouteKuid == doc.Identity.RouteKuid &&
                        source.RuntimeSessionId == profile.Id && source.NativeProfileKuid == profile.Kuid &&
                        source.SourceSha256 == profile.SourceSha256;
                }
            }''')
