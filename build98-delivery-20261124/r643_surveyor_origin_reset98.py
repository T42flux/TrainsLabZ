"""Restore the original default hemispheres when World Origin is reset."""

edit("TrainzLabWindow.SurveyorDialogs96.cs",
     '''        d.Commands["RSET"] = () => { foreach (var field in fields) SetText96(d, field.Field, "0"); };''',
     '''        d.Commands["RSET"] = () =>
        {
            foreach (var field in fields) SetText96(d, field.Field, "0");
            d.On.Remove("SOTH");
            d.On.Remove("WEST");
            d.On.Add("NRTH");
            d.On.Add("EAST");
        };''')
