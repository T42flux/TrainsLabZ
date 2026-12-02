"""Author spline parts whose identical filenames cannot identify their runtime roles."""
import argparse
from pathlib import Path

from import_local_kuid98 import package_sources
from make_classic_spline_geometry_fixture98 import config, im, part


ROLES = (
    ("unit/band.im", "body", (("ribbon", 0., 6., .25), ("inlay", 1.5, 4.5, .75))),
    ("rib/band.im", "initiator", (("amber", 0., 2., 1.5),)),
    ("strand/band.im", "divider", (("jade", -.25, .5, 2.5),)),
    ("stitch/band.im", "terminator", (("indigo", 0., 2.5, 3.5),)),
)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("assets", type=Path)
    args = parser.parse_args()
    directory = args.out.resolve()
    directory.mkdir()
    root = directory / "sources"
    selection = [
        (197541, "Fixture Band Rail", "istrack 1\n"),
        (197542, "Fixture Band Road", "isroad 1\ngrounded 0.375\n"),
        (197543, "Fixture Band Fence", 'type "Fence"\n'),
    ]
    for key, name, markers in selection:
        references = "".join(f'{"asset-filename" if role == "body" else role} "{ref}"\n' for ref, role, _ in ROLES)
        owner = config(root, key, name, markers + "length 6\n" + references)
        for member, _, models in ROLES:
            shapes = []
            for i, (material, start, end, height) in enumerate(models):
                positions = [(0., -start, height, 0., 0.), (0., -end, height, 1., 0.),
                             (.375, -(start + end) / 2, height + .25, .5, 1.)]
                shapes.append(part(i, material + "*m.notex", positions))
            im(owner / member, *shapes)
    results = package_sources([root], args.assets.resolve(), directory / "prepared", directory=True)
    assert len(results) == 3 and all(item["status"] == "prepared" for item in results), results


if __name__ == "__main__":
    main()
