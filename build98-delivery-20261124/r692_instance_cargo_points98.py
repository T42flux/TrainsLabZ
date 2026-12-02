edit("PreparedLocalVehicles98.cs", '''            var transforms = queue.AttachmentPoints!.Select(point =>
''', '''            var points = queue.AttachmentPoints ??
                throw new InvalidDataException("Prepared instance Product has no validated body attachment points.");
            var transforms = points.Select(point =>
''')
edit("PreparedLocalVehicles98.cs", '''            cargo.Add(new(queue.Name, Array.AsReadOnly(queue.AttachmentPoints), Array.AsReadOnly(transforms),
''', '''            cargo.Add(new(queue.Name, Array.AsReadOnly(points), Array.AsReadOnly(transforms),
''')

edit("Scene.QuickDrive.cs", '''                    BoneMatrix=part.BoneMatrix,StockMeshId98=part.MeshId,
''', '''                    BoneMatrix=part.BoneMatrix,StockMeshId98=part.MeshId,QueueInstanceCargo98=part.QueueInstanceCargo98,
''')

edit("NativeVehicleSceneProjection93.cs", '''Name=p.Name,IsBogey=p.IsBogey,Offset=p.Offset,YawDeg=p.YawDeg,BoneBinding=p.BoneBinding''', '''Name=p.Name,IsBogey=p.IsBogey,QueueInstanceCargo98=p.QueueInstanceCargo98,
                    Offset=p.Offset,YawDeg=p.YawDeg,BoneBinding=p.BoneBinding''')

edit("NativeVehicleAnimationModel.Continuation.cs", '''                IsBogey=p.IsBogey,BoneBinding=p.BoneBinding,BoneMatrix=p.BoneMatrix}).ToArray();''', '''                IsBogey=p.IsBogey,QueueInstanceCargo98=p.QueueInstanceCargo98,
                BoneBinding=p.BoneBinding,BoneMatrix=p.BoneMatrix}).ToArray();''')

edit("HighlandProfile4Session98.cs", '''                MeshId = part.MeshId, Name = part.Name, IsBogey = part.IsBogey,
''', '''                MeshId = part.MeshId, Name = part.Name, IsBogey = part.IsBogey,
                QueueInstanceCargo98 = part.QueueInstanceCargo98,
''')
