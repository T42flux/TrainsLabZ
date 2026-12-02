"""Compare a Classic compiled rule provider against an implemented source contract."""

import argparse
from base64 import b64encode
from hashlib import sha256
import json
from pathlib import Path
import sys
from tempfile import TemporaryDirectory

VM = Path(__file__).resolve().parents[1] / "TrainsLabZ/src/ScriptVm"
sys.path.insert(0, str(VM))
import gsl_annot
from gsl_disasm import Decoder, find_entries, load_opcodes, parse_library, section_bounds


def digest(data):
    return sha256(data).hexdigest()


def methods(library, opcodes):
    result = {}
    decoder = Decoder(library.data, opcodes)
    for index, entry in enumerate(library.entries):
        offset = entry.get("code_off")
        size = entry.get("code_len")
        if not size:
            continue
        signature = library.labels.get(offset)
        if signature is None and index == 0 and entry["marker"] is None:
            signature = "<library initializer>"
        if signature is None or signature in result:
            raise ValueError("Unidentified or repeated compiled rule method")
        stop = offset + size
        cursor = offset
        instructions = []
        while cursor < stop:
            instruction = decoder.decode_one(cursor, stop)
            if instruction is None or instruction["info"] is None or instruction["size"] <= 0:
                raise ValueError(f"Unknown compiled instruction in {signature}")
            instructions.append((instruction["name"], library.operand_note(instruction, index)))
            cursor += instruction["size"]
        result[signature] = (digest(library.data[offset:stop]), instructions)
    return result


def compare(baseline_path, provider_path, permitted_constants):
    opcodes = load_opcodes(str(VM / "opcodes.json"))

    def compiled(path):
        return gsl_annot.Library(str(path), opcodes, parse_library, section_bounds, find_entries)

    baseline, provider = compiled(baseline_path), compiled(provider_path)
    old, new = baseline.meta, provider.meta
    if (old["format"] != 2 or new["format"] != 2 or old["compilerKey"] != new["compilerKey"]
            or old["script"] != new["script"] or old["ids"][1:] != new["ids"][1:]
            or old["ids"][0] != old["libId"] or new["ids"][0] != new["libId"]
            or baseline.class_names != provider.class_names):
        raise ValueError("Compiled provider changes the script, compiler, linked libraries or classes")
    if any(provider.slot_map.get(slot) != signatures for slot, signatures in baseline.slot_map.items()):
        raise ValueError("Compiled provider changes a source contract dispatch slot")
    old_methods = methods(baseline, opcodes)
    new_methods = methods(provider, opcodes)
    if not old_methods or any(new_methods.get(method) != body for method, body in old_methods.items()):
        raise ValueError("Compiled provider changes a source contract method or its resolved operands")
    new_methods_only = new_methods.keys() - old_methods.keys()
    if new_methods_only != permitted_constants.keys():
        raise ValueError("Compiled provider has a different set of extra methods")
    new_slots = provider.slot_map.keys() - baseline.slot_map.keys()
    if sorted(signature for slot in new_slots for _, signature in provider.slot_map[slot]) != sorted(new_methods_only):
        raise ValueError("Compiled provider adds other dispatched operations")
    for signature, literal in permitted_constants.items():
        if new_methods[signature][1] != [("push_const", json.dumps(literal)), ("ret_ref", "")]:
            raise ValueError(f"Added method {signature} does not return its verified constant")
    return dict(baselineLibrarySha256=digest(baseline.data), librarySha256=digest(provider.data),
                libraryScript=new["script"], libraryId=new["libId"], linkCount=len(new["ids"]),
                sharedMethods={name: method[0] for name, method in old_methods.items()},
                extraConstantMethods=permitted_constants)


def original_provider(baseline, provider, compiler_receipt, constants):
    proof = compare(baseline, provider, constants)
    replay = json.loads(compiler_receipt.read_bytes())
    if (replay["schema"] != "trainzlab-classic-rule-original-compilation/1"
            or replay["output"] != {"bytes": provider.stat().st_size, "sha256": proof["librarySha256"]}):
        raise ValueError("Compiled provider does not match the original compiler receipt")
    return dict(scriptAsset=replay["asset"], **proof,
                originalCompiler={key: replay[key] for key in ("sourceSha256", "configSha256", "archiveSha256")})


def prepare_provider(manifest):
    from import_local_kuid98 import label, scalar, scan_cdp

    document = json.loads(manifest.read_bytes())
    if document["schema"] != "trainzlab-classic-local-rule-provider/1":
        raise ValueError(f"Unknown Classic rule provider manifest {manifest}")
    baseline, library, receipt, archive = (
        manifest.parent / document[name] for name in ("baseline", "library", "originalCompilerReceipt", "originalArchive")
    )
    proof = original_provider(baseline, library, receipt, document["extraConstantMethods"])
    original = proof["originalCompiler"]
    errors = []
    selected = [asset for asset in scan_cdp(archive, errors) if label(asset.key) == proof["scriptAsset"]]
    if errors or len(selected) != 1 or digest(archive.read_bytes()) != original["archiveSha256"]:
        raise ValueError(f"Original Classic rule archive identity differs: {archive}")
    source, = selected
    script_class = scalar(source.config, "class")
    script = scalar(source.config, "script")
    if (source.kind != "behavior" or digest(source.config_bytes or b"") != original["configSha256"] or
            not isinstance(script_class, str) or not script_class or not isinstance(script, str) or
            script.casefold() + ".gs" != proof["libraryScript"]):
        raise ValueError(f"Original Classic rule config differs: {proof['scriptAsset']}")
    with TemporaryDirectory(prefix="classic-rule-provider-") as temp:
        folder = Path(temp) / "source"
        source.extract(folder)
        scripts = [path for path in folder.iterdir() if path.name.casefold() == proof["libraryScript"]]
        if len(scripts) != 1 or digest(scripts[0].read_bytes()) != original["sourceSha256"]:
            raise ValueError(f"Original Classic rule script differs: {proof['scriptAsset']}")
    payload = library.read_bytes()
    baseline_payload = baseline.read_bytes()
    if digest(payload) != proof["librarySha256"] or digest(baseline_payload) != proof["baselineLibrarySha256"]:
        raise ValueError("Classic rule compiled provider changed during preparation")
    program = dict(programKey=f"typed-provider:{proof['scriptAsset']}:{proof['librarySha256']}",
                   scriptClass=script_class, librarySha256=proof["librarySha256"],
                   libraryScript=proof["libraryScript"], methods=[], unsupportedCodes=[],
                   typedProvider=dict(scriptAsset=proof["scriptAsset"], baselineLibrarySha256=proof["baselineLibrarySha256"],
                                      baselineLibrary=b64encode(baseline_payload).decode("ascii"),
                                      originalLibrary=b64encode(payload).decode("ascii"),
                                      extraConstantMethods=proof["extraConstantMethods"], originalCompiler=original))
    program["contentSha256"] = digest(json.dumps(program, sort_keys=True, separators=(",", ":")).encode())
    return program


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for argument in ("baseline", "provider", "original_compile_receipt", "output"):
        parser.add_argument(argument, type=Path)
    parser.add_argument("--constant", nargs=2, metavar=("SIGNATURE", "VALUE"), action="append", default=[])
    args = parser.parse_args()
    result = dict(schema="trainzlab-classic-typed-rule-revision-proof/1",
                  **original_provider(args.baseline, args.provider, args.original_compile_receipt, dict(args.constant)))
    with args.output.open("x", encoding="utf-8", newline="\n") as file:
        json.dump(result, file, indent=2)
        file.write("\n")


if __name__ == "__main__":
    main()
