#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Backend25;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;
#endif

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed record SurveyorDirectStockJunctionRetirement98(bool Session,uint Id,string OriginalRecordSha256);
}

#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    public sealed partial class SurveyorS1Source
    {
        private const uint StockJunctionTag98 = 0x6a6e4f62;
        private const string DirectStockJunctionDeleteLabel98 = "Delete original stock junction";
        private (bool Session,byte[] Bytes)? _directStockJunctionOriginal98;
        private Dictionary<uint,SurveyorNativeRecord>? _directStockJunctionOriginalRows98;
        private readonly Dictionary<uint,SurveyorDirectStockJunctionRetirement98> _directStockJunctionRetirements98 = new();
        private readonly HashSet<uint> _activeDirectStockJunctionRetirements98 = new();

        internal void BindDirectStockJunctionBaseline98(bool session,byte[] actualOriginalObs)
        {
            Ready();
            if (_directStockJunctionOriginal98 is { } prior)
            {
                if (session != prior.Session || !prior.Bytes.AsSpan().SequenceEqual(actualOriginalObs))
                    throw new InvalidDataException("Direct junction retirement has a different installed OBS bank.");
                return;
            }
            _directStockJunctionOriginal98 = (session,actualOriginalObs);
        }

        private static Dictionary<uint,SurveyorNativeRecord> StockJunctionOriginalRows98(byte[] obs)
            => Parse(obs).Records.Where(row => row.Tag == StockJunctionTag98).ToDictionary(row => row.Id);

        private static bool StockJunctionLayerBelongsToBank98(byte layer,bool session)
            => session ? layer is >=128 and <192 : layer < 64;

        private static string StockJunctionRecordHash98(byte[] obs,SurveyorNativeRecord row)
            => NativeBytes.Hash(obs.AsSpan(row.Offset,20+row.PayloadLength).ToArray());

        private static SurveyorDirectStockJunctionRetirement98[] RequireDirectStockJunctionRetirements98(
            IEnumerable<SurveyorDirectStockJunctionRetirement98> receipts,bool session,byte[] actualOriginalObs,
            IReadOnlyDictionary<uint,SurveyorNativeRecord> originalRows,IReadOnlyList<SurveyorNativeRecord> currentRows)
        {
            var candidate = receipts.ToArray();
            var ids = new HashSet<uint>();
            var current = currentRows.Select(row => row.Id).ToHashSet();
            foreach (var receipt in candidate)
            {
                if (receipt.Session != session || !ids.Add(receipt.Id) || current.Contains(receipt.Id) ||
                    !originalRows.TryGetValue(receipt.Id,out var original) ||
                    !StockJunctionLayerBelongsToBank98(SurveyorObsLayerAuthority25.Read(actualOriginalObs,original).Layer,session) ||
                    StockJunctionRecordHash98(actualOriginalObs,original) != receipt.OriginalRecordSha256)
                    throw new InvalidDataException("Direct stock junction retirement has a foreign, duplicate or live OBS identity.");
            }
            return candidate;
        }

        internal static void ValidateDirectStockJunctionRetirements98(
            IEnumerable<SurveyorDirectStockJunctionRetirement98> receipts,bool session,byte[] actualOriginalObs,byte[] currentObs)
            => RequireDirectStockJunctionRetirements98(receipts,session,actualOriginalObs,
                StockJunctionOriginalRows98(actualOriginalObs),Parse(currentObs).Records);

        internal void AdmitDirectStockJunctionRetirements98(
            IEnumerable<SurveyorDirectStockJunctionRetirement98> receipts,bool session,byte[] actualOriginalObs)
        {
            BindDirectStockJunctionBaseline98(session,actualOriginalObs);
            var matched = RequireDirectStockJunctionRetirements98(receipts,session,actualOriginalObs,
                _directStockJunctionOriginalRows98 ??= StockJunctionOriginalRows98(actualOriginalObs),_currentObsRows98);
            if (matched.Any(receipt => _directStockJunctionRetirements98.ContainsKey(receipt.Id)))
                throw new InvalidDataException("Direct stock junction retirement already admitted to this OBS owner.");
            foreach (var receipt in matched)
            {
                _directStockJunctionRetirements98.Add(receipt.Id,receipt);
                _activeDirectStockJunctionRetirements98.Add(receipt.Id);
            }
            Reservations();
        }

        internal bool HasDirectStockJunctionIdentity98(uint id)
        {
            Ready();
            return _directStockJunctionOriginal98 is { } baseline &&
                (_directStockJunctionOriginalRows98 ??= StockJunctionOriginalRows98(baseline.Bytes)).ContainsKey(id);
        }

        internal (byte Layer,SurveyorNativeCoordinate Position) ReadDirectStockJunctionPick98(uint id)
        {
            Ready();
            var current = ObsRow98(id);
            if (current.Tag != StockJunctionTag98)
                throw new InvalidDataException("Direct stock junction pick has a foreign OBS class.");
            var pose = SurveyorObsLayerAuthority25.Read(_bytes,current);
            return (pose.Layer,pose.Position);
        }

        internal void RetireDirectStockJunction98(uint id,string expectedRecordSha256)
        {
            Ready();
            if (StrokeOpen)
                throw new InvalidOperationException("Finish the current OBS edit before deleting a stock junction.");
            if (!HasDirectStockJunctionIdentity98(id) || _directStockJunctionOriginal98 is not { } baseline)
                throw new NotSupportedException("No exact installed OBS owner for this stock junction.");
            var original = _directStockJunctionOriginalRows98![id];
            var current = ObsRow98(id);
            if (current.Tag != StockJunctionTag98 || current.Asset != original.Asset ||
                !StockJunctionLayerBelongsToBank98(SurveyorObsLayerAuthority25.Read(baseline.Bytes,original).Layer,baseline.Session) ||
                !StockJunctionLayerBelongsToBank98(SurveyorObsLayerAuthority25.Read(_bytes,current).Layer,baseline.Session) ||
                StockJunctionRecordHash98(_bytes,current) != expectedRecordSha256)
                throw new InvalidOperationException("The picked original stock junction changed before deletion.");

            var receipt = new SurveyorDirectStockJunctionRetirement98(baseline.Session,id,StockJunctionRecordHash98(baseline.Bytes,original));
            Apply(WithMembership(_bytes,id,null),[id],DirectStockJunctionDeleteLabel98);
            _ids.Remove(id);
            _directStockJunctionRetirements98[id] = receipt;
            _activeDirectStockJunctionRetirements98.Add(id);
            Reservations();
        }

        internal string DirectStockJunctionCurrentHash98(uint id)
            => StockJunctionRecordHash98(_bytes,ObsRow98(id));

        internal bool WasDirectStockJunctionRetired98(uint id)
            => _activeDirectStockJunctionRetirements98.Contains(id) && !_currentObsRows98.Any(row => row.Id == id);

        internal IEnumerable<SurveyorDirectStockJunctionRetirement98> CurrentDirectStockJunctionRetirements98()
        {
            Ready();
            if (_activeDirectStockJunctionRetirements98.Count == 0) yield break;
            var present = _currentObsRows98.Select(row => row.Id).ToHashSet();
            foreach (uint id in _activeDirectStockJunctionRetirements98.OrderBy(id => id))
                if (!present.Contains(id)) yield return _directStockJunctionRetirements98[id];
        }

        private bool ValidateDirectStockJunctionRetirement98(byte[] original,SurveyorNativeRecord row,bool saving)
        {
            if (!WasDirectStockJunctionRetired98(row.Id)) return false;
            var receipt = _directStockJunctionRetirements98[row.Id];
            if (StockJunctionRecordHash98(original,row) == receipt.OriginalRecordSha256) return true;
            // A later editing session's own admitted baseline may already have
            // a layer or bridge pose change. ValidateSave has pinned that bank.
            return saving && original.AsSpan().SequenceEqual(_original) &&
                _directStockJunctionOriginalRows98![row.Id].Asset == row.Asset;
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        internal SurveyorDirectStockJunctionRetirement98[] CaptureDirectStockJunctionRetirements98()
        {
            Ready();
            return _route.CurrentDirectStockJunctionRetirements98()
                .Concat(_session.CurrentDirectStockJunctionRetirements98()).ToArray();
        }

        private IEnumerable<(SurveyorActorKey Key,Vector3 Position)> DirectStockJunctionPicks98()
        {
            foreach (var stock in StockJunctionRows98())
            {
                if (!(stock.Session ? AllowsSessionEditing : AllowsRouteEditing) ||
                    (LayerFlagsCached97f10(stock.Layer) & 6) != 0) continue;
                var source = Source(stock.Session);
                if (!source.HasDirectStockJunctionIdentity98(stock.Id)) continue;
                var (_,pose) = source.ReadDirectStockJunctionPick98(stock.Id);
                yield return (new(stock.Session,stock.Id),
                    new((float)(pose.SectorX*720d+pose.X),pose.Z,-(float)(pose.SectorY*720d+pose.Y)));
            }
        }

        private bool TryDeleteDirectStockJunction98(SurveyorEditorActor actor)
        {
            var source = Source(actor.Session);
            if (!source.HasDirectStockJunctionIdentity98(actor.Id)) return false;
            var (layer,_) = source.ReadDirectStockJunctionPick98(actor.Id);
            Destination(actor.Session,layer);
            string expectedHash = source.DirectStockJunctionCurrentHash98(actor.Id);
            // ANG1 0x48991c records an actor deletion. The bOnj destructor
            // releases the lever but never writes the topology bank.
            Change(actor.Session ? Domain.Session : Domain.Route,"Delete original stock junction",() =>
            {
                source.RetireDirectStockJunction98(actor.Id,expectedHash);
                if (Selection == actor) Selection = null;
            });
            return true;
        }
    }
}
#endif
