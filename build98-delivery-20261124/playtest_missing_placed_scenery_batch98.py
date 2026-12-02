"""Supplier edits added with wq.py."""

edit('PlaytestMissingScenery98.cs', r'''        private Mesh? _missingSceneryBox98, _missingSceneryLabel98;
        private static readonly SceneMaterial MissingSceneryRed98 = new()
        {
            Id = 0, Name = "Missing", BaseColor = new(1, .04f, .03f, 1), Unlit98 = true
        };

        private void DrawMissingScenery98(Scene scene, Camera camera, Matrix4 viewProj, Frustum frustum)
        {
            bool started = false;
            Vector3 up = Vector3.Cross(camera.Right, camera.Forward);
            foreach (var occurrence in scene.MissingScenery98())
            {
                Vector3 point = occurrence.Position;
                if ((point - camera.Position).LengthSquared > 120 * 120 ||
                    !frustum.IntersectsAabb(point - new Vector3(2, .1f, 2), point + new Vector3(2, 3.6f, 2))) continue;
                if (!started)
                {
                    _missingSceneryBox98 ??= MakeMissingSceneryBox98();
                    _missingSceneryLabel98 ??= MakeMissingSceneryLabel98();
                    _shader.Use();
                    _shader.SetMatrix("uViewProj", viewProj);
                    _shader.SetInt("uInstanced", 0);
                    _shader.SetInt("uUseVertexColor", 0);
                    _shader.SetInt("uDebugFlat", 0);
                    ApplyMaterial(MissingSceneryRed98, false, true);
                    GL.Disable(EnableCap.CullFace);
                    started = true;
                }
                _shader.SetMatrix("uModel", Matrix4.CreateTranslation(point));
                _missingSceneryBox98!.Draw();
                Count(_missingSceneryBox98.IndexCount, 1);
                var face = new Matrix4(new(camera.Right, 0), new(up, 0),
                    new(-camera.Forward, 0), new(point + new Vector3(0, 2.2f, 0), 1));
                _shader.SetMatrix("uModel", face);
                _missingSceneryLabel98!.Draw();
                Count(_missingSceneryLabel98.IndexCount, 1);
            }
            if (started) GL.Enable(EnableCap.CullFace);
        }

        private static Mesh MakeMissingSceneryBox98()
        {
            float[] vertices =
            [
                -1, .06f, -1, 0, 1, 0, 1, .06f, -1, 0, 1, 0,
                 1, 2,   -1, 0, 1, 0, -1, 2,   -1, 0, 1, 0,
                -1, .06f,  1, 0, 1, 0, 1, .06f,  1, 0, 1, 0,
                 1, 2,    1, 0, 1, 0, -1, 2,    1, 0, 1, 0
            ];
            uint[] lines =
            [
                0, 1, 1, 2, 2, 3, 3, 0, 4, 5, 5, 6, 6, 7, 7, 4,
                0, 4, 1, 5, 2, 6, 3, 7, 0, 2, 1, 3, 4, 6, 5, 7,
                0, 7, 3, 4, 1, 6, 2, 5
            ];
            return Mesh.Create(vertices, lines, 6, PrimitiveType.Lines);
        }

        private static Mesh MakeMissingSceneryLabel98()
        {
            var glyphs = TracksideWorldName98.Geometry(TracksideWorldName98.Display("Missing"));
            float center = (glyphs.Min.X + glyphs.Max.X) * .5f;
            float scale = 3f / (glyphs.Max.X - glyphs.Min.X);
            for (int index = 0; index < glyphs.Vertices.Length; index += 6)
            {
                glyphs.Vertices[index] = (glyphs.Vertices[index] - center) * scale;
                glyphs.Vertices[index + 1] = (glyphs.Vertices[index + 1] - glyphs.Min.Y) * scale;
            }
            return Mesh.Create(glyphs.Vertices, glyphs.Indices, 6, PrimitiveType.Triangles);
        }''',
    r'''        private const int MissingSceneryBatchSize98 = 256;
        private InstancedMesh? _missingSceneryBox98, _missingSceneryLabel98;
        private static readonly SceneMaterial MissingSceneryRed98 = new()
        {
            Id = 0, Name = "Missing", BaseColor = new(1, .04f, .03f, 1), Unlit98 = true
        };

        private void DrawMissingScenery98(Scene scene, Camera camera, Matrix4 viewProj, Frustum frustum)
        {
            int count = 0;
            bool started = false;
            Vector3 up = Vector3.Cross(camera.Right, camera.Forward);
            foreach (var occurrence in scene.MissingScenery98())
            {
                Vector3 point = occurrence.Position;
                if ((point - camera.Position).LengthSquared > 120 * 120 ||
                    !frustum.IntersectsAabb(point - new Vector3(2, .1f, 2), point + new Vector3(2, 3.6f, 2))) continue;
                if (!started)
                {
                    _missingSceneryBox98 ??= MakeMissingSceneryBox98();
                    _missingSceneryLabel98 ??= MakeMissingSceneryLabel98();
                    _shader.Use();
                    _shader.SetMatrix("uViewProj", viewProj);
                    _shader.SetInt("uInstanced", 1);
                    _shader.SetInt("uUseVertexColor", 0);
                    _shader.SetInt("uDebugFlat", 0);
                    ApplyMaterial(MissingSceneryRed98, false, true);
                    GL.Disable(EnableCap.CullFace);
                    started = true;
                }
                _missingSceneryBox98!.Scratch[count] = Matrix4.CreateTranslation(point);
                _missingSceneryLabel98!.Scratch[count] = new Matrix4(new(camera.Right, 0), new(up, 0),
                    new(-camera.Forward, 0), new(point + new Vector3(0, 2.2f, 0), 1));
                if (++count == MissingSceneryBatchSize98) Flush();
            }
            if (!started) return;
            if (count != 0) Flush();
            _shader.SetInt("uInstanced", 0);
            GL.Enable(EnableCap.CullFace);

            void Flush()
            {
                _missingSceneryBox98!.Upload(count);
                _missingSceneryBox98.Draw(count, PrimitiveType.Lines);
                Count(0, count);
                _missingSceneryLabel98!.Upload(count);
                _missingSceneryLabel98.Draw(count);
                Count(_missingSceneryLabel98.IndexCount, count);
                count = 0;
            }
        }

        private static InstancedMesh MakeMissingSceneryBox98()
        {
            float[] vertices =
            [
                -1, .06f, -1, 0, 1, 0, 1, .06f, -1, 0, 1, 0,
                 1, 2,   -1, 0, 1, 0, -1, 2,   -1, 0, 1, 0,
                -1, .06f,  1, 0, 1, 0, 1, .06f,  1, 0, 1, 0,
                 1, 2,    1, 0, 1, 0, -1, 2,    1, 0, 1, 0
            ];
            uint[] lines =
            [
                0, 1, 1, 2, 2, 3, 3, 0, 4, 5, 5, 6, 6, 7, 7, 4,
                0, 4, 1, 5, 2, 6, 3, 7, 0, 2, 1, 3, 4, 6, 5, 7,
                0, 7, 3, 4, 1, 6, 2, 5
            ];
            return new(vertices, lines, 6, MissingSceneryBatchSize98);
        }

        private static InstancedMesh MakeMissingSceneryLabel98()
        {
            var glyphs = TracksideWorldName98.Geometry(TracksideWorldName98.Display("Missing"));
            float center = (glyphs.Min.X + glyphs.Max.X) * .5f;
            float scale = 3f / (glyphs.Max.X - glyphs.Min.X);
            for (int index = 0; index < glyphs.Vertices.Length; index += 6)
            {
                glyphs.Vertices[index] = (glyphs.Vertices[index] - center) * scale;
                glyphs.Vertices[index + 1] = (glyphs.Vertices[index + 1] - glyphs.Min.Y) * scale;
            }
            return new(glyphs.Vertices, glyphs.Indices, 6, MissingSceneryBatchSize98);
        }''')

edit('Mesh.cs', r'''    public void Draw(int count)
    {
        if (count <= 0)
            return;
        GL.BindVertexArray(_vao);
        GL.DrawElementsInstanced(PrimitiveType.Triangles, IndexCount,
            DrawElementsType.UnsignedInt, IntPtr.Zero, count);
    }''',
    r'''    public void Draw(int count) => Draw(count, PrimitiveType.Triangles);

    internal void Draw(int count, PrimitiveType primitive)
    {
        if (count <= 0)
            return;
        GL.BindVertexArray(_vao);
        GL.DrawElementsInstanced(primitive, IndexCount,
            DrawElementsType.UnsignedInt, IntPtr.Zero, count);
    }''')
