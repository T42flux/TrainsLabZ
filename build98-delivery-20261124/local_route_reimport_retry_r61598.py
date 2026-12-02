"""Retain a retired route reimport request when receipt archival fails."""

edit('LocalRoutePackages98.cs', '''                    File.Delete(request);
                    RequeueRetiredRoute98(state, directory, digest, receipt);''',
    '''                    RequeueRetiredRoute98(state, directory, digest, receipt);
                    // Keep the explicit request if the previous receipt cannot be archived yet.
                    File.Delete(request);''')
