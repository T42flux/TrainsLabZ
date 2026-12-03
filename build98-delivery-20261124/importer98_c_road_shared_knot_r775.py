"""Keep mixed-projection road graph endpoints at the shared authored knot."""

edit("NativeTopologyGraph93.cs", '''        int Node(uint knot,string resource,Vector3 p)
''', '''        bool MixedRoadProjection(uint knot)
        {
            bool elevated = false, draped = false;
            foreach (uint handle in source.Knots[knot].Handles)
            {
                if (!source.Links.TryGetValue(handle, out var incident) ||
                    !actualOriginal.SplineAssets.TryGetValue(incident.Kuid, out var style) ||
                    SourceClass93(actualOriginal, incident, style) != "road") continue;
                if (exactCurrent.Projection!.Owners[handle].PreservesCurve) elevated = true;
                else draped = true;
            }
            return elevated && draped;
        }

        int Node(uint knot,string resource,Vector3 p)
''')

edit("NativeTopologyGraph93.cs", '''                a=new(pa.X+(short)sa*720f,pa.Z,-(pa.Y+(short)(sa>>16)*720f));b=new(pb.X+(short)sb*720f,pb.Z,-(pb.Y+(short)(sb>>16)*720f));
''', '''                // Both stretches share this saved topology owner. The ordinary stretch
                // still uses its individual terrain projection for interior samples.
                if (actualClass != "road" || !MixedRoadProjection(link.Start))
                    a = new(pa.X + (short)sa * 720f, pa.Z, -(pa.Y + (short)(sa >> 16) * 720f));
                if (actualClass != "road" || !MixedRoadProjection(link.End))
                    b = new(pb.X + (short)sb * 720f, pb.Z, -(pb.Y + (short)(sb >> 16) * 720f));
''')
