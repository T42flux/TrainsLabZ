"""Read optional loose config provenance without rejecting prepared scene labels."""

edit("SurveyorWideCatalog97.cs",
    '''                if(asset is{} row)
                {
                    var config=new SurveyorNativeConfig(read(row.GetProperty("archive").GetString()!,row.GetProperty("directory").GetString()!,"config.chump"));''',
    '''                if(asset is{} row && row.TryGetProperty("archive", out var archive) &&
                    row.TryGetProperty("directory", out var directory))
                {
                    var config=new SurveyorNativeConfig(read(archive.GetString()!,directory.GetString()!,"config.chump"));''')
edit("SurveyorWideCatalog97.cs",
    '''                if(asset is not{} row)return degree;
                var config=new SurveyorNativeConfig(read(row.GetProperty("archive").GetString()!,row.GetProperty("directory").GetString()!,"config.chump"));''',
    '''                if(asset is not{} row || !row.TryGetProperty("archive", out var archive) ||
                    !row.TryGetProperty("directory", out var directory)) return degree;
                var config=new SurveyorNativeConfig(read(archive.GetString()!,directory.GetString()!,"config.chump"));''')

edit("NativeDomainBundle93.cs",
    "    public NativeDomainBundle93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,bool allowNewBookmark98=false,bool routeOnly98=false)",
    """    public NativeDomainBundle93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,bool allowNewBookmark98=false)
        : this(original,current,allowNewBookmark98,false) { }
    internal NativeDomainBundle93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,bool allowNewBookmark98,bool routeOnly98)""")
