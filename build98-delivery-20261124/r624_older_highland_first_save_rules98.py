"""Attach exact older Highland saved rule effects to the existing compiled receivers."""

add("GslHost.OlderHighlandFirstSaveRules98.cs")
edit("OlderHighlandFirstSave98.cs",
     '    private const string TrackSha = "2c81a7fbb73d006ba26aef959aff3d31da3e5a78cea70c364b88e44270db8ca8";',
     '    internal const string TrackSha = "2c81a7fbb73d006ba26aef959aff3d31da3e5a78cea70c364b88e44270db8ca8";')
edit("GslHost.DriverLifecycle.cs", "            ResetNorthbayFirstSaveRules98();",
     "            ResetNorthbayFirstSaveRules98();\n            ResetOlderHighlandFirstSaveRules98();")
edit("GslHost.CompiledSessionDomainCheckpoint83.cs", "        ResetNorthbayFirstSaveRules98();",
     "        ResetNorthbayFirstSaveRules98();\n        ResetOlderHighlandFirstSaveRules98();")
