"""Write separate editor banks for members absent from the original Northbay TS10 source."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct


ROUTE = "44700:829045:1"
PROOF = "11d0a684252451a72ca8252663a005b3ddf023bcf9fa789ab5a47e998dc970b0"
LOCALE = "ff25abc25e2210e27895f81e1aeeedf1b68db7259e661520aa908d9d77e6ff3a"
USA = "maps/usa-city-and-country/surveyor/bundles/447264-100002"
OUTBACK = "maps/outback-australia/surveyor/bundles/447264-100006"
STOCK_CHECKS = {
    "route/mapfile.lyr": (USA + "/route/mapfile.lyr", "a4d45c81d95d12be53fec0ec597759af9fd114a626cfd8f369a58e74210bd493"),
    "session/profile.lyr": (USA + "/session/profile.lyr", "defafa86a3adeab72152c1737100e9671cc21248ad1d74c44686e6c80d42aeaa"),
    "route/mapfile.trc": (OUTBACK + "/route/mapfile.trc", "cd48c7eb4101a76df0ecb5719adc9de5f35485ac04dcca3185b09c8c1f274028"),
}


def digest(raw):
    return sha256(raw).hexdigest()


def pinned(path, expected):
    raw = path.read_bytes()
    if digest(raw) != expected:
        raise ValueError(f"Unexpected source bytes at {path}")
    return raw


def layer_row(row, name):
    wire_name = name.encode("utf-8") + b"\0"
    return struct.pack("<BI", row["slot"], len(wire_name)) + wire_name + bytes([row["flags"]])


def prepare(source, proof, stock_resources, output):
    outputs, reference = {}, {}
    source = source.resolve()
    output = output.resolve()
    if output == source or source in output.parents or output.exists():
        raise ValueError("Use a fresh derived output directory outside the original source")
    evidence = json.loads(pinned(proof, PROOF))
    if evidence["route"] != ROUTE or set(evidence["absentRouteMembers"]) != {"mapfile.lyr", "mapfile.trc"}:
        raise ValueError("Expected the exact Northbay TS10 absent-bank proof")
    originals = {}
    for member, expected in sorted(evidence["sourceHashes"].items()):
        raw_path = source / member
        raw = pinned(raw_path, expected)
        originals[member] = dict(path=str(raw_path), sha256=expected, bytes=len(raw))
    if any((source / name).exists() for name in evidence["absentRouteMembers"]):
        raise ValueError("A route file is now present. Keep the original instead of bootstrapping it")

    locale_path = stock_resources / "backend/script-global-strings-v1.json"
    locale = json.loads(pinned(locale_path, LOCALE))["tables"]
    route, session = evidence["native"]["defaultLayers"]
    if [(r["scope"], r["slot"], r["flags"]) for r in (route, session)] != [(1, 0, 1), (2, 128, 1)]:
        raise ValueError("Default route and session layer scopes differ from the original")
    rows = []
    for row in (route, session):
        token = row["localizationToken"]
        desktop, handheld = (locale[table][token] for table in ("InterfaceText.txt", "InterfaceTextHandheld.txt"))
        if desktop != handheld:
            raise ValueError(f"Original layer strings disagree for {token}")
        rows.append(layer_row(row, desktop))

    # Existing port LYR v2 writer and retained original writer: the session
    # prefix includes one override per route row, using only visibility bit 4.
    outputs["route/mapfile.lyr"] = struct.pack("<IB", 2, 1) + rows[0]
    outputs["session/profile.lyr"] = struct.pack("<IBBBB", 2, 1, route["slot"], route["flags"] & 4, 1) + rows[1]
    # Existing port's original empty mode-16 TrainControls container. The
    # stock route bank independently confirms the same v5/class9 envelope.
    outputs["route/mapfile.trc"] = struct.pack("<8I", 5, 9, 0xffffffff, 16, 0xfeedceeb, 5, 9, 0xffffffff)
    for name, (relative, sha) in STOCK_CHECKS.items():
        stock_path = stock_resources / relative
        if outputs[name] != pinned(stock_path, sha):
            raise ValueError(f"Derived bank did not match the original comparison: {name}")
        reference[name] = dict(path=str(stock_path.resolve()), sha256=sha)

    output.mkdir()
    for name, data in outputs.items():
        destination = output / "derived" / name
        destination.parent.mkdir(exist_ok=True, parents=True)
        destination.write_bytes(data)
    receipt = dict(schema="trainzlab-northbay-legacy-editor-bank-bootstrap/1", route=ROUTE,
                   originalSource=str(source), originalMembers=originals,
                   originalAbsentMembers=evidence["absentRouteMembers"],
                   nativeEvidence=dict(path=str(proof.resolve()), sha256=PROOF),
                   EnglishLayerNames=dict(path=str(locale_path.resolve()), sha256=LOCALE),
                   compareBytes=reference,
                   derivedMembers={"derived/" + name: dict(bytes=len(raw), sha256=digest(raw)) for name, raw in outputs.items()},
                   profileSourceKuid=None, routeRegistration=False, completeEditorIntake=False)
    (output / "receipt.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8", newline="\n")
    return receipt


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("source", "proof", "stock_resources", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    result = prepare(args.source, args.proof, args.stock_resources, args.output)
    print(f"Verified {len(result['derivedMembers'])} generated Northbay editor members against retained original bytes.")
