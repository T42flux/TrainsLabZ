"""Supplier edits added with wq.py."""

edit('SurveyorEditorDesktop.Tools96.cs', r'''                var pose = CameraPose96?.Invoke();
                var to = hit.Position - (pose?.Eye ?? hit.Position + new Vector3(0, 10, 10));
                float yaw = MathF.Atan2(to.Z, to.X);
                var camera = new SurveyorExtras96.CameraPoint
                {
                    Position = SurveyorExtras96.A(hit.Position + Vector3.UnitY * 3f),
                    Yaw = yaw, Pitch = -.15f, Type = Math.Clamp(CameraType96, 0, SurveyorExtras96.CameraTypes.Length - 1),
                    Name = "Camera " + (CameraPoints98.Count + 1)
                };
                AddCamera98(camera);
                Status = SurveyorExtras96.CameraTypes[camera.Type] + " camera placed.";''',
    r'''                PlaceCamera98(hit.Position);''')

edit('SurveyorNativeCameraEdit98.cs', r'''        internal void AddCamera98(byte layer, SurveyorNativeCoordinate eye, SurveyorNativeCoordinate target, uint type)
        {
            Ready();
            bool session = layer >= 128;
            Destination(session, layer);
            LoadedPosition(eye);
            Change(session ? Domain.Session : Domain.Route, "Add camera",
                () => Source(session).AddCamera98(new(eye, target, layer, type)));
        }''',
    r'''        internal void AddCamera98(byte layer, SurveyorNativeCoordinate eye, SurveyorNativeCoordinate target, uint type) =>
            AddCameraAt98(layer, eye, target, type, eye);

        internal void AddCameraFromTerrain98(byte layer, SurveyorNativeCoordinate eye, SurveyorNativeCoordinate target, uint type) =>
            AddCameraAt98(layer, eye, target, type, target);

        private void AddCameraAt98(byte layer, SurveyorNativeCoordinate eye, SurveyorNativeCoordinate target, uint type,
            SurveyorNativeCoordinate terrainPosition)
        {
            Ready();
            bool session = layer >= 128;
            Destination(session, layer);
            LoadedPosition(terrainPosition);
            Change(session ? Domain.Session : Domain.Route, "Add camera",
                () => Source(session).AddCamera98(new(eye, target, layer, type)));
        }''')

edit('SurveyorNativeCameraEdit98.cs', r'''        private void AddCamera98(SurveyorExtras96.CameraPoint camera)
        {
            if (camera.Type == 2)
            {
                CommitCameraRulerEdit96(candidate => candidate.Cameras.Add(camera));
                return;
            }
            var eye = SurveyorExtras96.V(camera.Position);
            float flat = MathF.Cos(camera.Pitch);
            var direction = new Vector3(flat * MathF.Cos(camera.Yaw), MathF.Sin(camera.Pitch),
                flat * MathF.Sin(camera.Yaw));
            // The port's placement gesture supplies orientation. Encode
            // its unit direction as the native target coordinate.
            _editor.AddCamera98(ActiveLayer, SurveyorCameraRecord98.Coordinate(eye),
                SurveyorCameraRecord98.Coordinate(eye + direction), (uint)camera.Type);
        }''',
    r'''        private void PlaceCamera98(Vector3 target)
        {
            int type = Math.Clamp(CameraType96, 0, SurveyorExtras96.CameraTypes.Length - 1);
            var pose = CameraPose96?.Invoke();
            if (type == 2)
            {
                var direction = target - (pose?.Eye ?? target + new Vector3(0, 10, 10));
                var camera = new SurveyorExtras96.CameraPoint
                {
                    Position = SurveyorExtras96.A(target + Vector3.UnitY * 3f),
                    Yaw = MathF.Atan2(direction.Z, direction.X), Pitch = -.15f, Type = type,
                    Name = "Camera " + (CameraPoints98.Count + 1)
                };
                CommitCameraRulerEdit96(candidate => candidate.Cameras.Add(camera));
            }
            else
            {
                if (pose is null) { Status = "Surveyor camera is unavailable."; return; }
                _editor.AddCameraFromTerrain98(ActiveLayer, SurveyorCameraRecord98.Coordinate(pose.Value.Eye),
                    SurveyorCameraRecord98.Coordinate(target), (uint)type);
            }
            Status = SurveyorExtras96.CameraTypes[type] + " camera placed.";
        }''')
