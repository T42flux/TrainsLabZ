"""Supplier edits added with wq.py."""

edit('NormalSessionCandidateService.cs', r'''        // A freshly edited world starts with its Chase view even before the
        // player puts a train on the map. Slot zero is its unselected sentinel.
        bool emptyEditedUserCamera98 = verifiedEditedUserSource && doc.Ui.InteriorLook is null &&
            CameraSaveAdmission137.UnderlyingMode(doc.Ui) is "Chase view" or "Free roaming view" or "Map view";''',
    r'''        // An edited world can save the active camera mode with no selected
        // consist. A saved interior look still needs its actual vehicle.
        bool emptyEditedUserCamera98 = verifiedEditedUserSource && doc.Ui.InteriorLook is null;''')
