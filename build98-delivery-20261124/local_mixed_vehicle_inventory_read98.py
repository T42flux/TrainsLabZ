"""Keep indexed traincar discovery free of startup index repair."""

edit('PortablePreparedTraincar98.cs', '''            string local = Path.Combine(PlayerDataLayout98.UserData(state), "local");
            return IndexedPortableTraincars98(ReadPortableIndex98(PlayerDataLayout98.LocalIndex(state)))
                .Distinct().Select(key => PortablePath98(local, IndexedPortableTraincarFolder98(key))).ToArray();''', '''            string userData = PlayerDataLayout98.UserData(state);
            string local = Path.Combine(userData, "local");
            return IndexedPortableTraincars98(ReadPortableIndex98(Path.Combine(userData, "assets-index.json")))
                .Distinct().Select(key => PortablePath98(local, IndexedPortableTraincarFolder98(key))).ToArray();''')
