"""Keep a vertex shared by the interior and exterior of a terrain cut plane."""

edit("TerrainOpenings.Kernel21.cs", """                        var keep=new List<float[]>(); var reject=new List<float[]>();
                        for(int k=0;k<inside.Count;k++)
                        {
                            float[] a=inside[k],b=inside[(k+1)%inside.Count];
                            float da=Vector3.Dot(Pos(a)-v.Origin,v.Normals[plane])-v.Limits[plane];
                            float db=Vector3.Dot(Pos(b)-v.Origin,v.Normals[plane])-v.Limits[plane];
                            (da<=0?keep:reject).Add(a);
                            if((da<0 && db>0)||(da>0 && db<0))
                            {
                                float t=da/(da-db); var edge=new float[stride];
                                for(int c=0;c<stride;c++) edge[c]=a[c]+t*(b[c]-a[c]);
                                keep.Add(edge); reject.Add(edge);
                            }
                        }
                        if(reject.Count>=3) outside.Add(reject);""", """                        var keep=new List<float[]>(); var reject=new List<float[]>();
                        bool hasOutside = false;
                        for(int k=0;k<inside.Count;k++)
                        {
                            float[] a=inside[k],b=inside[(k+1)%inside.Count];
                            float da=Vector3.Dot(Pos(a)-v.Origin,v.Normals[plane])-v.Limits[plane];
                            float db=Vector3.Dot(Pos(b)-v.Origin,v.Normals[plane])-v.Limits[plane];
                            // A vertex on the plane closes both pieces of the split polygon.
                            if(da<=0) keep.Add(a);
                            if(da>=0) reject.Add(a);
                            if(da>0) hasOutside = true;
                            if((da<0 && db>0)||(da>0 && db<0))
                            {
                                float t=da/(da-db); var edge=new float[stride];
                                for(int c=0;c<stride;c++) edge[c]=a[c]+t*(b[c]-a[c]);
                                keep.Add(edge); reject.Add(edge);
                            }
                        }
                        if(hasOutside && reject.Count>=3) outside.Add(reject);""")
