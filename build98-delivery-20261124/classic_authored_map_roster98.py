"""Verify exact map-owned roster declarations of prepared authored routes."""

add("ClassicAuthoredMapRoster98.cs")
edit("AuthoredSessionPopulation.cs",
    "        byte[] placement=Verified(placementPath,Text(\"placementSha256\"));_=Verified(inputsPath,Text(\"inputsSha256\"));",
    "        byte[] placement=Verified(placementPath,Text(\"placementSha256\"));byte[] inputBytes=Verified(inputsPath,Text(\"inputsSha256\"));")
edit("AuthoredSessionPopulation.cs",
    '            throw new InvalidDataException("Selected population differs from its source profile.");',
    '''            throw new InvalidDataException("Selected population differs from its source profile.");
        ClassicAuthoredMapRoster98.Verify(assets,source.RootElement,inputBytes,selection.IdentityCeiling);''')
