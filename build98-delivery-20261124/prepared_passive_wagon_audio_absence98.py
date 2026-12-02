"""Supplier edits added with wq.py."""

edit('PreparedLocalVehicles98.cs', r'''VerifiedNoEngineSoundSpec98 = diesel && dieselAudio is null,''',
    r'''VerifiedNoEngineSoundSpec98 = !powered || (diesel && dieselAudio is null),''')
