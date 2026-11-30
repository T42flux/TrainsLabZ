using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Normal-play contact producer in the same rail/body frame as the
/// renderer. Authored handles and independent momenta remain native owners;
/// physical dimensions are measured in the world metres the player sees.</summary>
public sealed partial class NativeDrawnVehicleContacts
{
    private readonly NativeAuthoredWorldBinding _binding;
    private readonly TrainSim _world;
    private readonly TrackNetwork _network;
    private readonly NativeRailPoseMap _poses;
    private readonly VehicleTrackGeometry _bodies;
    private readonly Dictionary<NativeSourceVehicleGeometry.Vehicle,TrainVehicle> _cars;
    private readonly Dictionary<NativeMotionVehicle,NativeSourceVehicleGeometry.Vehicle> _motion;
    private readonly Dictionary<NativeSourceVehicleGeometry.Vehicle,
        (NativeTrackCoordinate Coordinate,Quaternion Attitude,VehicleTrackGeometry.Frame Frame)> _frames=[];
    // Reused per-step solve storage. These buffers only remove the per-pass allocations the
    // previous implementation made (two pair arrays per car, three lists and two dictionaries
    // per pass, a solution dictionary per pass); every expression that produces a number is
    // the same double arithmetic in the same order.
    private readonly List<(NativeMotionVehicle A,NativeMotionVehicle B,double Gap,double Error)> _candidates=[];
    private readonly List<(NativeMotionVehicle A,NativeMotionVehicle B,double Ja,double Jb,double Error)> _rows=[];
    private readonly Dictionary<NativeMotionVehicle,int> _rowOf=[];
    private readonly Dictionary<NativeMotionVehicle,double> _corrections=[];
    private readonly Dictionary<NativeMotionVehicle,(double Prediction,VehicleTrackGeometry.Frame Frame,
        double PreviousPrediction,VehicleTrackGeometry.Frame PreviousFrame,bool HasPrevious)> _predicted=[];
    private readonly Dictionary<NativeMotionVehicle,(int First,int Last)> _nodeRows=[];
    private double[] _diag=[],_lower=[],_upper=[],_upperPrime=[],_rhs=[],_solution=[];
    private double[,] _dense=new double[0,0];
    /// <summary>Loading policy, not an extra gameplay solver: settle the exported
    /// stationary consist on the drawn rail domain before it becomes visible.
    /// Work on temporary motion rows so no momentum, impulses, audio or timers
    /// are manufactured. Original seeds remain immutable provenance.</summary>
    public void SettleInitial()
    {
        var geometry=_binding.Geometry;
        var actual=_cars.Keys.Select(g=>g.Motion).ToArray();
        if(actual.Any(m=>m.MomentumKgMps!=0))
            throw new InvalidOperationException("Initial contact placement cannot replace moving state.");
        var rows=actual.ToDictionary(m=>m,m=>new NativeMotionVehicle
        {Id=m.Id,MassKg=m.MassKg,SlackMeters=m.SlackMeters,FrontConnected=m.FrontConnected,RearConnected=m.RearConnected});
        foreach(var m in actual)
        {
            rows[m].Front=m.Front is {} f?rows[f]:null;
            rows[m].Rear=m.Rear is {} b?rows[b]:null;
        }
        for(int pass=0;pass<96;pass++)
        {
            float error=0;
            foreach(var m in actual)
            {
                var row=rows[m];row.PredictionMeters=0;
                row.FrontGapMeters=m.Front is {} f?geometry.MeasureContactGap(m,f):0;
                row.RearGapMeters=m.Rear is {} b?geometry.MeasureContactGap(m,b):0;
                foreach(double gap in new[]{row.FrontGapMeters,row.RearGapMeters})
                    error=Math.Max(error,(float)Math.Max(-gap,gap-m.SlackMeters));
            }
            if(error<.006f)break;
            NativeCouplerMotion.Solve(rows.Values.ToArray(),1f);
            foreach(var m in actual)geometry.Move(m,rows[m].PredictionMeters);
        }
        // Seed the same current contact stores the first real Move phase uses.
        foreach(var m in actual)
        {
            if(m.Front is {} f)m.FrontGapMeters=geometry.MeasureContactGap(m,f);
            if(m.Rear is {} b)m.RearGapMeters=geometry.MeasureContactGap(m,b);
        }
        foreach(var geometryOwner in _cars.Keys)
        {
            geometryOwner.State.TotalRequestedDistance=0;
            geometryOwner.State.DistanceSinceRefresh=0;
        }
    }
    internal NativeRailPoseMap RailPoses97f11 => _poses;

    public NativeDrawnVehicleContacts(SceneAssets assets,TrainSim world)
    {
        _world=world;_binding=world.AuthoredGeometry!;_network=world.Network;
        _poses=new(assets,_network,_binding.Route.Route);
        _support32=new(assets,_network);_bodies=new(_network,_support32);
        _cars=world.Trains.SelectMany(t=>t.Vehicles).ToDictionary(v=>v.SourceGeometry!);
        _motion=_cars.Keys.ToDictionary(g=>g.Motion);
    }
    public NativeSectorPoint Point(NativeSourceVehicleGeometry.Vehicle geometry,NativeVehiclePoint kind)
    {
        var car=Car(geometry);
        if(_world.TryGetNativeOffTrack(car,out var free))
        {
            // This normal scene contact adapter can be queried between the
            // admitted coordinate clear and FirstPost's reciprocal peer clear.
            // Use the real free actor, never a fitted/previous rail frame.
            float offset=kind switch
            {
                NativeVehiclePoint.FrontCoupler=>geometry.Offsets.FrontCoupler,
                NativeVehiclePoint.RearCoupler=>-geometry.Offsets.RearCoupler,
                _=>0,
            };
            var delta=NativeActorFrameRotation.Rotate(free.ActorOrientation,new(0,-offset,0));
            return new(free.Sector,free.ActorPosition+delta);
        }
        var body=Frame(geometry,geometry.Coordinate);
        return new(0,NativeVehicleRenderPlacement.ToNative(Endpoint(geometry,body,kind)));
    }

    private static Vector3 Endpoint(NativeSourceVehicleGeometry.Vehicle geometry,
        VehicleTrackGeometry.Frame body,NativeVehiclePoint kind)
    {
        float offset=kind switch
        {
            NativeVehiclePoint.FrontCoupler=>geometry.Offsets.FrontCoupler,
            NativeVehiclePoint.RearCoupler=>-geometry.Offsets.RearCoupler,
            _=>0,
        };
        return Runtime.Trains.ScalarGeometryKernel.Endpoint(body.Position,body.Rotation,offset);
    }

    private VehicleTrackGeometry.Frame Frame(NativeSourceVehicleGeometry.Vehicle geometry,NativeTrackCoordinate coordinate)
    {
        var car=Car(geometry);
        var native=_binding.Geometry.EnsureBody(geometry);
        if(_frames.TryGetValue(geometry,out var cached)&&cached.Coordinate==coordinate&&cached.Attitude==native.Orientation)
            return cached.Frame;
        if(!_poses.TryPrepareResolution(coordinate,out var prepared))
            throw new InvalidDataException("No drawn rail path for physical contact of "+car.SourceKey);
        var pose=prepared.Resolve();
        var tangent=_network.DirectionAt(pose);
        int nose=NativeVisualPlacement.NoseSign(native.Orientation,tangent);
        var body=_bodies.Body(pose,nose,car.SourceParts);
        var route=_binding.Route.Route;
        var a=route.SamplePoint(NativeTrackTraversal.Advance(route,geometry.Coordinate,geometry.Offsets.Bogie0).Coordinate);
        var b=route.SamplePoint(NativeTrackTraversal.Advance(route,geometry.Coordinate,geometry.Offsets.Bogie1).Coordinate);
        var nativeRail=NativeBodyOrientation.FromBogiePoints(a,b,geometry.SpanHeightFlag);
        var rail=body.NativeOrientation??NativeVisualPlacement.RailFrame(tangent*nose,Vector3.UnitY);
        var preparedFrame=Runtime.Trains.ScalarGeometryKernel.Prepare(new Runtime.Trains.GeometryInput(
            body.Position,rail,nativeRail,native.Orientation));
        var frame=new VehicleTrackGeometry.Frame(preparedFrame.Position,preparedFrame.Rotation);
        _frames[geometry]=(coordinate,native.Orientation,frame);
        return frame;
    }

    private TrainVehicle Car(NativeSourceVehicleGeometry.Vehicle geometry)
    {
        if(_cars.TryGetValue(geometry,out var car))return car;
        if(_world.NativeWorld is not {} native)
            throw new InvalidDataException("Drawn contact has no installed movement world.");
        car=FindCarOnMiss(native.MovementWorldOrder,geometry);
        if(car is null||!ReferenceEquals(car.SourceGeometry,geometry)||
            !_binding.Geometry.Vehicles.Contains(geometry))
            throw new InvalidDataException("Drawn contact has no admitted current source vehicle owner.");
        // Only the installed movement/geometry owners admit this cache row.
        // A prepared proposal cannot reach it: there is no frame inside the
        // synchronous append transaction, and rollback unpublishes geometry.
        _cars.Add(geometry,car);_motion.Add(geometry.Motion,geometry);
        return car;
    }

    private NativeSourceVehicleGeometry.Vehicle Geometry(NativeMotionVehicle motion)
    {
        if(_motion.TryGetValue(motion,out var geometry))return geometry;
        geometry=FindGeometryOnMiss(motion);
        _=Car(geometry);return geometry;
    }

    // Capturing predicates belong to the miss path. Keeping them in Car/Geometry
    // allocated a display-class even when the first dictionary lookup succeeded.
    private static TrainVehicle? FindCarOnMiss(IReadOnlyList<TrainVehicle> cars,
        NativeSourceVehicleGeometry.Vehicle geometry)
        =>cars.SingleOrDefault(c=>ReferenceEquals(c.SourceGeometry,geometry));
    private NativeSourceVehicleGeometry.Vehicle FindGeometryOnMiss(NativeMotionVehicle motion)
        =>_binding.Geometry.Vehicles.SingleOrDefault(g=>ReferenceEquals(g.Motion,motion))
            ??throw new InvalidDataException("Drawn prediction has no installed native geometry owner.");

    /// <summary>Resolve the nonlinear drawn-body contacts on predicted coordinates
    /// before committing independent momenta. The recovered linear solver remains
    /// the first pass; this scene-geometry pass prevents its smoothed source-domain
    /// gap approximation from allowing visible penetration on fitted curves.</summary>
    public void Constrain(IReadOnlyList<NativeMotionVehicle> order)
    {
        // The retained drawn-frame cache (see Frame) is NOT cleared here any more. It is keyed
        // by the authored coordinate plus the retained native attitude, which is the complete
        // key for that producer, so clearing it at the top of every step only guaranteed that
        // no entry could ever survive from Refresh to the solve or from one step to the next:
        // a stationary consist rebuilt the same drawn body/bogie frames on every frame. The
        // previous comment claimed the clear invalidated frames after a mutable track/deck
        // update, but this instance's pose map and drawn-rail body producer are the same
        // immutable owners such an update would have to rebuild, so the clear could not have
        // made that case correct. A genuinely in-place deck owner must call InvalidateFrames().
        _predicted.Clear();
        // EnsureBody can invoke BodyPublished on a restored/admitted lazy car,
        // including derail admission. Do not extend the old one-entry reuse
        // across any such first publication anywhere in this solve.
        bool retainPrevious=_binding.Geometry.Vehicles.All(v=>v.Body is not null);
        BeginPreparation32(order.Count,retainPrevious);
        VehicleTrackGeometry.Frame Predicted(NativeMotionVehicle m)
        {
            bool found=_predicted.TryGetValue(m,out var cached);
            if(found)
            {
                if(cached.Prediction==m.PredictionMeters)return cached.Frame;
                if(retainPrevious&&cached.HasPrevious&&
                    cached.PreviousPrediction==m.PredictionMeters&&
                    BitConverter.DoubleToInt64Bits(cached.PreviousPrediction)==BitConverter.DoubleToInt64Bits(m.PredictionMeters))
                {
                    // A finite-difference row alternates the baseline and its
                    // epsilon probe. Retain both instead of rebuilding the same
                    // body whenever the neighbouring row restores the baseline.
                    // This cache is cleared for EVERY Constrain call and the
                    // all-published guard excludes lazy publication callbacks.
                    _predicted[m]=(cached.PreviousPrediction,cached.PreviousFrame,
                        cached.Prediction,cached.Frame,true);
                    return cached.PreviousFrame;
                }
            }
            if(TryPreparedFrame32(m,out var preparedFrame))
            {
                _predicted[m]=(m.PredictionMeters,preparedFrame,cached.Prediction,cached.Frame,found);
                return preparedFrame;
            }
            var geometry=Geometry(m);
            var coordinate=NativeTrackTraversal.Advance(_binding.Route.Route,geometry.Coordinate,(float)m.PredictionMeters).Coordinate;
            var frame=Frame(geometry,coordinate);
            _predicted[m]=(m.PredictionMeters,frame,cached.Prediction,cached.Frame,found);return frame;
        }
        double Gap(NativeMotionVehicle a,NativeMotionVehicle b)
        {
            var af=Predicted(a);var bf=Predicted(b);
            Vector3 own=Endpoint(Geometry(a),af,a.Front==b?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler);
            Vector3 peer=Endpoint(Geometry(b),bf,b.Front==a?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler);
            return NativeMotionGeometry.MeasureGap(af.Position,own,peer);
        }
        _rowOf.Clear();
        for(int i=0;i<order.Count;i++)_rowOf[order[i]]=i;
        bool OnRail(NativeMotionVehicle m)=>Geometry(m).Coordinate.Edge>=0&&!_world.TryGetNativeOffTrack(Car(Geometry(m)),out _);
        double Error(double gap,NativeMotionVehicle a,NativeMotionVehicle b)
            =>gap<0?gap:(a.Front==b?a.FrontConnected:a.RearConnected)
                ?Math.Max(0,gap-Math.Min(a.SlackMeters,b.SlackMeters)):0;
        // Solve the active chain together. Pair-at-a-time projection converges
        // too slowly for long, heavy consists and leaves compression behind at
        // a curve exit. J M^-1 J^T gives a mass-weighted position correction.
        for(int pass=0;pass<16;pass++)
        {
            PrepareBaselines32(order);
            _candidates.Clear();
            double worst=0;
            foreach(var a in order)
            for(int side=0;side<2;side++)
            {
                var b=side==0?a.Front:a.Rear;
                if(b is null || _rowOf[a]>=_rowOf[b]||!OnRail(a)||!OnRail(b))continue;
                double gap=Gap(a,b),error=Error(gap,a,b);
                _candidates.Add((a,b,gap,error));worst=Math.Max(worst,Math.Abs(error));
            }
            if(worst<.003)break;
            PrepareEpsilons32();
            _rows.Clear();
            foreach(var row in _candidates)
            {
                var a=row.A;var b=row.B;
                bool connected=a.Front==b?a.FrontConnected:a.RearConnected;
                if(row.Gap>.004 && (!connected || row.Gap<Math.Min(a.SlackMeters,b.SlackMeters)-.004))continue;
                double pa=a.PredictionMeters,pb=b.PredictionMeters;
                const double epsilon=.01;
                a.PredictionMeters=pa+epsilon;double da=(Gap(a,b)-row.Gap)/epsilon;a.PredictionMeters=pa;
                b.PredictionMeters=pb+epsilon;double db=(Gap(a,b)-row.Gap)/epsilon;b.PredictionMeters=pb;
                if(Weight(a)*da*da+Weight(b)*db*db>1e-12)
                    _rows.Add((a,b,da,db,row.Error));
            }
            int count=_rows.Count;if(count==0)break;
            // Offline differential capture (null in gameplay): one line per solved pass with
            // the exact rows the solve is about to use.
            if(DifferentialCapturePath83 is {} capturePath)CaptureRows83(capturePath,count);
            // Exact ordered banded solve first; the dense Gauss-Jordan below remains the
            // refusal path for any row graph whose band precondition cannot be proven.
            if(!SolveBanded(count)&&!SolveDense(count))break;
            _corrections.Clear();
            foreach(var m in order)_corrections[m]=0d;
            for(int i=0;i<count;i++)
            {
                var row=_rows[i];double impulse=_solution[i];
                _corrections[row.A]+=Weight(row.A)*row.Ja*impulse;
                _corrections[row.B]+=Weight(row.B)*row.Jb*impulse;
            }
            foreach(var m in order)m.PredictionMeters+=Math.Clamp(_corrections[m],-.5,.5);
        }
        PrepareBaselines32(order);
        double remaining=0;
        foreach(var a in order)
        for(int side=0;side<2;side++)
        {
            var b=side==0?a.Front:a.Rear;
            if(b is not null&&_rowOf[a]<_rowOf[b]&&OnRail(a)&&OnRail(b))
                remaining=Math.Max(remaining,Math.Abs(Error(Gap(a,b),a,b)));
        }
        _binding.Geometry.LastPredictedContactError=remaining;

    }

    /// <summary>Drop the retained drawn body frames. Only an owner that replaces the drawn
    /// rail path/deck in place needs this; a route reload builds a new pose map and producer.</summary>
    public void InvalidateFrames()=>_frames.Clear();

    /// <summary>Optional differential capture path. When set, every solved pass appends one
    /// line (<c>count;aId,bId,ja,jb,error,wa,wb|...</c>) with the exact rows the solve used, so
    /// the offline check in this patch directory can compare the banded result against the
    /// previous dense result on the ACTUAL Outback chain. Null by default; gameplay never sets
    /// it and nothing is formatted unless a pass is captured.</summary>
    public string? DifferentialCapturePath83 { get; set; }

    private void CaptureRows83(string path,int count)
    {
        var text=new System.Text.StringBuilder(32+count*80);
        text.Append(count.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(';');
        for(int i=0;i<count;i++)
        {
            var r=_rows[i];
            if(i!=0)text.Append('|');
            text.Append(r.A.Id).Append(',').Append(r.B.Id).Append(',')
                .Append(Number(r.Ja)).Append(',').Append(Number(r.Jb)).Append(',')
                .Append(Number(r.Error)).Append(',').Append(Number(Weight(r.A))).Append(',')
                .Append(Number(Weight(r.B)));
        }
        text.AppendLine();
        System.IO.File.AppendAllText(path,text.ToString());

        static string Number(double value)
            =>value.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>The mass weight J M^-1 J^T uses; unchanged from the pair-pass version.</summary>
    private static double Weight(NativeMotionVehicle m)
        =>m.Frozen||m.MotionBlockerWord!=0||!m.HasControls||!m.HasManager?0:1/m.MassKg;

    /// <summary>One assembled normal-matrix entry, computed exactly as the dense path did.</summary>
    private double MatrixEntry(int i,int j)
    {
        var x=_rows[i];var y=_rows[j];double value=0;
        if(x.A==y.A)value+=Weight(x.A)*x.Ja*y.Ja;
        if(x.A==y.B)value+=Weight(x.A)*x.Ja*y.Jb;
        if(x.B==y.A)value+=Weight(x.B)*x.Jb*y.Ja;
        if(x.B==y.B)value+=Weight(x.B)*x.Jb*y.Jb;
        return value;
    }

    private void EnsureScratch(int count)
    {
        if(_solution.Length>=count)return;
        int size=Math.Max(count,Math.Max(16,_solution.Length*2));
        _diag=new double[size];_lower=new double[size];_upper=new double[size];
        _upperPrime=new double[size];_rhs=new double[size];_solution=new double[size];
    }

    /// <summary>Exact banded solve of the same normal equations. Two rows of J M^-1 J^T can
    /// only couple through a shared vehicle, and for a coupled chain those rows are adjacent
    /// in the manager order, so the matrix is tridiagonal in ROW order. That precondition is
    /// verified from the actual row graph before anything is solved; any other graph refuses
    /// (false) and the original dense path runs. The elimination refuses the same degenerate
    /// pivot the dense test calls singular, and the assembled residual is verified before the
    /// result is accepted, so a numerically surprising solve also falls back.</summary>
    private bool SolveBanded(int count)
    {
        EnsureScratch(count);
        _nodeRows.Clear();
        for(int i=0;i<count;i++){Touch(_rows[i].A,i);Touch(_rows[i].B,i);}
        foreach(var span in _nodeRows.Values)
            if(span.Last-span.First>1)return false;
        for(int i=0;i<count;i++)
        {
            _diag[i]=MatrixEntry(i,i);_rhs[i]=-_rows[i].Error;
            _lower[i]=i>0?MatrixEntry(i,i-1):0;
            _upper[i]=i+1<count?MatrixEntry(i,i+1):0;
        }
        for(int i=0;i<count;i++)
        {
            double denominator=_diag[i]-(i>0?_lower[i]*_upperPrime[i-1]:0);
            if(!(Math.Abs(denominator)>=1e-13))return false;
            _upperPrime[i]=i+1<count?_upper[i]/denominator:0;
            _rhs[i]=(_rhs[i]-(i>0?_lower[i]*_rhs[i-1]:0))/denominator;
        }
        _solution[count-1]=_rhs[count-1];
        for(int i=count-2;i>=0;i--)_solution[i]=_rhs[i]-_upperPrime[i]*_solution[i+1];
        double residual=0,scale=1;
        for(int i=0;i<count;i++)
        {
            double value=_diag[i]*_solution[i]
                +(i>0?_lower[i]*_solution[i-1]:0)
                +(i+1<count?_upper[i]*_solution[i+1]:0);
            double expected=-_rows[i].Error;
            scale=Math.Max(scale,Math.Abs(expected));
            residual=Math.Max(residual,Math.Abs(expected-value));
        }
        return residual<=1e-9*scale;

        void Touch(NativeMotionVehicle m,int row)
        {
            if(_nodeRows.TryGetValue(m,out var span))_nodeRows[m]=(span.First,row);
            else _nodeRows[m]=(row,row);
        }
    }

    /// <summary>The dense Gauss-Jordan fallback keeps its arithmetic and pivot order;
    /// row/coefficient storage is reused. Returns false on the same
    /// singular pivot the previous implementation broke out of the pass loop on.</summary>
    private bool SolveDense(int count)
    {
        EnsureScratch(count);
        // Every active coefficient and RHS is freshly assigned below. Retain
        // numeric capacity only; do not change row order, pivoting or live mass
        // reads. The fallback is synchronous and invokes no callbacks.
        if(_dense.GetLength(0)<count)
        {
            int size=Math.Max(count,Math.Max(16,_dense.GetLength(0)*2));
            _dense=new double[size,size+1];
        }
        var matrix=_dense;
        for(int i=0;i<count;i++)
        {
            var x=_rows[i];matrix[i,count]=-x.Error;
            for(int j=0;j<count;j++)
            {
                var y=_rows[j];double value=0;
                if(x.A==y.A)value+=Weight(x.A)*x.Ja*y.Ja;
                if(x.A==y.B)value+=Weight(x.A)*x.Ja*y.Jb;
                if(x.B==y.A)value+=Weight(x.B)*x.Jb*y.Ja;
                if(x.B==y.B)value+=Weight(x.B)*x.Jb*y.Jb;
                matrix[i,j]=value;
            }
        }
        for(int col=0;col<count;col++)
        {
            int pivot=col;
            for(int row=col+1;row<count;row++)if(Math.Abs(matrix[row,col])>Math.Abs(matrix[pivot,col]))pivot=row;
            if(Math.Abs(matrix[pivot,col])<1e-13)return false;
            if(pivot!=col)for(int j=col;j<=count;j++)(matrix[col,j],matrix[pivot,j])=(matrix[pivot,j],matrix[col,j]);
            double diagonal=matrix[col,col];
            for(int j=col;j<=count;j++)matrix[col,j]/=diagonal;
            for(int row=0;row<count;row++)
            {
                if(row==col)continue;
                double factor=matrix[row,col];
                for(int j=col;j<=count;j++)matrix[row,j]-=factor*matrix[col,j];
            }
        }
        for(int i=0;i<count;i++)_solution[i]=matrix[i,count];
        return true;
    }
}
