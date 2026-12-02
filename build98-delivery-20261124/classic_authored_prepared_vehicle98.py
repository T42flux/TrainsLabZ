"""Carry exact prepared physics and visual instance data into authored native consists."""

edit("AuthoredSessionPopulation.cs", '''                string kuid=car.GetProperty("kuid")[0].GetInt32()+":"+car.GetProperty("kuid")[1].GetUInt32();
                if(!templates.TryGetValue(kuid,out var template))throw new InvalidDataException("Selected traincar model is absent: "+kuid);
                cars.Add(new(){Name=car.GetProperty("name").GetString()!,TraincarKuid=kuid,
                    Position=Vector(car.GetProperty("resolvedPosition")),WorldYawDeg=car.GetProperty("worldYawDeg").GetSingle(),
                    Parts=template.Parts.Select(p=>new ConsistPartData{MeshId=p.MeshId,Name=p.Name,IsBogey=p.IsBogey,Offset=p.Offset,YawDeg=p.YawDeg,
''', '''                var source=car.GetProperty("kuid");
                int user=source[0].GetInt32();
                uint content=source[1].GetUInt32();
                string kuid=user+":"+content;
                if(!templates.TryGetValue(kuid,out var template))throw new InvalidDataException("Selected traincar model is absent: "+kuid);
                if(template.PreparedResource98 is { } prepared &&
                    (source.GetArrayLength()!=3 || prepared.User!=user || prepared.Content!=content || prepared.Version!=source[2].GetUInt32()))
                    throw new InvalidDataException("Selected traincar needs its exact prepared revision: "+kuid);
                cars.Add(new(){Name=car.GetProperty("name").GetString()!,TraincarKuid=kuid,
                    PreparedPhysics98=template.PreparedResource98 is null?null:template.Spec,
                    Position=Vector(car.GetProperty("resolvedPosition")),WorldYawDeg=car.GetProperty("worldYawDeg").GetSingle(),
                    Parts=template.Parts.Select(p=>new ConsistPartData{MeshId=p.MeshId,Name=p.Name,IsBogey=p.IsBogey,Offset=p.Offset,YawDeg=p.YawDeg,
                        QueueInstanceCargo98=p.QueueInstanceCargo98,
''')
