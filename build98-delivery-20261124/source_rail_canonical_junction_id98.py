"""Keep the fitted canonical vertex used by the saved Northbay junction ledger."""

edit("TrackNetwork.NativeRailTopology98.cs",
    '''        if (assigned.Contains(-1)) throw new InvalidDataException("Explicit rail ownership leaves unassigned vertices.");
        return canonical;''',
    '''        if (assigned.Contains(-1)) throw new InvalidDataException("Explicit rail ownership leaves unassigned vertices.");
        for (int vertex = 0; vertex < assigned.Length; vertex++)
            if (assigned[vertex] >= 0) canonical[vertex] = knots[(uint)assigned[vertex]];
        return canonical;''')

edit("TrackNetwork.NativeRailTopology98.cs",
    '''            canonical[vertex] = root;''',
    '''            // The fitted export records the lowest vertex for a repeated source endpoint.
            // Select that same identity regardless of the order of the original span records.
            if (vertex < root) knots[knot] = vertex;''')
