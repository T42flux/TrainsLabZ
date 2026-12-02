"""Bind saved Classic bridge lanes to the route's installed bridge specifications."""

from hashlib import sha256
import json
import math
import re
import struct

from build_external_route_splines98 import exporter_key, saved_bridge_lanes


def wire_key(kuid):
    content, packed = exporter_key(kuid)
    return f"{packed}:{content}"


def bind_bridge_lanes(assets, raw, links, carried, roles):
    lanes = saved_bridge_lanes(raw, carried)
    declarations = {}
    registries = {}
    for parent, children in carried.items():
        kind, kuid = links[parent]
        row = roles[kuid]
        if kind != "rBkt" or row["role"] != "bridge" or row["config"].get("kind") != "bridge":
            raise ValueError(f"Bridge {parent} lacks an installed bridge shape for {kuid}")
        if not children:
            raise ValueError(f"Bridge {parent} has no carried transport lanes")
        resources = [links[child][1] for child in children]
        if len(set(resources)) != 1 or roles[resources[0]]["role"] not in ("rail", "road"):
            raise ValueError(f"Bridge {parent} requires one exact carried rail or road resource")

        # Choose the same catalogue layer that supplied the bridge's model.
        registry = (assets / row["source"]).with_name("source_bridge_specs.json")
        if registry not in registries:
            document = json.loads(registry.read_bytes())
            if document.get("schema") != "source-bridge-specs/1":
                raise ValueError(f"Unsupported installed BridgeSpec registry at {registry}")
            registries[registry] = document["specs"]
        spec = registries[registry].get(row["catalogueKey"])
        if not spec or spec.get("kind") != "bridge":
            raise ValueError(f"Bridge {parent} lacks its installed BridgeSpec for {kuid}")
        sha = spec.get("sourceSha256")
        word = spec.get("heightBits")
        if (not isinstance(sha, str) or not re.fullmatch("[0-9a-f]{64}", sha) or type(word) is not int
                or not 0 <= word <= 0xffffffff or not math.isfinite(struct.unpack("<f", struct.pack("<I", word))[0])):
            raise ValueError(f"Bridge {parent} has invalid installed BridgeSpec data for {kuid}")
        declarations[wire_key(kuid)] = {**spec, "wireKuid": kuid, "bindingKuid": row["bindingKuid"]}
        row["roleEvidence"] = "saved native bridge lanes and installed BridgeSpec"
        row["bridgeChildIds"].append(dict(parent=parent, children=children, childResources=resources))
    return lanes, declarations


def verify_bridge_projection(raw, links, roles, lanes, handles, geometry):
    rows = {row["handle"]: row for row in handles["links"]}
    expected = {child: parent for child, (parent, _) in lanes.items()
                if roles[links[child][1]]["role"] == "rail"}
    matches = geometry["bridgeMatches"]
    if handles["source_sha256_16"].lower() != sha256(raw).hexdigest()[:16]:
        raise ValueError("Projected bridge handles do not identify their exact track bank")
    if {row["rail"]: row["bridge"] for row in matches} != expected or len(matches) != len(expected):
        raise ValueError("Projected rail bridges differ from the exact saved lane owners")
    for child, (parent, _) in lanes.items():
        rail_or_road = roles[links[child][1]]["role"]
        if (rows[parent]["class_"] != rail_or_road or rows[child]["class_"] != rail_or_road or
                str(parent) not in geometry["paths"] or str(child) not in geometry["paths"]):
            raise ValueError(f"Projected bridge {parent} lacks its saved lane {child}")
    for match in matches:
        child, parent = match["rail"], match["bridge"]
        deck, lane = rows[parent], rows[child]
        first, last = ("b", "a") if lanes[child][1] else ("a", "b")
        offset_a = [a - b for a, b in zip(lane["a"], deck[first], strict=True)]
        offset_b = [a - b for a, b in zip(lane["b"], deck[last], strict=True)]
        if match["offsetA"] != offset_a or match["offsetB"] != offset_b:
            raise ValueError(f"Projected bridge {parent} changed the directed lane {child}")
