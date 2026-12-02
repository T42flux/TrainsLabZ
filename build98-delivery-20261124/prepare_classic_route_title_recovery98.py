"""Use the existing Classic route UI fixture for the independent title-only recovery control."""

import argparse
from pathlib import Path

from prepare_classic_route_rule_draft_check98 import HERE, prepare, span


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    target = parser.parse_args().output
    body = (HERE / "Build98ClassicRouteTitleRecoveryBody98.cs.txt").read_text(encoding="utf-8")
    source = span(prepare(), "            SurveyorEditorSession Editor()", "        catch (Exception failure)", body)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(source.replace("Build98ClassicRouteRuleDraftCheck", "Build98ClassicRouteTitleRecoveryCheck"), encoding="utf-8")


if __name__ == "__main__":
    main()
