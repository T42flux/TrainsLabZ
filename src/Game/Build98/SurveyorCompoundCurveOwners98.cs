#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20
{
    public sealed partial class SurveyorSourceGeometry20
    {
        private Func<IReadOnlyList<NativeRouteResourceAcquisition.SceneOwner>>? _editorCompoundOwners98;

        internal void BindEditorCompoundOwners98(Func<IReadOnlyList<NativeRouteResourceAcquisition.SceneOwner>> source)
            => _editorCompoundOwners98 = source;

        private IReadOnlyList<NativeRouteResourceAcquisition.SceneOwner> EditorCompoundOwners98(
            NativeRouteResourceOwner resources, IReadOnlyList<NativeRouteResourceAcquisition.SceneOwner> original)
        {
            if (_editorCompoundOwners98 is null) return original;
            var currentLinks = resources.Source.Links;
            var all = original.Where(owner => owner.Handles.Any(currentLinks.ContainsKey)).ToList();
            var known = all.SelectMany(owner => owner.Handles.Select(handle => (handle, owner)))
                .ToDictionary(item => item.handle, item => item.owner);
            foreach (var owner in _editorCompoundOwners98())
            {
                // Graph transactions prepare candidate TRK before publishing OBS.
                // During deletion/undo the retiring actor may still be current here.
                if (!owner.Handles.All(currentLinks.ContainsKey)) continue;
                var overlaps = owner.Handles.Where(known.ContainsKey).ToArray();
                if (overlaps.Length != 0)
                {
                    var prior = known[overlaps[0]];
                    if (prior.Tag != owner.Tag || prior.Kuid != owner.Kuid ||
                        !prior.Handles.ToHashSet().SetEquals(owner.Handles))
                        throw new InvalidDataException("The live compound partly aliases a second shape owner.");
                    continue;
                }
                all.Add(owner);
                foreach (uint handle in owner.Handles) known.Add(handle, owner);
            }
            return all;
        }
    }

    public sealed partial class SurveyorTrackGraph20
    {
        internal void RefreshCompoundCurveOwners98()
        {
            Owner();
            CurrentSource20 = (_source20 ?? throw new InvalidOperationException("Missing actual compound curve owner.")).Build(_bytes);
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        private long _compoundRouteGeneration98 = -1, _compoundSessionGeneration98 = -1;
        private IReadOnlyList<NativeRouteResourceAcquisition.SceneOwner> _compoundCurveOwners98 = [];

        private long _rotaryRouteGeneration98 = -1, _rotarySessionGeneration98 = -1;
        private LocalRotaryTurntable98.Cut[] _rotaryCuts98 = [];

        private IReadOnlyList<LocalRotaryTurntable98.Cut> ReadRotaryTerrainCuts98()
        {
            var assets = _actualScene18.Assets;
            if (!ClassicSceneryGroundOpening98.HasInstalledCuts(assets)) return [];
            if (_route.Generation != _rotaryRouteGeneration98 || _session.Generation != _rotarySessionGeneration98)
            {
                var route = NativeObsPopulation93.ReadBank93("route/mapfile.obs", _route.CaptureBytes98());
                var session = NativeObsPopulation93.ReadBank93("session/profile.obs", _session.CaptureBytes98());
                _rotaryCuts98 = ClassicSceneryGroundOpening98.TerrainCuts(assets, route.Concat(session));
                _rotaryRouteGeneration98 = _route.Generation;
                _rotarySessionGeneration98 = _session.Generation;
            }
            return _rotaryCuts98;
        }

        private IReadOnlyList<NativeRouteResourceAcquisition.SceneOwner> ReadEditorCompoundCurveOwners98()
        {
            if (_route.Generation == _compoundRouteGeneration98 && _session.Generation == _compoundSessionGeneration98)
                return _compoundCurveOwners98;
            var result = new List<NativeRouteResourceAcquisition.SceneOwner>();
            void Inspect(SurveyorS1Source source, string bank)
            {
                byte[] bytes = source.CaptureBytes98();
                foreach (var row in new SurveyorNativeRecords(bytes, 0, 9).Records)
                {
                    if (!SurveyorCompositeObs98.IsSupportedTag(row.Tag) ||
                        CompoundShape98(row.Asset) is null || !_resources.TryResolve97(row.Asset, out var model)) continue;
                    var (handles, _) = SurveyorCompoundExternalJoin98.ReadMoveOwners(bytes, row);
                    if (handles.Length == 0) continue;
                    result.Add(new(System.Text.Encoding.ASCII.GetString(BitConverter.GetBytes(row.Tag)),
                        row.Offset + 4, NativeDomainBytes93.Kuid(row.Asset), handles, System.Array.Empty<int>())
                    {
                        Bank98 = bank,
                        ModelMeshIds98 = model.Pieces.Select(p => p.MeshId).Distinct().ToArray()
                    });
                }
            }
            Inspect(_route, "route");
            Inspect(_session, "session");
            _compoundCurveOwners98 = result.AsReadOnly();
            _compoundRouteGeneration98 = _route.Generation;
            _compoundSessionGeneration98 = _session.Generation;
            return _compoundCurveOwners98;
        }
    }
}
#endif
