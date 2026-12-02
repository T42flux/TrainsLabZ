"""Carry the original Vehicle11 running-number CString through native authoring."""

add("NativeVehicleNumberField98.cs")

edit("NativeTrainAuthoringBank93.cs",
    '''    public uint? HighlandActor98 { get; init; }
}''',
    '''    public uint? HighlandActor98 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? RunningNumber98 { get; init; }
}''')

edit("NativeTrainAuthoringBank93.cs",
    '''                int record=train.Offset;vehicles.Add(new(frame.Ordinal,frame.Resource,block[frame.BodyOffset-9]!=0,new UTF8Encoding(false,true).GetString(block,name,n-1),frame.Layer,new((int)U(block,q+4),distance,U(block,q+12)!=0),frame.BodyOffset-17-record,frame.BodyOffset-record,frame.BodyLength,actor-record,name-record,n,q-record));tail=frame.BodyOffset+frame.BodyLength;''',
    '''                int record=train.Offset;
                var number = NativeVehicleNumberField98.Read(block.AsSpan(frame.BodyOffset, frame.BodyLength), q - frame.BodyOffset);
                vehicles.Add(new(frame.Ordinal,frame.Resource,block[frame.BodyOffset-9]!=0,new UTF8Encoding(false,true).GetString(block,name,n-1),frame.Layer,new((int)U(block,q+4),distance,U(block,q+12)!=0),frame.BodyOffset-17-record,frame.BodyOffset-record,frame.BodyLength,actor-record,name-record,n,q-record)
                { RunningNumber98 = number.IsEmpty ? null : NativeVehicleNumberField98.Logical(number) });
                tail=frame.BodyOffset+frame.BodyLength;''')

edit("NativeTrainAuthoringBank93.cs",
    '''        using var output=new MemoryStream();output.Write(record,0,frame.NameOffset-4);output.Write(BitConverter.GetBytes((uint)name.Length));output.Write(name);output.Write(record,frame.NameOffset+frame.NameLength,record.Length-frame.NameOffset-frame.NameLength);byte[] next=output.ToArray();int delta=name.Length-frame.NameLength;
        W(next,16,checked((uint)((long)U(record,16)+delta)));W(next,frame.BodyOffset-4,checked((uint)(frame.BodyLength+delta)));return next;''',
    '''        using var output=new MemoryStream();output.Write(BitConverter.GetBytes((uint)name.Length));output.Write(name);
        return ReplaceField98(record, frame, frame.NameOffset - 4, frame.NameLength + 4, output.ToArray());
    }

    internal static byte[] SetRunningNumber98(byte[] record, NativeEditorVehicle93 frame, string value)
    {
        var number = NativeVehicleNumberField98.Read(record.AsSpan(frame.BodyOffset, frame.BodyLength),
            frame.CoordinateOffset - frame.BodyOffset);
        if (number.IsEmpty) throw new InvalidDataException("The vehicle has no admitted running-number archive field.");
        if (NativeVehicleNumberField98.Logical(number) == value) return record;
        return ReplaceField98(record, frame, frame.CoordinateOffset + NativeVehicleNumberField98.FromCoordinate,
            number.Length, NativeVehicleNumberField98.Encode(value));
    }

    private static byte[] ReplaceField98(byte[] record, NativeEditorVehicle93 frame, int start, int before, byte[] after)
    {
        using var output = new MemoryStream();
        output.Write(record.AsSpan(0, start));
        output.Write(after);
        output.Write(record.AsSpan(start + before));
        var next = output.ToArray();
        int delta = after.Length - before;
        W(next, 16, checked((uint)((long)U(record, 16) + delta)));
        W(next, frame.BodyOffset - 4, checked((uint)(U(record, frame.BodyOffset - 4) + (long)delta)));
        return next;''')

edit("NativeTrainAuthoring93.cs",
    '''public sealed record NativeTrainVehicleEdit93(int Ordinal,string Name,byte Layer,NativeTrackCoordinate Coordinate,TrainzLab.Engine.Surveyor.Native.SurveyorNativeCoordinate Position,uint YawBits,bool Reversed);''',
    '''public sealed record NativeTrainVehicleEdit93(int Ordinal,string Name,byte Layer,NativeTrackCoordinate Coordinate,TrainzLab.Engine.Surveyor.Native.SurveyorNativeCoordinate Position,uint YawBits,bool Reversed)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? RunningNumber98 { get; init; }
}''')

edit("NativeTrainAuthoring93.cs",
    '''        Change(()=>{var recipe=new NativeTrainConstruction93(key,source,template.Description.Sha256,placements.ToArray(),Composition:prior?.Composition);ApplyRecipe(recipe);edits[key]=recipe;});''',
    '''        var edited = placements.Select(edit => edit.RunningNumber98 is not null || (uint)edit.Ordinal >= (uint)existing.Vehicles.Count
            ? edit : edit with { RunningNumber98 = existing.Vehicles[edit.Ordinal].RunningNumber98 }).ToArray();
        Change(()=>{var recipe=new NativeTrainConstruction93(key,source,template.Description.Sha256,edited,Composition:prior?.Composition);ApplyRecipe(recipe);edits[key]=recipe;});''')

edit("NativeTrainAuthoring93.cs",
    '''            bytes=NativeTrainAuthoringBank93.Rename(bytes,v,edit.Name);''',
    '''            if (edit.RunningNumber98 is { } number) bytes = NativeTrainAuthoringBank93.SetRunningNumber98(bytes, v, number);
            bytes=NativeTrainAuthoringBank93.Rename(bytes,v,edit.Name);''')

edit("NativeTrainAuthoring93.cs",
    '''                        NativeTrainAuthoringBank93.U(record, p + 16), vehicle.Reversed);''',
    '''                        NativeTrainAuthoringBank93.U(record, p + 16), vehicle.Reversed) { RunningNumber98 = vehicle.RunningNumber98 };''')

edit("NativeTrainPlacement93.cs",
    '''            edits.Add(DescribeAt98(route, i==0&&firstName is not null?firstName:source.Name, i, layer, c, reversed));''',
    '''            edits.Add(DescribeAt98(route, i==0&&firstName is not null?firstName:source.Name, i, layer, c, reversed)
                with { RunningNumber98 = source.RunningNumber98 });''')

edit("SurveyorTrainTools98.cs",
    '''            edits[ordinal] = NativeTrainPlacement93.DescribeAt98(route, edit.Name, ordinal,
                edit.Layer, coordinate, !edit.Reversed);''',
    '''            edits[ordinal] = NativeTrainPlacement93.DescribeAt98(route, edit.Name, ordinal,
                edit.Layer, coordinate, !edit.Reversed) with { RunningNumber98 = edit.RunningNumber98 };''')

edit("SurveyorStockContact98.cs",
    '''                        placed[car] = NativeTrainPlacement93.DescribeAt98(route, prior.Name, car, prior.Layer,
                            position.Coordinate, prior.Reversed);''',
    '''                        placed[car] = NativeTrainPlacement93.DescribeAt98(route, prior.Name, car, prior.Layer,
                            position.Coordinate, prior.Reversed) with { RunningNumber98 = prior.RunningNumber98 };''')

edit("SurveyorEditorSession.Trains93.cs",
    '''    private NativeTrainVehicleEdit93[] NativeTrainEdits93(NativeEditorTrain93 train)''',
    '''    public void SetNativeTrainRunningNumber98(NativeEditorTrainKey93 train, int ordinal, string number)
    {
        var selected = CurrentTrainVehicle98(train, ordinal);
        var frame = selected.Vehicles[ordinal];
        if (frame.RunningNumber98 is null || !_actualScene18.Assets.PreparedVehicles98.Any(vehicle =>
                vehicle.Resource == frame.Resource && vehicle.AlphaNumbers98 is not null))
            throw new InvalidOperationException("This vehicle has no admitted running-number edit owner.");
        if (number.Length > 6 || number.Any(digit => !char.IsAsciiDigit(digit)))
            throw new ArgumentException("Enter up to six digits for the original road number.");
        if (frame.RunningNumber98 == number) return;
        var edits = NativeTrainEdits93(selected);
        edits[ordinal] = edits[ordinal] with { RunningNumber98 = number };
        ChangeNativeTrain93("Change vehicle running number", () => _nativeTrains93!.Edit(train, edits));
    }

    private NativeTrainVehicleEdit93[] NativeTrainEdits93(NativeEditorTrain93 train)''')

edit("SurveyorEditorSession.Trains93.cs",
    '''NativeTrainAuthoringBank93.U(raw,v.ActorOffset+17),v.Reversed);''',
    '''NativeTrainAuthoringBank93.U(raw,v.ActorOffset+17),v.Reversed) { RunningNumber98 = v.RunningNumber98 };''')

edit("PreparedElectricNativeStock98.cs",
    '''        int position = frame.CoordinateOffset + TracksidePoseOffset;''',
    '''        var number = NativeVehicleNumberField98.Read(record.AsSpan(frame.BodyOffset, frame.BodyLength),
            frame.CoordinateOffset - frame.BodyOffset);
        if (number.IsEmpty) throw new InvalidDataException("The electric placement has no original Vehicle11 frame.");
        int position = frame.CoordinateOffset + TracksidePoseOffset + number.Length - 5;''')

edit("NativeVehiclePopulation93.cs",
    '''bool RearConnected,string BodySha256,NativeDomainFrame93 Body);''',
    '''bool RearConnected,string BodySha256,NativeDomainFrame93 Body)
{
    internal byte[] ReadRunningNumberField98() =>
        NativeVehicleNumberField98.Read(Body.Capture(), CoordinateOffset - BodyOffset).ToArray();
}''')

edit("SceneData.cs",
    '''    public AuthoredVehicleSeed? AuthoredSeed { get; set; }''',
    '''    public AuthoredVehicleSeed? AuthoredSeed { get; set; }
    internal string? AuthoredRunningNumber98 { get; init; }''')

edit("NativeVehicleSceneProjection93.cs",
    '''                int vi=cars.Count;cars.Add(new(){Name=car.Name,TraincarKuid=key,PreparedPhysics98=model.Spec.Source=="prepared-local-vehicle"?model.Spec:null,Position=position,WorldYawDeg=yaw,Parts=parts,AuthoredSeed=seed});''',
    '''                var number = car.ReadRunningNumberField98();
                int vi=cars.Count;cars.Add(new(){Name=car.Name,TraincarKuid=key,PreparedPhysics98=model.Spec.Source=="prepared-local-vehicle"?model.Spec:null,Position=position,WorldYawDeg=yaw,Parts=parts,AuthoredSeed=seed,
                    AuthoredRunningNumber98 = number.Length == 0 ? null : NativeVehicleNumberField98.Logical(number)});''')

edit("TrainSim.cs",
    '''    public AuthoredVehicleSeed? AuthoredSeed { get; init; }''',
    '''    public AuthoredVehicleSeed? AuthoredSeed { get; init; }
    internal string? AuthoredRunningNumber98 { get; init; }''')

edit("TrainSim.cs",
    '''                AuthoredSeed = source[k].AuthoredSeed,
                SourceTraincarKuid''',
    '''                AuthoredSeed = source[k].AuthoredSeed,
                AuthoredRunningNumber98 = source[k].AuthoredRunningNumber98,
                SourceTraincarKuid''')

edit("NativeNormalSession.cs",
    '''        if (restored) world.ApplyNativeWorldContinuation(request.Restored!);
        world.BindNativeHornEngineApi();''',
    '''        if (restored) world.ApplyNativeWorldContinuation(request.Restored!);
        else if (assets.NativeRemainingPlan93 is { } editedVehicles)
        {
            var numberOwners = nativeWorld.MovementWorldOrder.ToDictionary(car => (car.SourceConsistIndex, car.SourceVehicleIndex));
            foreach (var member in editedVehicles.Vehicles.Members)
                if (member.Source.ReadRunningNumberField98() is { Length: > 0 } field)
                    world.ImportOriginalRunningNumberField129(numberOwners[(member.Consist, member.Vehicle)], field);
        }
        world.BindNativeHornEngineApi();''')

# This file is first added by classic_vehicle_numbers_runtime98.py.
edit("Scene.VehicleNumbers98.cs",
    '''                    if (world.TryGetNativeRunningNumber126(car, out var number) && number is not null)
                        _runningNumbers98[(car.SourceConsistIndex, car.SourceVehicleIndex)] = number;''',
    '''                    if (world.TryGetNativeRunningNumber126(car, out var number) && number is not null ||
                        world.NativeWorld is null && (number = car.AuthoredRunningNumber98) is not null)
                        _runningNumbers98[(car.SourceConsistIndex, car.SourceVehicleIndex)] = number;''')

edit("TrainzLabWindow.SurveyorDialogs96.cs",
    '''            if (key == "PWEA" && dialog.Commands.TryGetValue(key, out var weatherOptions))''',
    '''            if (key == "HTML" && dialog.Commands.TryGetValue("running-number98", out var numberEdit))
                Hit("running-number98", x + 6 * k, y + 4 * k, w - 12 * k, 18 * k, numberEdit);
            if (key == "PWEA" && dialog.Commands.TryGetValue(key, out var weatherOptions))''')

edit("TrainzLabWindow.SurveyorDialogs96.cs",
    '''                    try { DialogTextBlock96(text, x + 6 * k, y + 4 * k, w - 12 * k, h - 8 * k, ts, "l", white, true); } finally { ui.EndClip(); }''',
    '''                    try
                    {
                        float top = y + 4 * k;
                        if (dialog.Dynamic.TryGetValue("running-number98", out var number))
                        {
                            ui.AndroidText(x + 6 * k, top, number(), yellow, ts);
                            top += 18 * k;
                        }
                        DialogTextBlock96(text, x + 6 * k, top, w - 12 * k, h - (top - y) - 4 * k, ts, "l", white, true);
                    }
                    finally { ui.EndClip(); }''')

edit("TrainzLabWindow.SurveyorDialogs96.cs",
    '''        d.Dynamic["HTML"] = () => string.Join("\\n", train.Vehicles.Select((v, i) => (i + 1) + ". " + (v.Name.Length > 0 ? v.Name : "<kuid:" + v.Resource.User + ":" + v.Resource.Content + ">") + (v.Reversed ? "  (reversed)" : "")));
        d.Ok = () =>''',
    '''        d.Dynamic["HTML"] = () => string.Join("\\n", train.Vehicles.Select((v, i) => (i + 1) + ". " + (v.Name.Length > 0 ? v.Name : "<kuid:" + v.Resource.User + ":" + v.Resource.Content + ">") + (v.Reversed ? "  (reversed)" : "")));
        var frame = train.Vehicles[ordinal];
        if (frame.RunningNumber98 is not null && _scene?.Assets.PreparedVehicles98.Any(vehicle =>
                vehicle.Resource == frame.Resource && vehicle.AlphaNumbers98 is not null) == true)
        {
            string Current() => editor.NativeTrains93.First(t => t.Key == key).Vehicles[ordinal].RunningNumber98!;
            d.Dynamic["running-number98"] = () => SurveyorDialogs96.All["EditRN"].Title + "  " + Current();
            d.Commands["running-number98"] = () => OpenSurveyorRunningNumber98(d, editor, key, ordinal, Current());
        }
        d.Ok = () =>''')

edit("TrainzLabWindow.SurveyorDialogs96.cs",
    '''    private void OpenSurveyorFind96(SurveyorEditorDesktop desktop, SurveyorEditorSession editor)''',
    '''    private void OpenSurveyorRunningNumber98(SvDialog96 properties, SurveyorEditorSession editor,
        NativeEditorTrainKey93 key, int ordinal, string original)
    {
        var dialog = NewSurveyorDialog96("EditRN");
        SetText96(dialog, "NAME", original);
        if (!_pointerRouter.IsTouch) dialog.Focus = "NAME";
        dialog.Commands["CNCL"] = () => CloseSurveyorDialog96(false);
        dialog.Commands["OKAY"] = () =>
        {
            string number = Text96(dialog, "NAME");
            if (number != original && (number.Length > 6 || number.Any(digit => !char.IsAsciiDigit(digit))))
            {
                dialog.Status = "Enter up to six digits.";
                return;
            }
            CloseSurveyorDialog96(true);
        };
        dialog.Cancel = () => ShowSurveyorDialog96(properties);
        dialog.Ok = () =>
        {
            string number = Text96(dialog, "NAME");
            if (number != original) editor.SetNativeTrainRunningNumber98(key, ordinal, number);
            ShowSurveyorDialog96(properties);
        };
        ShowSurveyorDialog96(dialog);
    }

    private void OpenSurveyorFind96(SurveyorEditorDesktop desktop, SurveyorEditorSession editor)''')
