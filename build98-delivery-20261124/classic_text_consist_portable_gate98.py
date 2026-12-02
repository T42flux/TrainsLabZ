"""Permit original config.txt for the typed portable consist rereader"""

edit('LocalKuidPackages98.cs', r'''                     !consist && name[(asset.Original.Length + 1)..].Equals("config.txt", StringComparison.OrdinalIgnoreCase))))''',
    r'''                     name[(asset.Original.Length + 1)..].Equals("config.txt", StringComparison.OrdinalIgnoreCase))))''')
