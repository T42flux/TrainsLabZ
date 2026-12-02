"""Require the exact native revision in both prepared fixed-track ledgers."""

edit("NativeRouteResourceAcquisition.cs",
     '''                foreach (var track in fixedTracks)
                {
                    var key = new NativeDomainKey93(member, track.GetProperty("recordId").GetUInt32());
                    if (Bank(track) != "route" || !actors.TryGetValue(key, out var actor))
                        throw new InvalidDataException("Fixed track has no matching original route actor: " + key);''',
     '''                var seen = new HashSet<NativeDomainKey93>();
                foreach (var track in fixedTracks)
                {
                    var key = new NativeDomainKey93(member, track.GetProperty("recordId").GetUInt32());
                    if (Bank(track) != "route" || !seen.Add(key) || !actors.TryGetValue(key, out var actor) ||
                        !records.TryGetValue(("route", "TXFm", actor.IdOffset + 4), out var ledger) ||
                        ledger.GetProperty("sourceKuid").GetString() != actor.Resource.ToString())
                        throw new InvalidDataException("Fixed track has no unique matching original route actor: " + key);''')
