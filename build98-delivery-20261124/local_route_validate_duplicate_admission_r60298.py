"""Require the native source validation before recording a previously published duplicate as installed."""

edit('LocalRoutePackages98.cs', r'''_ = UserNativeEnvelopeAdmission93.AssessPublished(assetsRoot, registry, id);''',
    r'''UserSessionSourceCoordinator93.RequireNative(UserNativeEnvelopeAdmission93.AssessPublished(assetsRoot, registry, id));''')
