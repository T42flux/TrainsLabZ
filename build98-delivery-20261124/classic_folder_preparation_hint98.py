"""Give Classic import diagnostics a supported player-facing folder workflow."""

edit("LocalKuidPackages98.cs",
    '        "Prepare Classic source on Windows with import_local_kuid98.py --package, then import the .tlkuid.";',
    '        "For supported prepared Classic content, use import_local_kuid98.py --package-folder on Windows, then select the resulting folder.";')
