"""Admit the prepared host's queue-free basic diesel TrainCar and authenticated static bogey data."""

edit("ClassicSourceImports98.cs", """using RawVehicle = TrainzLab.Assets.ClassicSourceGroundTextures98.RawPassiveVehicle;""",
    """using RawVehicle = TrainzLab.Assets.ClassicSourceGroundTextures98.RawOrdinaryVehicle;""")
edit("ClassicSourceImports98.Cdp.cs", """using RawVehicle = TrainzLab.Assets.ClassicSourceGroundTextures98.RawPassiveVehicle;""",
    """using RawVehicle = TrainzLab.Assets.ClassicSourceGroundTextures98.RawOrdinaryVehicle;""")
edit("ClassicSourcePassiveVehicles98.cs", """    internal static class RawPassiveVehicle""",
    """    internal static class RawOrdinaryVehicle""")

edit("ClassicSourcePassiveVehicles98.cs", """            "engine", "mass", "enginespec", "bogeys", "bogey", "bogey-1", "asset-filename", "mesh-table",""",
    """            "engine", "real-engine", "mass", "enginespec", "bogeys", "bogey", "bogey-1", "asset-filename", "mesh-table",""")

edit("ClassicSourcePassiveVehicles98.cs", """            "asset-filename", "mesh-table", "direct-drive",""",
    """            "asset-filename", "mesh-table", "direct-drive", "animdist",""")

edit("ClassicSourcePassiveVehicles98.cs", """            SurveyorNativeKuid? Engine, SurveyorNativeKuid[] Bogeys);""",
    """            SurveyorNativeKuid? Engine, SurveyorNativeKuid[] Bogeys, bool Powered = false);""")

edit("ClassicSourcePassiveVehicles98.cs", """                if (RawSpline.Integer(config, "direct-drive") != 0)
                    throw new InvalidDataException("Direct-drive bogey requires its own runtime support: " + key);
                return new(kind, key, name, config, null, []);
            }
            if (config.TryGetValue("engine", out var powered) && powered is not 0)
                throw new InvalidDataException("Raw Classic traincar requires an unpowered original vehicle: " + key);""",
    """                if (RawSpline.Integer(config, "direct-drive") is not (0 or 1))
                    throw new InvalidDataException("Raw Classic bogey has an invalid direct-drive flag: " + key);
                if (config.TryGetValue("animdist", out var distance)) _ = RawSpline.Number(distance, "animdist");
                return new(kind, key, name, config, null, []);
            }
            bool powered = config.TryGetValue("engine", out var engineFlag) && engineFlag is not 0;
            if (powered && PreparedElectricVehicle98.Number(native, "engine") != 1)
                throw new InvalidDataException("Raw Classic traincar requires engine 0 or the supported powered diesel flag 1: " + key);
            if (config.ContainsKey("real-engine") &&
                (!powered || PreparedElectricVehicle98.Number(native, "real-engine") is not (0 or 1)))
                throw new InvalidDataException("Raw Classic real-engine flag requires a basic powered diesel and a binary value: " + key);""")

edit("ClassicSourcePassiveVehicles98.cs", """            return new(kind, key, name, config, engine, bogeys);""",
    """            return new(kind, key, name, config, engine, bogeys, powered);""")

edit("ClassicSourcePassiveVehicles98.cs", """            var engine = source[owner.Engine!.Value];
            var trucks = owner.Bogeys.Select(requested => source[requested]).ToArray();""",
    """            var engineKey = owner.Engine!.Value;
            var engine = source[engineKey];
            byte[] engineConfig = engine.Members["config.chump"];
            if (owner.Powered)
            {
                if (engine.Owner.Config.GetValueOrDefault("kuid") is not SurveyorNativeKuid exact || exact != engineKey)
                    throw new InvalidDataException("Raw Classic diesel requires a complete exact KUID in its Engine config: " + engineKey);
                _ = PreparedPassiveEngine98.ReadOriginal(engineConfig, engineKey, engineKey, diesel: true);
            }
            var trucks = owner.Bogeys.Select(requested => source[requested]).ToArray();""")

edit("ClassicSourcePassiveVehicles98.cs", """                    animation = (string?)null, directDrive = 0, animationDistanceM = 0, animationFrames = 0,""",
    """                    animation = (string?)null, directDrive = RawSpline.Integer(truck.Owner.Config, "direct-drive"),
                    animationDistanceM = 0, animationFrames = 0,""")

edit("ClassicSourcePassiveVehicles98.cs", """                ["massKg"] = PreparedElectricVehicle98.Number(bodyConfig, "mass"), ["enginespec"] = Wire(owner.Engine.Value),
                ["engineProvider"] = Wire(engine.Owner.Key), ["engineConfigSha256"] = Hash(engine.Members["config.chump"]),""",
    """                ["massKg"] = PreparedElectricVehicle98.Number(bodyConfig, "mass"), ["enginespec"] = Wire(engineKey),
                ["engineConfigSha256"] = Hash(engineConfig),""")

edit("ClassicSourcePassiveVehicles98.cs", """            if (bumpBank.Length != 0)
            {
                byte[] tangents = bumpBank.ToArray();""",
    """            if (owner.Powered) manifest.Add("powered", true);
            else manifest.Add("engineProvider", Wire(engine.Owner.Key));
            if (bumpBank.Length != 0)
            {
                byte[] tangents = bumpBank.ToArray();""")
