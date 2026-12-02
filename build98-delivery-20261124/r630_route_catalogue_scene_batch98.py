"""Use per-route declarations and retain the Classic crossing name owner."""

supplier = patch_path.with_name("route_catalogues98.py")
exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
edit("NativeMapNameSource.External98.cs",
     '                "sbom" or "JBOm" or "bOmc" or "DNIm" or "IUBm" => NativeMapNameFamily.Generic,',
     '                "sbom" or "JBOm" or "bOmc" or "DNIm" or "IUBm" or "rCbo" => NativeMapNameFamily.Generic,')
