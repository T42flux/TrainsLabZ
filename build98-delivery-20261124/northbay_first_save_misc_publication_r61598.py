"""Publish the first actual Driver MiscTools view after source-only restore."""

edit("GslHost.InProcessMiscTools83.cs",
    """        if(directMiscReady83&&directMiscCamera83.Vehicle==vehicle&&directMiscCamera83.Mode==mode&&""",
    """        if(directMiscReady83&&SystemMenu83 is not null&&directMiscCamera83.Vehicle==vehicle&&directMiscCamera83.Mode==mode&&""")
