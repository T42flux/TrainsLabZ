"""Remove unreferenced content-addressed assets from a new Build 98 project."""

from pathlib import Path
import re
from xml.etree import ElementTree as ET


CONTENT_BLOB = re.compile(r"content-blobs/[0-9a-f]{64}")
MSBUILD_ESCAPE = re.compile(r"%([0-9a-fA-F]{2})")


def declared_content_blobs(project, read_text):
    """Read the candidate's asset providers, including inherited property files."""
    blobs = {}
    seen = set()
    pending = [project]
    while pending:
        path = pending.pop().resolve()
        if path in seen:
            continue
        seen.add(path)
        root = ET.fromstring(read_text(path))
        for asset in root.findall(".//AndroidAsset"):
            link = asset.get("Link") or asset.findtext("Link") or ""
            if CONTENT_BLOB.fullmatch(link):
                # ItemSpec escapes are resolved once by MSBuild. Apply the same
                # spelling when inspecting the actual on-disk provider.
                include = MSBUILD_ESCAPE.sub(lambda match: chr(int(match[1], 16)), asset.attrib["Include"])
                source = Path(include)
                blobs.setdefault(link, path.parent / source)
        for dependency in root.findall(".//Import"):
            name = dependency.attrib["Project"]
            if "$(" not in name and "*" not in name:
                pending.append(path.parent / name)
    return blobs


def compacted_project(project, files, read_text):
    declared = declared_content_blobs(project, read_text)
    used = {entry["Blob"] for entry in files}
    missing = used - declared.keys()
    if missing:
        raise ValueError(f"Android asset providers are missing {len(missing)} referenced content blobs, including {min(missing)}")
    removed = sorted(declared.keys() - used)
    size = sum(declared[link].stat().st_size for link in removed if declared[link].is_file())
    receipt = dict(referencedBlobs=len(used), removedBlobs=len(removed), removedUncompressedBytes=size)
    source = read_text(project)
    if not removed:
        return source, receipt
    group = ET.Element("ItemGroup")
    for link in removed:
        item = ET.SubElement(group, "_TrainzLabOrphanContent98", Include=link)
        ET.SubElement(item, "Link").text = link
    # Match Link rather than Include so a file used by an unrelated asset
    # item still appears at that item's destination.
    ET.SubElement(group, "AndroidAsset", Remove="@(_TrainzLabOrphanContent98)",
                  MatchOnMetadata="Link", MatchOnMetadataOptions="CaseSensitive")
    ET.indent(group, "  ", level=1)
    end = "</Project>"
    if source.count(end) != 1:
        raise ValueError(f"Unexpected Android Shell project structure in {project}")
    return source.replace(end, "  " + ET.tostring(group, encoding="unicode") + "\n" + end), receipt


def apply_android_blob_compaction98(project, files):
    source, receipt = compacted_project(project, files, lambda path: path.read_text(encoding="utf-8-sig"))
    project.write_text(source, encoding="utf-8")
    return receipt
