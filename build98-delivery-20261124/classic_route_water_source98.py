"""Read a supplied Classic water2 source without substituting another asset."""

from decimal import Decimal, InvalidOperation
from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory

from import_local_kuid98 import (
    KUID_FOLDER, MIB, SOURCE_ERRORS, cdp_key, checked_key, label, reparse,
    rights_restricted, scalar, scan_cdp, scan_folder,
)
from prepare_legacy_route_import98 import MAX_BUILD
from export_water import decode_water_material
from texture_decode import TextureError


MATERIAL_MEMBERS = ("water.config.txt", "water.anim.txt", "wateropacity.texture")


def supplied_key(source, path):
    """Keep the physical revision before the shared builtin-zero normalization."""
    if source.archive_digest is not None:
        return cdp_key(source.config_member.rsplit("/", 1)[0])
    if match := KUID_FOLDER.fullmatch(path.name):
        return source.key[:2] + (int(match[4] or 0),)
    value = source.config["kuid"]
    if isinstance(value, dict):
        return source.key[:2] + (int(value.get("version", 0)),)
    if isinstance(value, str):
        fields = value.strip("<>").split(":")
        return source.key[:2] + (int(fields[-1]) if len(fields) == 4 else 0,)
    return source.key


def local_water_material(paths, wire_key, scratch):
    """Return exact source provenance, decoded settings and opacity PNG, or None."""
    checked_key(*wire_key)
    providers = {}
    faults = []
    for selected in paths:
        path = Path(selected)
        if reparse(path):
            raise ValueError(f"Local water provider is a filesystem link: {path}")
        if path.is_dir():
            rows = (scan_folder(path),)
        elif path.suffix.casefold() in (".cdp", ".cdp2") and ".tzarc" not in path.name.casefold():
            if not path.is_file() or not 0 < path.stat().st_size <= 256 * MIB:
                raise ValueError("Expected a nonempty Classic water archive at most 256 MiB")
            rows = scan_cdp(path, faults)
        else:
            raise ValueError(f"Expected a loose water2 folder or Classic CDP/CDP2: {path}")
        for source in rows:
            key = supplied_key(source, path)
            if key[:2] == wire_key[:2] and (key[2] == wire_key[2] or wire_key[2] == 127):
                providers.setdefault(key[2], []).append((path, source))
    if faults:
        raise ValueError("Invalid local water source: " + "; ".join(item["reason"] for item in faults))
    if not providers:
        return None

    # export_water requests physical revision zero for the erased wire value.
    # Its resolver falls back to the greatest revision within the same family.
    revision = 0 if 0 in providers else max(providers)
    candidates = providers[revision]
    key = wire_key[:2] + (revision,)
    if len(candidates) != 1:
        raise ValueError(f"Ambiguous local water material {label(key)}")
    path, source = candidates[0]
    if source.kind != "water2" or rights_restricted(source.config):
        raise ValueError(f"Expected an unrestricted water2 source for {label(key)}")
    if source.config.get("kuid-table") or any(scalar(source.config, tag, "") for tag in ("script", "class")):
        raise ValueError(f"Unsupported scripted or dependent water2 source {label(key)}")
    if (declared := scalar(source.config, "trainz-build")) is not None:
        try:
            build = Decimal(str(declared))
        except InvalidOperation as error:
            raise ValueError(f"Invalid authored Trainz build for local water2 {label(key)}") from error
        if not build.is_finite() or not 0 < build <= MAX_BUILD:
            raise ValueError(f"Unsupported authored Trainz build for local water2 {label(key)}")

    with TemporaryDirectory(dir=scratch, prefix="water-material-") as temporary:
        extracted = Path(temporary) / "source"
        try:
            if source.archive_digest is None:
                root = path
            else:
                source.extract(extracted)
                root = extracted
            files = {}
            for member in root.iterdir():
                name = member.name.casefold()
                if name not in MATERIAL_MEMBERS and name != Path(source.config_member).name.casefold():
                    continue
                if name in files or reparse(member) or not member.is_file():
                    raise ValueError(f"Invalid or ambiguous water source member {member.name}")
                files[name] = member
            contents = {}
            for name in MATERIAL_MEMBERS:
                member = files[name]
                if not 0 < member.stat().st_size <= (96 * MIB if name.endswith(".texture") else MIB):
                    raise ValueError(f"Invalid water source member size for {name}")
                contents[name] = member.read_bytes()
            config_member = files[Path(source.config_member).name.casefold()]
            if config_member.read_bytes() != source.config_bytes:
                raise ValueError("Water provider configuration changed during selection")
            settings, opacity, codec, width, height = decode_water_material(contents, strict=True)
        except (*SOURCE_ERRORS, TextureError) as error:
            raise ValueError(f"Invalid local water2 {label(key)}: {error}") from error

    archive = source.archive_digest is not None
    provenance = dict(archive=path.name if archive else None,
                      directory=source.config_member.rsplit("/", 1)[0] if archive else path.name,
                      sourceType="cdp" if archive else "folder", providerKuid=label(key),
                      configSha256=sha256(source.config_bytes).hexdigest(),
                      codec=codec, width=width, height=height,
                      sourceMembers={name: sha256(blob).hexdigest() for name, blob in contents.items()})
    if archive:
        provenance["archiveSha256"] = source.archive_digest()
    return provenance, settings, opacity
