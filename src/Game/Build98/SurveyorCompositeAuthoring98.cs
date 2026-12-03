#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using RawCompound = TrainzLab.Assets.ClassicSourceGroundTextures98.RawFixedTrack98;

namespace TrainzLab.Engine.Surveyor.Backend20
{
    public sealed partial class SurveyorTrackGraph20
    {
        internal void MoveCompositeTracks98(SurveyorCompositeTrackPlan98 plan, IReadOnlyList<uint> spans, byte layer,
            bool installed)
        {
            if(spans.Count!=plan.Spans.Count)throw new InvalidDataException("The attached object has a different native track layout.");
            foreach (var point in plan.Knots) Position(point);
            Change((model, _, _) =>
            {
                var knots=ReadCompositeKnots04(model,plan,spans,layer,installed);
                foreach(var (slot,knot) in knots)
                {
                    MutablePoint(model,knot);
                    plan.Knots[slot].Bytes().CopyTo(Point(model,knot),24);
                }
                foreach(uint id in knots.Values)RefitMovedBridgeOwners98(model,id,null);
            }, movesExistingKnots:true);
        }

        internal (uint Knot,byte? Side)[] ReadCompositeKnots04(SurveyorCompositeTrackPlan98 plan,IReadOnlyList<uint> spans,byte layer,bool installed)
        {
            Owner();
            var model=ReadCurrentModel98();
            var knots=ReadCompositeKnots04(model,plan,spans,layer,installed);
            return Enumerable.Range(0,plan.Knots.Count).Select(slot=>
            {
                uint knot=knots[slot];
                var owned=Ports(Point(model,knot)).Where(port=>spans.Contains(port.Handle)).ToArray();
                return (knot,owned.Length==1?(byte?)owned[0].Group:null);
            }).ToArray();
        }

        private static Dictionary<int,uint> ReadCompositeKnots04(Model model,SurveyorCompositeTrackPlan98 plan,
            IReadOnlyList<uint> spans,byte layer,bool installed)
        {
            if(spans.Count!=plan.Spans.Count)throw new InvalidDataException("The attached object has a different native track layout.");
            var knots=new Dictionary<int,uint>();
            for(int index=0;index<spans.Count;index++)
            {
                byte[] row=Link(model,spans[index]);
                var span=plan.Spans[index];
                uint flags=NativeBytes.U32(row,40);
                bool mirrored = NativeBytes.U32(row, 8) == NativeBytes.U32(row, 32) &&
                    NativeBytes.U32(row, 12) == NativeBytes.U32(row, 36);
                bool adjoining = (span.Flags & 0xc0) == 0x40 && (flags & ~0x100u) == (span.Flags & ~0x100u) && mirrored;
                bool validOwner = installed ? (flags & 4) != 0 && mirrored : adjoining ||
                    flags == span.Flags && NativeBytes.U32(row, 8) == span.Resource.Content &&
                    NativeBytes.U32(row, 12) == span.Resource.PackedUser;
                if(!SurveyorTrackWire98.PlainWithEmptyLabel(row)||row[44]!=layer||!validOwner)
                    throw new InvalidDataException("The object has a foreign attached track.");
                Bind(span.Start.Knot,NativeBytes.U32(row,24));
                Bind(span.End.Knot,NativeBytes.U32(row,28));
            }
            if(knots.Count!=plan.Knots.Count||knots.Values.Distinct().Count()!=knots.Count)
                throw new InvalidDataException("An attached object lost its exact node mapping.");
            return knots;

            void Bind(int slot,uint id)
            {
                if(knots.TryGetValue(slot,out uint same)&&id!=same)
                    throw new InvalidDataException("An attached node was split outside its object.");
                knots[slot]=id;
            }
        }
    }
}

namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    public sealed partial class SurveyorS1Resource
    {
        internal RawCompound.HeightLimits? CrossingHeightLimits98 { get; set; }

        internal bool AllowsCrossingHeight98(uint tag, uint offset) => tag == RawCompound.CrossingTag &&
            CrossingHeightLimits98 is { } limits && limits.AllowsSaved(BitConverter.UInt32BitsToSingle(offset));
    }

    internal static class InstalledSurveyorCompounds98
    {
        internal static IReadOnlyDictionary<string, SurveyorCompositeShape98> Shapes(string assetsDir)
        {
            var (catalogue, _) = InstalledTrackObjects98.CatalogueContext(assetsDir);
            var result = new Dictionary<string, SurveyorCompositeShape98>(StringComparer.Ordinal);
            foreach (string name in new[] { "surveyor-composite-shapes98.json.gz", "surveyor-industry-shapes98.json.gz" })
            {
                string path = Path.Combine(catalogue, name);
                if (!File.Exists(path)) continue;
                using var file = File.OpenRead(path);
                foreach (var item in SurveyorCompositeShapes98.Load(file)) result.Add(item.Key, item.Value);
            }
            return result;
        }

        internal static IReadOnlyDictionary<string, SurveyorCompositeShape98> Shapes(SceneAssets assets)
        {
            var result = new Dictionary<string, SurveyorCompositeShape98>(Shapes(assets.AssetsDir), StringComparer.Ordinal);
            foreach (var (key, entry) in assets.LocalAddons98.RigidCompounds98)
                if (entry.ResolveTrack(assets) is { } resolved) result.Add(key.ToString(), resolved.Shape);
            return result;
        }

        internal static IReadOnlyList<SurveyorS1Resource> Palette(SceneAssets assets)
        {
            var models = DriverCompoundModels98.Read(assets);
            var result = new List<SurveyorS1Resource>();
            foreach (var item in Shapes(assets))
            {
                if (!models.TryGetValue(item.Key, out var model)) continue;
                byte[] original = item.Value.OriginalObs.ToArray();
                var key = new SurveyorNativeKuid(NativeBytes.U32(original, 8), NativeBytes.U32(original, 12));
                if (key.ToString() != item.Key || model.Kind != item.Value.Kind)
                    throw new InvalidDataException("Compound catalogue model and OBS resource differ.");
                var parts = model.Parts.Select(part => (part.MeshId, assets.Meshes[part.MeshId],
                    part.BindPose is { } pose ? Scene.CrossingFrame(pose.ToArray()) : Matrix4.Identity))
                    .Concat(model.AttachmentParts98.Select(part => (part.MeshId, assets.Meshes[part.MeshId], part.Local))).ToArray();
                var compound = assets.LocalAddons98.RigidCompounds98.GetValueOrDefault(key);
                var resource = SurveyorS1Resource.FromScenePrototype97(key, model.Name, compound?.Rotation ?? 0x3c8efa35, parts);
                if (model.AttachmentParts98.Count != 0)
                {
                    var animations = model.Parts.Select(part => new SurveyorSceneryPart97f11(false,
                        Matrix4.Identity, null, 0, false)).Concat(model.AttachmentParts98.Select(part => part.Animation)).ToArray();
                    resource.BindAnimatedParts97f11(animations, previewBindPose98: true);
                }
                resource.CrossingHeightLimits98 = compound?.HeightLimits;
                result.Add(resource);
            }
            return result;
        }
    }

    public sealed partial class SurveyorS1Source
    {
        internal uint CreateCompound98(SurveyorNativeKuid key, SurveyorCompositeShape98 shape,
            SurveyorNativeCoordinate position, uint yaw, byte layer, SurveyorCompositeTrackPlacement98 track, string? name)
        {
            Ready();
            Position(position);
            Layer(layer);
            _catalog.Resolve(key).ValidateResolved();
            byte[] frame = SurveyorCompositeObs98.Stamp(shape.OriginalObs.ToArray(), key, 0, position, yaw, layer, track, name);
            _ = SurveyorCompositeObs98.OwnedSpans(frame, key);
            _ = RequireMembershipEnvelope98(_bytes, Parse(_bytes));
            uint id = _ids.Allocate(layer);
            try
            {
                NativeBytes.U32(frame, 0, id);
                Apply(WithMembership(_bytes, id, frame), [id], "Create original attached object");
                _createdIds.Add(id);
                return id;
            }
            catch
            {
                _ids.Remove(id);
                throw;
            }
        }

        internal uint[] CompoundSpans98(uint id)
        {
            Ready();
            var row = Parse(_bytes).Record(id);
            return SurveyorCompositeObs98.OwnedSpans(_bytes.AsSpan(row.Offset, 20 + row.PayloadLength).ToArray(), row.Asset);
        }

        internal void DeleteCompound98(uint id)
        {
            Ready();
            _ = CompoundSpans98(id);
            Apply(WithMembership(_bytes, id, null), [id], "Delete original attached object");
            _ids.Remove(id);
        }

        internal void SetCompoundPose98(uint id, SurveyorNativeCoordinate position, uint yaw, uint? heightOffset)
        {
            Ready();
            Position(position);
            _ = CompoundMoveOwners98(id);
            var doc = Parse(_bytes);
            doc.SetActorPose(id, position, yaw);
            if (heightOffset is uint bits) doc.SetRigidCrossingHeightOffset98(id, bits);
            Apply(doc.Encode(), [id], "Move original attached object");
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        private IReadOnlyDictionary<string, SurveyorCompositeShape98>? _compoundShapes98;

        private SurveyorCompositeShape98? CompoundShape98(SurveyorNativeKuid key)
        {
            _compoundShapes98 ??= InstalledSurveyorCompounds98.Shapes(_actualScene18.Assets);
            return _compoundShapes98.GetValueOrDefault(key.ToString());
        }

        private SurveyorNativeCoordinate SnapImportedRotary98(SurveyorNativeKuid key, SurveyorNativeCoordinate position)
        {
            return _actualScene18.Assets.LocalAddons98.RigidCompounds98.GetValueOrDefault(key)?.Rotary?.CenterOnCell == true
                ? SnapClassicCellCenter98(position)
                : position;
        }

        private SurveyorNativeCoordinate SnapImportedScenery98(SurveyorNativeKuid key, SurveyorNativeCoordinate position,
            SurveyorNativeCoordinate? current = null)
        {
            if (_actualScene18.Assets.LocalAddons98.SceneryGroundOpenings98.GetValueOrDefault(key)?.CenterOnCell != true)
                return position;
            if (current is { } prior && prior.SectorX == position.SectorX && prior.SectorY == position.SectorY &&
                prior.XBits == position.XBits && prior.YBits == position.YBits)
                return position;
            return SnapClassicCellCenter98(position);
        }

        private SurveyorNativeCoordinate SnapClassicCellCenter98(SurveyorNativeCoordinate position)
        {
            // ANG1 0x4d9cc4 defaults to 10 m. The mode-2 pose at 0x4cf940 floors the
            // two local axes and adds half a cell before the native ground height query.
            var (sectorX, x) = Center(position.SectorX, position.X);
            var (sectorY, y) = Center(position.SectorY, position.Y);
            uint sector = (ushort)sectorX | ((uint)(ushort)sectorY << 16);
            if (!_terrainScene.Current.NativeBoards.TryGetValue(sector, out var board))
                throw new InvalidOperationException("The snapped Classic actor has no loaded ground board.");
            return SurveyorNativeCoordinate.FromLocal(sectorX, sectorY, x, y, board.Height(x, y));

            static (short Sector, float Local) Center(short sector, float local)
            {
                float center = MathF.Floor(local / 10f) * 10f + 5f;
                int offset = (int)MathF.Floor(center / 720f);
                return (checked((short)(sector + offset)), center - offset * 720f);
            }
        }

        private SurveyorEditorActor CreateCompound98(bool session, SurveyorNativeKuid key,
            SurveyorS1Resource resource, SurveyorCompositeShape98 shape, SurveyorNativeCoordinate position,
            uint requestedYaw, byte layer)
        {
            position = SnapImportedRotary98(key, position);
            uint yaw = resource.SnapYaw(requestedYaw);
            var plan = shape.Place(shape.PlacementArchive, position, yaw);
            string? name = shape.Kind == "industry" ? NextIndustryName98(shape) : null;
            SurveyorEditorActor created = default;
            AuthorJunctionTrack27("Create original attached object", () =>
            {
                var track = _routeTrack18.CreateCompositeTracks98(plan, layer);
                created = new(session, Source(session).CreateCompound98(key, shape, position, yaw, layer, track, name));
                _routeTrack18.RefreshCompoundCurveOwners98();
                Selection = created;
            });
            return created;
        }

        private string NextIndustryName98(SurveyorCompositeShape98 shape)
        {
            string first = SurveyorCompositeObs98.Name(shape.OriginalObs.ToArray());
            if (!first.EndsWith(" 1", StringComparison.Ordinal))
                throw new InvalidDataException("The original industry template lacks its initial numbered name.");
            string prefix = first[..^1];
            uint highest = 0;
            void Inspect(string member, SurveyorS1Source source)
            {
                foreach (var actor in NativeObsPopulation93.ReadBank93(member, source.CaptureBytes98()))
                    if (actor.Name.StartsWith(prefix, StringComparison.Ordinal) &&
                        uint.TryParse(actor.Name.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out uint suffix))
                        highest = Math.Max(highest, suffix);
            }

            Inspect("route/mapfile.obs", _route);
            Inspect("session/profile.obs", _session);
            return prefix + checked(highest + 1).ToString(CultureInfo.InvariantCulture);
        }

        internal (uint[] Spans,(uint Knot,byte? Side)[]? Knots) ClipboardCompoundProof04(SurveyorEditorActor actor,SurveyorNativeActor record)
        {
            if(!SurveyorCompositeObs98.IsSupportedTag(record.Tag)||CompoundShape98(record.Asset) is not { } shape)
                return ([],null);
            var (spans,installed)=Source(actor.Session).CompoundMoveOwners98(actor.Id);
            try
            {
                var plan=shape.Place(shape.PlacementArchive,record.Position,record.YawBits);
                return (spans,_routeTrack18.ReadCompositeKnots04(plan,spans,record.Layer,installed));
            }
            catch(Exception error) when(error is InvalidDataException or NotSupportedException or KeyNotFoundException or ArgumentException)
            {
                return (spans,null);
            }
        }

        internal bool CanReuseCompoundSocket04(uint point,SurveyorNativeKuid resource,byte externalSide)
        {
            try
            {
                var ports=_routeTrack18.PointPorts20(point);
                if(ports.Count!=1||ports[0].Side==externalSide||!CanAttachSpline97f11(point,resource))return false;
                RequireUnoccupiedSplinePoint98(point);
                PointEditable20(point);
                return true;
            }
            catch(Exception error) when(error is InvalidOperationException or InvalidDataException or NotSupportedException or KeyNotFoundException or ArgumentException)
            {
                return false;
            }
        }

        private void DeleteCompound98(SurveyorEditorActor actor, byte layer)
        {
            uint[] spans = Source(actor.Session).CompoundSpans98(actor.Id);
            foreach (uint handle in spans) RequireUnoccupiedSplineStretch98(handle);
            AuthorJunctionTrack27("Delete original attached object", () =>
            {
                _routeTrack18.DeleteCompositeTracks98(spans, layer);
                Source(actor.Session).DeleteCompound98(actor.Id);
                if (Selection == actor) Selection = null;
            });
        }

        private void MoveCompound98(SurveyorEditorActor actor, SurveyorNativeActor current,
            SurveyorNativeCoordinate position, uint? requestedYaw, uint? heightOffset = null)
        {
            var shape = CompoundShape98(current.Asset) ?? throw new NotSupportedException("No original attached object layout.");
            position = SnapImportedRotary98(current.Asset, position);
            uint yaw = requestedYaw is uint angle ? _resources.Resolve(current.Asset).SnapYaw(angle) : current.YawBits;
            if (position == current.Position && yaw == current.YawBits &&
                (heightOffset is null || heightOffset.Value == current.Rotation2Bits)) return;
            var (spans, installed) = Source(actor.Session).CompoundMoveOwners98(actor.Id);
            foreach (uint handle in spans) RequireUnoccupiedSplineStretch98(handle);
            var plan = shape.Place(shape.PlacementArchive, position, yaw);
            AuthorJunctionTrack27("Move original attached object", () =>
            {
                _routeTrack18.MoveCompositeTracks98(plan, spans, current.Layer, installed);
                Source(actor.Session).SetCompoundPose98(actor.Id, position, yaw, heightOffset);
            });
        }
    }
}
#endif
