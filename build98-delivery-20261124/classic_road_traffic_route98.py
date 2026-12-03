"""Derive a route's Classic traffic catalogue from its original map and region configs."""

from hashlib import sha256

from import_local_kuid98 import config_key, label, read_config, rights_restricted, scalar


def authored_region_request(route):
    region = route.get("region")
    if isinstance(region, dict):
        # MapSpec uses the all-ones wire KUID as the empty RegionSpec reference.
        if region.get("kuid") == "-1:4294967295" and region.get("version") == 127:
            return None, None
        return config_key(region), None
    if isinstance(region, str) and region.lower().startswith(("<kuid", "kuid")):
        return config_key(region), None
    if region in (None, ""):
        return None, None
    return None, f"Classic road traffic region needs its original named-region lookup: {region!r}"


def eligible_region_source(config):
    try:
        build = float(scalar(config, "trainz-build", 3.8))
    except (TypeError, ValueError, OverflowError):
        return False
    return 0 < build <= 3.8 and not rights_restricted(config)


def prepare_road_traffic_catalogue(directory, map_id, config_paths, resolve_configs):
    folder = directory / "native-source" / "route"
    route_path = next((folder / name for name in ("config.chump", "config.txt") if (folder / name).is_file()), None)
    if route_path is None:
        return None, {}, None
    route_data = route_path.read_bytes()
    route = read_config(route_path.name, route_data)
    if route.get("kind") != "map":
        raise ValueError("Classic road traffic source config belongs to another kind")
    profile = dict(schema="trainzlab-classic-road-traffic/1", map=map_id, routeConfig=route_path.name,
                   routeConfigSha256=sha256(route_data).hexdigest())
    has_map_roster = "car0" in route
    key, gap = authored_region_request(route)
    if key is not None:
        members = {}
        user, content, revision = key
        # The TS12 registry resolves a positive KUID to the highest eligible installed same-ID revision.
        requested = {(user, content, newer) for newer in range(revision, 128)} if user > 0 else {key}
        found, _, _ = resolve_configs(config_paths, requested, source_bytes=members)
        if not found:
            return profile if has_map_roster else None, {}, f"Missing route's original road-traffic region {label(key)}"
        source = max((candidate for candidate, (config, _) in found.items() if eligible_region_source(config)),
                     default=None)
        if source is None:
            return profile if has_map_roster else None, {}, f"No Classic-compatible source for road-traffic region {label(key)}"
        config, _ = found[source]
        if config.get("kind") != "region":
            return profile if has_map_roster else None, {}, (
                f"Road-traffic region {label(key)} resolves to {label(source)} with an unsupported source kind")
        region_bytes, proof = members[source]
        name = proof["entry"].replace(chr(92), "/").rsplit("/", 1)[-1].lower()
        if name not in ("config.chump", "config.txt"):
            raise ValueError("Classic road traffic region has an unsupported config name")
        profile.update(regionConfig=name, regionConfigSha256=proof["sha256"])
        if source != key:
            profile.update(regionRevision=dict(requested=label(key), physical=label(source)))
        return profile, {f"catalogues/road-region/{name}": region_bytes}, None
    return profile if has_map_roster else None, {}, gap
