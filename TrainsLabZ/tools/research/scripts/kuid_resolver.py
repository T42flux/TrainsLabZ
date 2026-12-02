"""kuid_resolver.py - KUID + revision resolver with archive/entry provenance.

Report 58 / brief report 57 §3. The legacy ``inventory_kuid()`` helper reduced
identities to ``user:content`` and dictionary construction could overwrite
duplicate versions (mobile-2 vs mobile-3 copies, prebuilt vs mobile copies).
This module resolves by (user, content, revision) and keeps every candidate
archive/directory path plus the reason a candidate was selected.

Export policy (recorded; duplicate archive precedence is not yet native-proved):
  1. If the reference carries a revision (KUID2 / ``version`` field), prefer an
     exact (user, content, revision) match; fall back to the highest revision
     only when the exact revision is absent, and record that fallback.
  2. A base KUID requests revision zero first; highest revision is a logged
     fallback only when the base is absent. Revision 127 is an erased/sentinel
     reference only if there is no concrete revision-127 candidate.
  3. For duplicate identities prefer a candidate with a config, then the most
     stored entries, then archive load order. Every runner-up is recorded.
     This is the export policy; native duplicate precedence remains unproved.
  4. Nothing is renamed, and no asset is substituted by name or proximity.

Validation: negative built-in IDs must be built-in dir names (``kuid _N c`` /
``kuid2 _N c v``); positive author IDs are accepted as ``kuid N c``; a KUID2
revision must come from a ``kuid2`` directory or a config ``version`` field.
Missing and conflicting resolutions are reported by KUID/revision/referrer.

Usage:
    python kuid_resolver.py --archive builtin/mobile-3.ja --kuid=-18:1237
    from kuid_resolver import Resolver
    res = Resolver()                     # scans all archives once
    e = res.resolve((-1, 100413, 0), referrer="route kuid-table 45")
    e.archive, e.dir, e.version, e.info  # provenance
    res.write_report("ja-lab/out/record58/kuid_resolution.json")
"""
import argparse
import hashlib
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(ROOT, "content"))
from ja_format import JaArchive, JaError  # noqa: E402   (archive reader)
MOBILE_DUMP = os.path.expanduser(os.path.join("~", "Downloads", "Trainz mobile"))
RESOURCE_ROOTS = [os.path.join(MOBILE_DUMP, folder, "TrainzResources")
                  for folder in ("files (main trainz assets)", "files")]
DUMP = next((path for path in RESOURCE_ROOTS if os.path.isfile(os.path.join(path, "Data.ja"))),
            RESOURCE_ROOTS[0])
ARCHIVES = ["Base.ja", "Data.ja", "prebuilt.ja", r"builtin\android-1.ja",
            r"builtin\android-2.ja", r"builtin\mobile-1.ja",
            r"builtin\mobile-2.ja", r"builtin\mobile-3.ja"]
DIR_RE = re.compile(r"^kuid2?[ _](_?\d+)[ _](\d+)(?:[ _](\d+))?$", re.I)


class KuidError(ValueError):
    pass


def parse_kuid(value):
    """Accept 'user:content', dict {'kuid': .., 'version': ..}, int arrays."""
    version = 0
    if isinstance(value, dict):
        version = int(value.get("version", 0) or 0)
        value = value.get("kuid")
    if value is None:
        raise KuidError("empty kuid reference")
    if isinstance(value, (list, tuple)):
        if len(value) == 2:
            user, content = int(value[0]), int(value[1])
            return user, content, version
        raise KuidError("unrecognised kuid array %r" % (value,))
    text = str(value).strip()
    m = re.match(r"^(-?\d+):(\d+)(?::(\d+))?$", text)
    if not m:
        raise KuidError("unrecognised kuid %r" % text)
    if m.group(3):
        version = int(m.group(3))
    return int(m.group(1)), int(m.group(2)), version


def kuid_string(user, content, version=0):
    if version:
        return "kuid2 %d:%d:%d" % (user, content, version)
    return "%d:%d" % (user, content)


def dir_kuid(dirname):
    """(user, content, version) from a KUID directory name, or None."""
    base = dirname.replace("\\", "/").rstrip("/").rsplit("/", 1)[-1]
    m = DIR_RE.match(base)
    if not m:
        return None
    return (int(m.group(1).replace("_", "-")), int(m.group(2)),
            int(m.group(3) or 0))


class Entity(object):
    """One concrete asset candidate with provenance."""

    __slots__ = ("user", "content", "version", "archive", "dir", "config_bytes",
                 "config_sha", "entry_count", "has_config", "order", "config_sha256")

    def __init__(self, user, content, version, archive, directory):
        self.user = user
        self.content = content
        self.version = version
        self.archive = archive
        self.dir = directory
        self.config_bytes = None
        self.config_sha = None
        self.config_sha256 = None
        self.entry_count = 0
        self.has_config = False
        self.order = 0

    @property
    def key(self):
        return (self.user, self.content, self.version)

    def as_dict(self):
        return {"user": self.user, "content": self.content,
                "version": self.version, "archive": self.archive,
                "dir": self.dir, "configBytes": self.config_bytes,
                "configSha16": self.config_sha,
                "configSha256": self.config_sha256,
                "entries": self.entry_count}


class Resolver(object):
    def __init__(self, resources=DUMP, archives=None, inventory=None,
                 verbose=True):
        self.resources = resources
        self.archives = archives or ARCHIVES
        self.inventory = inventory
        self.by_key = {}            # (u,c,v) -> [Entity, ...] load order
        self.dirs = {}              # original dir -> [(archive, Entity)]
        self.duplicates = []        # same (u,c,v) in >1 archive
        self.version_fallbacks = []
        self.obsolete_fallbacks = []
        self._obsolete = {}
        self.missing = []
        self.conflicts = []
        self._hash_cache = {}
        self._load(verbose)

    # -------------------------------------------------------------- loading
    def _load(self, verbose):
        if not any(os.path.isfile(os.path.join(self.resources, rel)) for rel in self.archives):
            raise FileNotFoundError(f"No requested .ja archives found under {self.resources}")
        for order, rel in enumerate(self.archives):
            path = os.path.join(self.resources, rel)
            if not os.path.isfile(path):
                if verbose:
                    print("resolver: skip missing", path)
                continue
            ja = JaArchive(path)
            per_dir = {}
            for rec in ja.records:
                d = rec["name"].replace("\\", "/").rsplit("/", 1)[0]
                per_dir.setdefault(d, []).append(rec)
            for d, entries in per_dir.items():
                k = dir_kuid(d)
                if k is None:
                    continue
                e = Entity(k[0], k[1], k[2], rel, d)
                e.entry_count = len(entries)
                e.order = order
                cfg = next((r for r in entries
                            if r["name"].lower().endswith("config.chump")), None)
                if cfg is not None:
                    e.has_config = True
                    e.config_bytes = cfg.get("unc")
                    cfg_data,complete,_=ja.get_data(cfg,allow_partial=False)
                    if not complete or not ja.check(cfg,cfg_data): raise KuidError(f'Incomplete or corrupt config: {rel}/{d}')
                    e.config_sha256=hashlib.sha256(cfg_data).hexdigest()
                    e.config_sha=e.config_sha256[:16]
                    from chump_read import parse_chump
                    tree=parse_chump(cfg_data)
                    obsolete=tree.get('obsolete-table',{})
                    for _,old,_ in self.references({'obsolete-table':obsolete}):
                        old_key=parse_kuid(old)
                        self._obsolete.setdefault(old_key,[]).append(e)
                        if old_key[2]==127:
                            self._obsolete.setdefault((old_key[0],old_key[1],0),[]).append(e)
                self.by_key.setdefault(k, []).append(e)
                self.dirs.setdefault(d, []).append((rel, e))
            ja.close()
        # selection order: full asset (config, then most entries) first; the
        # archive-stored script-library copies sort behind the built-in asset.
        for k, ents in self.by_key.items():
            ents.sort(key=lambda e: (not e.has_config, -e.entry_count,
                                     e.order))
        # duplicate detection: same (u,c,v) in different archives
        for k, ents in self.by_key.items():
            archives = {e.archive for e in ents}
            if len(archives) > 1:
                self.duplicates.append({
                    "kuid": kuid_string(*k),
                    "candidates": [e.as_dict() for e in ents],
                })

    # ------------------------------------------------------------ resolving
    def candidates(self, user, content, version=None):
        if version is not None:
            exact = self.by_key.get((user, content, version))
            if exact:
                return list(exact)
        versions = sorted((k for k in self.by_key
                           if k[0] == user and k[1] == content),
                          key=lambda k: -k[2])
        if not versions:
            return []
        return list(self.by_key[versions[0]])

    def resolve(self, value, referrer=None, required=True):
        user, content, version = (
            parse_kuid(value) if not isinstance(value, tuple) else value)
        requested_version=version
        requested=kuid_string(user,content,requested_version)
        if not isinstance(user, int):
            user = int(user)
        if user > 0 and user < 1:
            raise KuidError("invalid author id %d" % user)
        # Many tables use 127 as a sentinel; concrete KUID2 revision 127
        # also exists in this corpus and must win when present.
        if version == 127 and (user, content, 127) not in self.by_key:
            version = 0
        exact = self.by_key.get((user, content, version))
        if exact:
            chosen = exact[0]
        else:
            all_versions = sorted(
                (k for k in self.by_key if k[0] == user and k[1] == content),
                key=lambda k: -k[2])
            if not all_versions:
                replacements=self._obsolete.get((user,content,version),[])
                identities={(e.user,e.content) for e in replacements}
                if len(identities)==1:
                    chosen=sorted(replacements,key=lambda e:(-e.version,not e.has_config,-e.entry_count,e.order))[0]
                    self.obsolete_fallbacks.append({'requested':requested,'selected':kuid_string(*chosen.key),
                        'referrer':referrer,'configSha256':chosen.config_sha256,
                        'reason':'selected asset explicitly declares requested KUID in obsolete-table'})
                    return chosen
                if len(identities)>1:
                    self.conflicts.append({'requested':requested,'referrer':referrer,
                        'reason':'ambiguous obsolete-table replacements; refused',
                        'candidates':[e.as_dict() for e in replacements]})
                if required:
                    self.missing.append({
                        "kuid": kuid_string(user, content, version),
                        "revision": version, "referrer": referrer,
                        "requestedRevision": requested_version, "requested": requested,
                        "effectiveRevision":version,
                        "reason": "no archive directory matches user:content",
                    })
                return None
            best = all_versions[0]
            chosen = self.by_key[best][0]
            if best[2] != version:
                self.version_fallbacks.append({
                    "requested": requested, "requestedRevision":requested_version,
                    "effectiveRevision":version,
                    "selected": kuid_string(*best), "referrer": referrer,
                    "reason": "exact revision absent; highest revision used",
                })
        if len(self.by_key.get(chosen.key, [])) > 1:
            self.conflicts.append({
                "kuid": kuid_string(*chosen.key), "referrer": referrer,
                "requested":requested,"requestedRevision":requested_version,
                "selectionReason":"export policy: config, entry count, archive order; native general precedence unproved",
                "selected": chosen.as_dict(),
                "candidates": [e.as_dict()
                               for e in self.by_key[chosen.key][1:]],
                "reason": "same kuid/revision in several archives",
            })
        return chosen

    def config(self, entity):
        """Parse the asset config.chump (cached). Returns a chump tree."""
        from chump_read import parse_chump
        cache = getattr(self, "_config_cache", None)
        if cache is None:
            cache = self._config_cache = {}
        cache_key = (entity.key, entity.archive, entity.dir)
        if cache_key in cache:
            return cache[cache_key]
        path = os.path.join(self.resources, entity.archive)
        with JaArchive(path) as ja:
            rec = next((r for r in ja.records
                        if r["name"].replace("\\", "/").lower() ==
                        (entity.dir + "/config.chump").lower()), None)
            if rec is None:
                raise KuidError("no config.chump in %s" % entity.dir)
            data, complete, _ = ja.get_data(rec, allow_partial=False)
        if not complete:
            raise KuidError("incomplete config.chump in %s" % entity.dir)
        e = entity
        e.config_bytes = len(data)
        e.config_sha = hashlib.sha256(data).hexdigest()[:16]
        e.config_sha256=hashlib.sha256(data).hexdigest()
        tree = parse_chump(data)
        cache[cache_key] = tree
        return tree

    # ------------------------------------------------------------ closure
    def references(self, tree):
        """Every KUID-valued config entry as (path, value, kind)."""
        out = []

        def walk(prefix, value):
            if isinstance(value, dict):
                if "kuid" in value and isinstance(value["kuid"], str):
                    out.append((prefix, value, "kuid"))
                    return
                for k, v in value.items():
                    walk("%s/%s" % (prefix, k), v)
            elif isinstance(value, list):
                for i, v in enumerate(value):
                    walk("%s#%d" % (prefix, i), v)
        for k, v in tree.items():
            if str(k).startswith("__"):
                continue
            walk(str(k), v)
        return out

    def closure(self, roots, max_nodes=4000):
        """Recursive dependency closure. roots: [(value, referrer), ...]."""
        seen = set()
        queue = list(roots)
        nodes = []
        while queue:
            value, referrer = queue.pop(0)
            try:
                user, content, version = parse_kuid(value)
            except KuidError as e:
                self.conflicts.append({"referrer": referrer,
                                       "reason": "unparsable kuid %r" % value})
                continue
            key = (user, content, version)
            if key in seen:
                continue
            seen.add(key)
            ent = self.resolve(value, referrer=referrer)
            if ent is None:
                continue
            nodes.append({"kuid": kuid_string(user, content, version),
                          "resolved": ent.as_dict(), "referrer": referrer})
            if len(nodes) > max_nodes:
                break
            # only follow asset-level dependencies for scenery/vehicles/etc.
            try:
                tree = self.config(ent)
            except Exception:  # noqa: BLE001 - unreadable configs are skipped
                continue
            for path, value2, _kind in self.references(tree):
                if isinstance(value2, dict):
                    queue.append((value2, "%s (%s)" %
                                  (kuid_string(*ent.key), path)))
        return nodes

    # -------------------------------------------------------------- report
    def write_report(self, path, extra=None):
        # Hash every candidate for a duplicate identity actually requested by
        # this import. Keep unrelated archive inventory rows explicitly unread.
        selected={r['kuid'] for r in self.conflicts if r.get('selected')}
        cache=getattr(self,'_payload_hash_cache',{})
        self._payload_hash_cache=cache
        def provenance(row,required):
            key=(row['archive'],row['dir'])
            if required and key not in cache:
                h=hashlib.sha256();prefix=row['dir'].replace('\\','/')+'/'
                with JaArchive(os.path.join(self.resources,row['archive'])) as ja:
                    entries=sorted((r for r in ja.records if r['name'].replace('\\','/').startswith(prefix)),
                                   key=lambda r:r['name'].replace('\\','/'))
                    for record in entries:
                        name=record['name'].replace('\\','/')[len(prefix):].encode('utf-8')
                        payload,complete,_=ja.get_data(record,allow_partial=False)
                        if not complete:raise KuidError('Incomplete duplicate candidate payload')
                        h.update(len(name).to_bytes(4,'little'));h.update(name)
                        h.update(len(payload).to_bytes(8,'little'));h.update(payload)
                cache[key]=h.hexdigest()
            row['payloadSha256']=cache.get(key)
            row['payloadHashStatus']='verified' if key in cache else 'not requested by this import'
            row['payloadHashModel']='SHA256 of sorted relative filename length/name and decoded payload length/bytes'
        for group in self.duplicates:
            for row in group['candidates']:provenance(row,group['kuid'] in selected)
        for group in self.conflicts:
            if not group.get('selected'):continue
            provenance(group['selected'],True)
            for row in group.get('candidates',[]):provenance(row,True)
        doc = {
            "schema": "kuid-resolution/1",
            "archives": self.archives,
            "distinctAssets": len(self.by_key),
            "duplicates": self.duplicates,
            "versionFallbacks": self.version_fallbacks,
            "obsoleteFallbacks": self.obsolete_fallbacks,
            "missing": self.missing,
            "conflicts": self.conflicts,
        }
        if extra:
            doc.update(extra)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as f:
            json.dump(doc, f, indent=1, ensure_ascii=False)
        return doc

    def summary(self):
        return ("%d assets, %d duplicate groups, %d version fallbacks, "
                "%d missing, %d conflicts" %
                (len(self.by_key), len(self.duplicates),
                 len(self.version_fallbacks), len(self.missing),
                 len(self.conflicts)))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Resolve KUIDs against the original Trainz archives.")
    parser.add_argument("--resources", default=DUMP, help="TrainzResources directory containing the original archives")
    parser.add_argument("--archive", action="append", help="Limit lookup to this archive, relative to TrainzResources")
    parser.add_argument("--kuid", action="append", help="Look up this KUID (repeatable, use --kuid=-1:123 for negative IDs)")
    args = parser.parse_args()
    res = Resolver(resources=args.resources, archives=args.archive, verbose=not args.kuid)
    if args.kuid:
        results = []
        missing = False
        for value in args.kuid:
            entry = res.resolve(value, referrer="command line", required=False)
            results.append({"requested": value, "selected": entry.as_dict() if entry else None})
            missing |= entry is None
        print(json.dumps(results, indent=2))
        raise SystemExit(int(missing))
    print(res.summary())
    out = os.path.join(ROOT, "ja-lab", "out", "record58",
                       "kuid_resolution.json")
    res.write_report(out)
    print("wrote", out)
