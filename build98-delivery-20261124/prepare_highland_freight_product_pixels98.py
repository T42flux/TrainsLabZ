"""Verify the Highland freight texture pixels and optionally stage the two exact RGBA payloads."""

import argparse
from contextlib import ExitStack
import json
from pathlib import Path
from tempfile import TemporaryDirectory

from import_local_kuid98 import Conversion, scan_cdp, scan_ja
from prepare_powered_vehicle98 import PreparedSource, digest

PRODUCTS = {
    (-3, 10002, 127): "woodchips.rgba",
    (44179, 60013, 10): "coal.rgba",
}


def prepare(base_archive, coal_package, output):
    delivery = Path(__file__).resolve().parent
    proof = json.loads((delivery / "highland-freight-product-textures-r548.json").read_bytes())
    if output is not None and output.exists():
        raise ValueError("Use a fresh private Highland freight texture destination.")
    with ExitStack() as scope:
        temporary_parent = output.parent if output is not None else delivery
        scratch = Path(scope.enter_context(TemporaryDirectory(prefix=".highland-product-pixels-", dir=temporary_parent)))
        woodchips, = scan_ja(base_archive, scope, requested={(-3, 10002, 127)})
        errors = []
        coal, = (asset for asset in scan_cdp(coal_package, errors) if asset.key == (44179, 60013, 10))
        if errors:
            raise ValueError("The local approved Highland coal archive is malformed.")
        results = {}
        for source in (woodchips, coal):
            filename = PRODUCTS[source.key]
            if source.kind != "product":
                raise ValueError("The original Highland texture does not belong to a product.")
            asset = PreparedSource(source, scratch / filename.removesuffix(".rgba"))
            key = ":".join(map(str, source.key))
            expected = proof["products"][key]
            member = asset.config.get("product-texture")
            if (member != expected["productTexture"] or digest(asset.read("config.chump")) != expected["configSha256"]
                    or digest(asset.read(member)) != expected["sourceTextureSha256"]):
                raise ValueError(f"The Highland product declaration or source texture changed: {key}.")
            conversion = Conversion(scratch)
            conversion.files = asset.files
            image = conversion.read_image(member).convert("RGBA")
            pixels = image.tobytes()
            if (list(image.size) != expected["size"] or digest(pixels) != expected["rgbaSha256"]
                    or image.getchannel("A").getextrema() != (255, 255)):
                raise ValueError(f"The original Highland product texture differs in pixels, size or opacity: {key}.")
            results[filename] = pixels
        if output is not None:
            staging = scratch / "output"
            staging.mkdir()
            for filename, pixels in results.items():
                (staging / filename).write_bytes(pixels)
            staging.rename(output)
        return {filename: {"bytes": len(pixels), "sha256": digest(pixels)} for filename, pixels in results.items()}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base_archive", type=Path)
    parser.add_argument("coal_package", type=Path)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    print(json.dumps(prepare(args.base_archive, args.coal_package, args.output), indent=2))
