"""Bind the exact Highland Driver Setup instance to the native roster and startup gate."""

add("HighlandDriverSetup98.cs")

edit("HighlandProfile4Session98.cs",
    "        internal uint DriverActor { get; }",
    '''        internal uint DriverActor => DriverSetup98.Actor;
        internal HighlandDriverSetup98 DriverSetup98 { get; }''')
edit("HighlandProfile4Session98.cs",
    '''        private HighlandProfile4Session98(IReadOnlyList<IReadOnlyList<HighlandProfile4ConsistMember98>> fleet, uint driverActor,''',
    '''        private HighlandProfile4Session98(IReadOnlyList<IReadOnlyList<HighlandProfile4ConsistMember98>> fleet, HighlandDriverSetup98 driverSetup,''')
edit("HighlandProfile4Session98.cs",
    "            DriverActor = driverActor;",
    "            DriverSetup98 = driverSetup;")
edit("HighlandProfile4Session98.cs",
    "            return assets.WithHighlandProfile4(selection, new(fleet.AsReadOnly(), profile.DriverActor, points, cargo), consists);",
    '''            var driverSetup = HighlandDriverSetup98.ReadEntry(entryData, profile.DriverActor);
            return assets.WithHighlandProfile4(selection, new(fleet.AsReadOnly(), driverSetup, points, cargo), consists);''')

edit("NativeNormalSession.cs",
    "        session.AuthoredFacing = facing;",
    '''        if (assets.HighlandProfile498 is { } highlandDriverProfile)
            world.BindHighlandDriverSetupSource98(highlandDriverProfile);
        session.AuthoredFacing = facing;''')
edit("GslHost.CompiledSessionDomain83.cs",
    '        if(request.ClassName=="DriverSetupRule")return BeginDirectDriverSetup83(request);',
    '''        if(request.ClassName=="DriverSetupRule")
            return request.SourceProgramSha25698 == HighlandDriverSetup98.ProgramSha
                ? BeginHighlandDriverSetup98(request)
                : BeginDirectDriverSetup83(request);''')

edit("HighlandEditorCheckpoint98.cs",
    '    internal const string DriverUnavailable = "The original Driver Setup program is unavailable.";',
    '    internal const string DriverUnavailable = HighlandDriverSetup98.MissingServices;')
edit("ShellMenuModel.cs",
    '                Reason = "The original Driver Setup program is unavailable.",',
    '                Reason = HighlandDriverSetup98.MissingServices,')
edit("SurveyorEditorSession.Authoring93.cs",
    '                        detail += "  Original program unavailable.";',
    '                        detail += "  " + HighlandDriverSetup98.MissingServices;')
