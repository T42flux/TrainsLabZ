"""Add the registered stock Create Session cohorts to the Android content index."""
from hashlib import sha256
import json


INITIAL_FRESH_ROUTES = ("black-forest", "british-midlands", "outback-australia")
FRESH_ROUTES = (*INITIAL_FRESH_ROUTES, "usa-city-and-country")


def fresh_session_members98(payload, asset_member):
    rows = []
    ready_routes = set()
    for route in FRESH_ROUTES:
        directory = f"maps/{route}/surveyor"
        descriptor_path = f"{directory}/create-session.json"
        destination = "assets/" + descriptor_path
        descriptor_file = asset_member(payload, destination)
        if not descriptor_file.is_file():
            continue
        source = descriptor_file.read_bytes()
        descriptor = json.loads(source)
        if (descriptor["schema"], descriptor["mapId"]) != ("trainslabz-surveyor-content/1", route):
            raise ValueError(f"Unexpected Create Session descriptor {descriptor_file}")
        # Older Windows stages still use an authored session bundle in this slot.
        fresh_profiles = [profile for profile in descriptor["profiles"]
                          if profile["runtimeSessionId"] == f"fresh-session-{route}"]
        if not fresh_profiles:
            continue

        context = descriptor.get("sceneAssetsRoot", "")
        expected_context = "surveyor-contexts/british-builtin" if route == "british-midlands" else ""
        if context != expected_context:
            raise ValueError(f"Unexpected Create Session context in {descriptor_file}")
        prefix = f"{context}/" if context else ""
        bundle = f"{prefix}{directory}/fresh-session"
        if len(fresh_profiles) != 1 or fresh_profiles[0]["bundle"] != bundle:
            raise ValueError(f"Unexpected fresh profile bundle in {descriptor_file}")

        catalogue = f"catalog/m5/compiled-sessions-create-{route}.json"
        required = {prefix + catalogue, f"{prefix}{directory}/create-session-placement-index.json",
                    f"{bundle}/session/profile.dat", f"{bundle}/session.json"}
        if context:
            required.update({catalogue, prefix + descriptor_path, f"{directory}/fresh-session/session.json"})
        selected = {}
        for pin in descriptor["files"]:
            name = pin["path"]
            if name not in required and not name.startswith(bundle + "/"):
                continue
            if name in selected or any(part in ("", ".", "..") or "\\" in part or ":" in part for part in name.split("/")):
                raise ValueError(f"Invalid Create Session member {name!r} in {descriptor_file}")
            selected[name] = pin["sha256"]
        if required - selected.keys():
            raise ValueError(f"Missing Create Session pins in {descriptor_file}: {sorted(required - selected.keys())}")

        rows.append(dict(file=str(descriptor_file), destination=destination, sha256=sha256(source).hexdigest()))
        for name, expected in sorted(selected.items()):
            logical = "assets/" + name
            path = asset_member(payload, logical)
            if sha256(path.read_bytes()).hexdigest() != expected:
                raise ValueError(f"Create Session bytes differ from the descriptor pin for {path}")
            rows.append(dict(file=str(path), destination=logical, sha256=expected))
        ready_routes.add(route)

    manifest = json.loads((payload / "package-manifest.json").read_bytes())
    if ready_routes or "freshSessionSources" in manifest:
        declared = {row["route"] for row in manifest.get("freshSessionSources", [])}
        unexpected = declared - set(FRESH_ROUTES)
        if unexpected:
            raise ValueError(f"Unknown Create Session routes in {payload}: {sorted(unexpected)}")
        missing = (set(INITIAL_FRESH_ROUTES) | declared) - ready_routes
        if missing:
            raise ValueError(f"Missing verified Create Session routes in {payload}: {sorted(missing)}")
    return rows
