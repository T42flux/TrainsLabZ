"""Compare installed rule trees and import an independently authored clock session."""

import argparse
import json
from pathlib import Path
import struct
from types import SimpleNamespace

from bind_classic_profile_rules98 import CATEGORIES, bind_rules
from check_classic_route_pair98 import SECOND, author_second, paint_folder
from check_classic_source_ground_textures98 import envelope, field
from prepare_authored_miniature_session98 import route_words, typed_empty, words
from prepare_classic_route_pair98 import prepare, read, write_json
from native_session import profile_packets


def with_clock(dat, key):
    (start, end), = profile_packets(dat, 1)
    assert dat[start:end] == typed_empty(0)
    name = b"Set depot opening time\0"
    settings = {"scenariobehavior.stateflags": 1, "timeraterule.hour": 5,
                "timeraterule.mins": 37, "timeraterule.rate": 0}
    body = struct.pack("<3IBI", 3, 47, 0, 1, len(name)) + name + words(0)
    body += envelope(b"".join(field(k, 1, struct.pack("<i", v)) for k, v in settings.items()))
    owner, content = route_words(key)
    packet = words(5, 0, 47) + b"RVHB" + words(content, owner, len(body)) + body + typed_empty(0)[8:]
    return dat[:start-4] + words(len(packet)) + packet + dat[end:]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stock", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.mkdir()
    results = {}
    for file in ("compiled-sessions.json", "compiled-sessions-black-forest.json"):
        catalogue = read(args.stock/"catalog/m5"/file)
        for session in catalogue["sessions"]:
            key = session["sourceSha256"]
            if key in results:
                continue
            semantics = read(args.stock/session["dataPath"])["semantics"]
            rows, programs, native, categories = bind_rules(args.stock, semantics)
            assert rows == session["rules"], session["sessionId"]
            assert {k: session[k] for k in CATEGORIES} == categories
            assert session["roots"] == semantics["roots"]
            assert {p["programKey"] for p in programs} == {r["programKey"] for r in rows if r.get("programKey")}
            assert {p["programKey"] for p in native} == {r["blockedProgramKey"] for r in rows if r.get("blockedProgramKey")}
            results[key] = dict(profile=session["sessionId"], descriptors=len(rows), native=session["blockedRules"])
    out = args.output
    route, profile, environment, paint = out/"route", out/"profile", out/"environment.json", out/"paint"
    author_second(route, profile, environment)
    paint_folder(paint, SECOND)
    materials = out/"track-materials.json"
    write_json(materials, read(args.stock/"maps/usa-city-and-country/manifest.json")["trackMaterials"])
    options = SimpleNamespace(output=out/"converted", map_source=route, profile_source=profile,
                              environment=environment, map_id=SECOND["map"], assets=args.stock,
                              track_materials=materials, paint_source=[paint], config_source=[])
    bank = profile/"profile.dat"
    empty = bank.read_bytes()
    bank.write_bytes(with_clock(empty, "-3:10113:87"))
    try:
        prepare(options)
    except ValueError as error:
        assert "-3:10113:87" in str(error) and not options.output.exists(), str(error)
    else:
        raise AssertionError("A foreign script revision was admitted")
    bank.write_bytes(with_clock(empty, "-3:10113:0"))
    result = prepare(options)
    cat = read(options.output/"scene"/"maps"/SECOND["map"]/"authored/programs.json")
    row, = cat["sessions"][0]["rules"]
    assert row["recordId"] == 47 and row["scriptClass"] == "TimeRateRule" and row["properties"]["timeraterule.mins"] == [37]
    write_json(out/"rule-proof.json", dict(passed=True, profiles=results, failedRevision="-3:10113:87",
               scene=result["sceneSha256"], profileDat=result["datSha256"], hour=5, minute=37,
               ruleCount=1, root=47, reference=row["programSha256"]))
    print(f"Matched {sum(r['descriptors'] for r in results.values())} descriptors in {len(results)} profiles")


if __name__ == "__main__":
    main()
