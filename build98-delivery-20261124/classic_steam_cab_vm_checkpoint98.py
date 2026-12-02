"""Use the selected prepared cab source when validating a cold VM continuation."""

edit("GslHost.InProcessRequestCheckpoint83.cs", '''            if(cabCatalog is not null&&cabAttachments is not null)
            {
                var (car,_)=RequestRestoreCar83(pair.Key);
                string interior=cabAttachments.InteriorFor(car.Spec.Traincar)??throw new InvalidDataException("Candidate vehicle has no original interior.");
                if(!cabCatalog.Interiors.TryGetValue(interior,out var definition))throw new InvalidDataException("Candidate interior has no original control metadata.");
                cabin=new(car,definition,cabCatalog.Sha256);''', '''            if(cabCatalog is not null && cabAttachments is not null && ActiveInProcessRestoreContext83 is { } context)
            {
                var (car,_)=RequestRestoreCar83(pair.Key);
                var prepared = context.Assets.PreparedVehicles98.SingleOrDefault(
                    vehicle => vehicle.Template.Kuid == car.Spec.Traincar);
                if (prepared?.ClassicSteamCab98 is { } local)
                    cabin = new(car, local.Source, local.Digest);
                else
                {
                    string interior=cabAttachments.InteriorFor(car.Spec.Traincar)??throw new InvalidDataException("Candidate vehicle has no original interior.");
                    if(!cabCatalog.Interiors.TryGetValue(interior,out var definition))throw new InvalidDataException("Candidate interior has no original control metadata.");
                    cabin=new(car,definition,cabCatalog.Sha256);
                }''')
