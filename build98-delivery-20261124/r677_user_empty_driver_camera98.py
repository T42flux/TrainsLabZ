"""Supplier edits added with wq.py."""

edit('NormalSessionCandidateService.cs', r'''        bool emptyRouteCamera115=assets.RouteQuickDrive115 is not null&&candidate.Trains.Count==0&&
            doc.Ui.ConsistIndex==0&&doc.Ui.CameraMode is "Free roaming view" or "Map view";''',
    r'''        bool emptyRouteCamera115 = assets.RouteQuickDrive115 is not null &&
            doc.Ui.CameraMode is "Free roaming view" or "Map view";
        // A freshly edited world starts with its Chase view even before the
        // player puts a train on the map. Slot zero is its unselected sentinel.
        bool emptyEditedUserCamera98 = verifiedEditedUserSource && doc.Ui.InteriorLook is null &&
            CameraSaveAdmission137.UnderlyingMode(doc.Ui) is "Chase view" or "Free roaming view" or "Map view";
        bool emptyNativeCamera98 = candidate.Trains.Count == 0 && doc.Ui.ConsistIndex == 0 &&
            (emptyRouteCamera115 || emptyEditedUserCamera98);''')

edit('NormalSessionCandidateService.cs', r'''!emptyRouteCamera115&&(doc.Ui.ConsistIndex<0||doc.Ui.ConsistIndex>=candidate.Trains.Count)''',
    r'''!emptyNativeCamera98&&(doc.Ui.ConsistIndex<0||doc.Ui.ConsistIndex>=candidate.Trains.Count)''')
