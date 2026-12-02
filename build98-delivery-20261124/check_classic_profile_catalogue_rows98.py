"""Verify multiple independently authored session rows and their per-route identities."""

import argparse
import copy
from hashlib import sha256
import json
from pathlib import Path
from tempfile import TemporaryDirectory

from build_route_catalogues98 import AUTHORED_SESSION_CATALOGUES, authored_session_catalogues


def check():
    results = {}
    with TemporaryDirectory() as temporary:
        route = Path(temporary) / "maps" / "test-yard"
        route.mkdir(parents=True)
        inventory, placements, programs = [{"schema": schema} for schema in AUTHORED_SESSION_CATALOGUES.values()]
        inventory["routes"] = {route.name: {"sessions": []}}
        placements["profiles"] = []
        programs["sessions"] = []
        for number in (1, 2):
            identity = f"yard-{number}"
            kuid = f"971234:{200010 + number}:0"
            relative = f"maps/{route.name}/{identity}.json"
            data = json.dumps({"id": identity}).encode()
            (route / f"{identity}.json").write_bytes(data)
            checksum = sha256(data).hexdigest()
            inventory["routes"][route.name]["sessions"].append({"id": identity, "kuid": kuid})
            placements["profiles"].append(dict(mapId=route.name, id=identity, kuid=kuid,
                placementPath=relative, placementSha256=checksum, inputsPath=relative,
                inputsSha256=checksum, sourceSha256=checksum))
            programs["sessions"].append(dict(route=route.name, sessionId=identity, kuid=kuid,
                sourceSha256=checksum, dataPath=relative, dataSha256=checksum))

        def seal(docs):
            files = []
            for kind, doc in zip(AUTHORED_SESSION_CATALOGUES, docs):
                path = route / (kind + ".json")
                path.write_bytes(json.dumps(doc, indent=2).encode())
                files.append(path)
            entries = authored_session_catalogues(route, route.name, files)
            return len(entries) == len(files) and all(
                entries[kind]["sha256"] == sha256(path.read_bytes()).hexdigest()
                for kind, path in zip(AUTHORED_SESSION_CATALOGUES, files))

        docs = [inventory, placements, programs]
        results["two complete profiles retain all catalogue bytes"] = seal(docs)
        for i, kind in enumerate(AUTHORED_SESSION_CATALOGUES):
            duplicate = copy.deepcopy(docs)
            rows = (duplicate[0]["routes"][route.name]["sessions"], duplicate[1]["profiles"],
                    duplicate[2]["sessions"])[i]
            rows.append(rows[0].copy())
            try:
                seal(duplicate)
            except ValueError:
                refused = True
            else:
                refused = False
            results["duplicate refused by " + kind] = refused
        results["valid retry"] = seal(docs)
    return results


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("report", type=Path)
    args = cli.parse_args()
    results = check()
    with args.report.open("x", encoding="utf-8") as stream:
        json.dump(dict(passed=all(results.values()), checks=results), stream, indent=2)
    raise SystemExit(0 if all(results.values()) else 1)
