"""Use the original fresh TrainControls record for blank-route stock placement."""

edit("NativeTrainStockBroker93.cs", '''    internal (uint Train, int Ordinal, TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid Resource)? LocalSelection98 { get; init; }''', '''    internal (uint Train, int Ordinal, TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid Resource)? LocalSelection98 { get; init; }
    internal bool FreshPlacement98 { get; init; }''')
edit("PreparedFreshNativeStock98.cs", '''            LocalSelection98 = (TrainId, 0, resource)''', '''            LocalSelection98 = (TrainId, 0, resource), FreshPlacement98 = true''')
edit("NativeTrainAuthoring93.cs", '''            if(train.Vehicles.Count==0||train.Sha256==Backend20.SurveyorTrainLayers20.RetainedVehicle13Sha98||
                NativeTrainAuthoringBank93.U(record,24)!=9||
                NativeTrainAuthoringBank93.U(record,record.Length-4)!=uint.MaxValue)continue;''', '''            uint selected = NativeTrainAuthoringBank93.U(record,record.Length-4);
            bool originalFresh = source.FreshPlacement98 && source.LocalSelection98 is { } member &&
                train.Key.Id == member.Train && train.Vehicles.Count == 1 && train.Vehicles[0].Resource == member.Resource && selected == 0;
            if(train.Vehicles.Count==0||train.Sha256==Backend20.SurveyorTrainLayers20.RetainedVehicle13Sha98||
                NativeTrainAuthoringBank93.U(record,24)!=9||(selected!=uint.MaxValue&&!originalFresh))continue;''')
edit("ClassicTrackNavigation98.cs", '''                null when kind == "mospeedboard" && config.TryGetProperty("speedlimit", out _) => "speedboard",
                null when kind == "mospeedboard" => "crossingBoard",''', '''                null when kind == "mospeedboard" && !config.TryGetProperty("speedlimit", out _) &&
                    asset.TryGetProperty("navigationRole", out var navigationRole) && navigationRole.GetString() == "crossingBoard" => "crossingBoard",
                null when kind == "mospeedboard" => "speedboard",''')
