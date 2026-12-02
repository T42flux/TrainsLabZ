"""kuid_hash.py - Trainz KUID -> asset database bucket name ("hash-XX").

Reverse-engineered from libtrainz_ang1gs.so @0x0071B784 (function containing
the sprintf(buffer, "hash-%02X", h) at 0x71B880):

    V = (user_id XOR content_id) & 0xFFFFFFFF
    h = V ^ (V >> 8) ^ (V >> 16) ^ (V >> 24)      # == XOR of all four bytes
    bucket = "hash-%02X" % h

(user_id/content_id XOR is symmetric; negative user ids are two's complement.)

Verified against the on-disk dump:
    kuid  447264:1014   -> hash-00
    kuid  447264:1013   -> hash-03
    kuid  -1:101119     -> hash-74
    kuid  -3:10157      -> hash-88
    kuid -16:2033       -> hash-F9
    kuid2 401543:1185:127 -> hash-04 (version not part of the hash)

Usage:
  python kuid_hash.py 447264 1014
  python kuid_hash.py --selftest
"""
import sys

SAMPLES = [
    (447264, 1014, "hash-00"),
    (447264, 1013, "hash-03"),
    (-1, 101119, "hash-74"),
    (-3, 10157, "hash-88"),
    (-16, 2033, "hash-F9"),
    (401543, 1185, "hash-04"),
]


def bucket_for(kuid, user_id):
    v = (kuid ^ user_id) & 0xFFFFFFFF
    h = v ^ (v >> 8) ^ (v >> 16) ^ (v >> 24)
    return "hash-%02X" % (h & 0xFF)


def asset_dir(kuid, user_id, version=None):
    """Directory path for a KUID inside the asset database (version optional)."""
    if version is None:
        name = "kuid %d %d" % (user_id, kuid)
    else:
        name = "kuid2 %d %d %d" % (user_id, kuid, version)
    return "%s/%s" % (bucket_for(kuid, user_id), name)


def selftest():
    ok = True
    for kuid, user, expect in SAMPLES:
        got = bucket_for(kuid, user)
        flag = "OK " if got == expect else "FAIL"
        if got != expect:
            ok = False
        print(f"{flag} kuid {user}:{kuid} -> {got} (expect {expect})")
    print("selftest:", "PASS" if ok else "FAIL")
    return 0 if ok else 1


def main(argv):
    if not argv or argv[0] in ("-h", "--help"):
        print(__doc__)
        return 0
    if argv[0] == "--selftest":
        return selftest()
    if len(argv) >= 2:
        kuid, user = int(argv[0]), int(argv[1])
        version = int(argv[2]) if len(argv) > 2 else None
        print(asset_dir(kuid, user, version))
        return 0
    print(__doc__)
    return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
