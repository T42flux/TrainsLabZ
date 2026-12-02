"""Exercise Classic vehicle dependency selection without installing any assets."""

import argparse
import json
from contextlib import ExitStack
from hashlib import sha256
from pathlib import Path
from types import SimpleNamespace

from check_vehicle_import98 import CLASSIC_MAX_BUILD, Locator, references


def fixture(rows):
    locator = Locator.__new__(Locator)
    assets = {
        key: SimpleNamespace(key=key, config=config)
        for key, config in rows.items()
    }
    locator.candidates = lambda user, content: [("fixture", "stock.cdp", 0, None)]
    locator.load = lambda origin, path, member: assets
    locator.named = {}
    locator.discovered_obsoletes = {}
    return locator


def config_kuid(key):
    return {"kuid": f"{key[0]}:{key[1]}", "version": key[2]}


def verify(installed):
    passed = []

    def check(name, condition):
        if not condition:
            raise AssertionError(name)
        passed.append(name)

    request = (119, 16, 0)
    compatible = (119, 16, 2)
    later = (119, 16, 7)
    replacement = (119, 18, 1)
    other = (-2, 18, 127)
    alias = {"obsolete-table": {"0": config_kuid(request)}}
    locator = fixture({request: {"trainz-build": [3.5]}, compatible: {"trainz-build": [3.8]},
                       later: {"trainz-build": [5.0]}, replacement: alias, other: alias})
    bindings = locator.obsolete_bindings([replacement, other, replacement])
    check("Exact compatible revision precedes approved aliases",
          locator.resolve_dependency(request, bindings)[0].key == request)
    check("Later-build revision excluded from Classic fallback",
          locator.resolve((119, 16, 9), maximum_build=CLASSIC_MAX_BUILD)[0].key == compatible)
    check("Unfiltered historical lookup keeps its existing highest revision rule",
          locator.resolve((119, 16, 9))[0].key == later)

    locator = fixture({later: {"trainz-build": [5.0]}, replacement: alias, other: alias})
    check("Build rejection identifies physical candidate and minimum build",
          locator.resolve_dependency(request, {})[1] == "incompatible source: 119:16:7 (Trainz build 5.0 exceeds 3.8)")
    selected, rule, _ = locator.resolve_dependency(request, locator.obsolete_bindings([replacement, replacement]))
    check("Declared exact obsolete request may use the explicitly approved compatible provider",
          selected.key == replacement and rule == "provider obsolete-table")
    check("Another request revision cannot borrow the obsolete declaration",
          locator.resolve_dependency((119, 16, 4), locator.obsolete_bindings([replacement]))[0] is None)
    check("Conflicting approved physical obsolete providers are refused",
          locator.resolve_dependency(request, locator.obsolete_bindings([replacement, other]))[1].startswith(
              "ambiguous obsolete providers:"))
    try:
        locator.obsolete_bindings([(119, 18, 0)])
    except ValueError as error:
        check("Provider selection requires its exact revision", "exact revision" in str(error))
    else:
        raise AssertionError("Incorrect physical provider selected")

    queue = {"queues": {"load0": {"initial-count": [4], "product-kuid": config_kuid(request),
                                  "allowed-products": {"0": config_kuid(compatible)},
                                  "allowed-categories": {"0": config_kuid(other)}}}}
    check("Direct source queue state produces Product and category diagnostics", references(queue) == [
        ("queues.load0.product-kuid", request), ("queues.load0.allowed-products.0", compatible),
        ("queues.load0.allowed-categories.0", other)])
    report = {"passed": passed}
    if installed:
        with ExitStack() as scope:
            locator = Locator(scope)
            physical = (-25, 434, 127)
            source, rule, archive = locator.resolve_dependency((-1, 42004242, 127), locator.obsolete_bindings([physical]))
            check("Installed TS12 Default Car satisfies the exact authored obsolete-table request",
                  source is not None and source.key == physical and source.kind == "engine" and
                  rule == "provider obsolete-table")
            report["installed"] = {"source": archive, "physicalKuid": source.key,
                                   "sha256": sha256(source.config_bytes).hexdigest()}
            check("Installed Engine source matches the archive config audited before the resolver change",
                  report["installed"]["sha256"] == "a45200199b490e310d12b8fad35b60e41fabccd20d74035775374b8d185e8ce4")
            passenger_request = (-3, 10060, 127)
            passenger_provider = (-3, 11061, 127)
            source, rule, archive = locator.resolve_dependency(passenger_request, {})
            check("Named TS12 archive resolves the authored passenger Product alias",
                  source is not None and source.key == passenger_provider and source.kind == "product" and
                  rule == "provider obsolete-table" and archive == "ja:Base.ja")
            exact, _, _ = locator.resolve(passenger_provider, maximum_build=CLASSIC_MAX_BUILD)
            check("Physical passenger Product readback uses the same config and owner",
                  source.config_bytes == exact.config_bytes and source.archive_directory == exact.archive_directory)
            check("Unrelated builtin name resolves without a KUID folder",
                  locator.resolve((401543, 1304, 0), maximum_build=CLASSIC_MAX_BUILD)[0].kind == "library")
            report["namedProduct"] = {"archive": archive, "member": source.config_member,
                                      "requestedKuid": passenger_request, "physicalKuid": passenger_provider,
                                      "sha256": sha256(source.config_bytes).hexdigest(), "crc32": source.config_crc}
    return report


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--installed", action="store_true")
    cli.add_argument("--out", type=Path)
    args = cli.parse_args()
    report = verify(args.installed)
    text = json.dumps(report, indent=2)
    if args.out:
        with args.out.open("x", encoding="utf-8") as result:
            result.write(text + "\n")
    print(text)


if __name__ == "__main__":
    main()
