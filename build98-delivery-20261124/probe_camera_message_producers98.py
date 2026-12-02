"""Run original Driver camera and Map view producer branches up to GS message creation."""

import argparse
import hashlib
import json
from pathlib import Path
import struct
import sys

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE / "oracle-deps"), str(HERE / "oracle_native")]
from native81 import BINARY, Native
from unicorn import UC_HOOK_CODE
from unicorn.arm_const import UC_ARM_REG_PC, UC_ARM_REG_R0, UC_ARM_REG_R1, UC_ARM_REG_R2, UC_ARM_REG_R3
from unicorn.arm_const import UC_ARM_REG_R4, UC_ARM_REG_R5, UC_ARM_REG_SP


def replay(map_matrix=False):
    binary = BINARY.read_bytes()
    sha = hashlib.sha256(binary).hexdigest()
    assert sha == "c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66"
    n = Native()
    uc = n.uc
    uc.hook_del(n.service_dispatch)
    camera, world, controller = n.alloc(0x500), n.alloc(0xc20), n.alloc(0x100)
    car_a, car_b, gui = n.alloc(0x300), n.alloc(0x300), n.alloc(0x5400)
    n.write(camera + 0x40, world)
    n.write(camera + 0x234, controller)
    n.write(gui + 0x534c, world)
    n.write(gui + 0x5350, camera)
    senders = {controller + 0x10: "controller", car_a + 0x218: "car A", car_b + 0x218: "car B"}
    stack = 0x30EE000
    def stop(uc, pc, size, data):
        uc.emu_stop()
    for site in (0x8F0150, 0x3E7388):
        uc.hook_add(UC_HOOK_CODE, stop, begin=site, end=site)

    def run(entry):
        uc.reg_write(UC_ARM_REG_R4, camera)
        uc.reg_write(UC_ARM_REG_R5, 0xE0C9BC)
        uc.reg_write(UC_ARM_REG_SP, stack)
        uc.emu_start(entry, 0x30FF000, count=200)
        pc = uc.reg_read(UC_ARM_REG_PC)
        if pc == 0x3E7388:
            return None
        assert pc == 0x8F0150, hex(pc)
        def string(register):
            return bytes(uc.mem_read(uc.reg_read(register), 32)).split(b"\0", 1)[0].decode()
        assert n.read(uc.reg_read(UC_ARM_REG_SP)) == 0
        return [string(UC_ARM_REG_R2), string(UC_ARM_REG_R3), senders[uc.reg_read(UC_ARM_REG_R1)]]

    modes = []
    for previous in range(8):
        events = []
        for current in range(8):
            n.write(camera + 0x224, previous)
            n.write(camera + 0x20C, current)
            event = run(0x3E7248)
            minor = {1: "Internal-View", 2: "External-View", 3: "Tracking-View",
                     6: "Roaming-View", 7: "Roaming-View"}.get(current)
            assert event == (["Camera", minor, "controller"] if minor and previous != current else None)
            events.append(event)
        modes.append(dict(previousRawMode=previous, eventsByCurrentRawMode=events))
    targets = []
    name = {0: None, car_a: "car A", car_b: "car B"}
    for old, new in ((0, 0), (0, car_a), (car_a, car_a), (car_a, car_b), (car_b, 0)):
        n.write(camera + 0x224, 2)
        n.write(camera + 0x20C, 2)
        n.write(camera + 0x220, old + 0x208 if old else 0)
        uc.reg_write(UC_ARM_REG_R0, new)
        event = run(0x3E7198)
        assert event == (None if old == new else ["Camera", "Target-Changed", name[new] or "controller"])
        targets.append(dict(previous=name[old], current=name[new], event=event))
    maps = []
    for previous in ((False, True) if map_matrix else (None,)):
        for enabled in (False, True):
            if previous is not None:
                n.write(world + 0xbc7, int(previous), "B")
                n.write(gui + 0x5359, int(previous), "B")
            uc.reg_write(UC_ARM_REG_R0, gui)
            uc.reg_write(UC_ARM_REG_R1, int(enabled))
            uc.reg_write(UC_ARM_REG_R2, 0)
            event = run(0x4430A8)
            assert event == ["Interface-Event", "MapViewOn" if enabled else "MapViewOff", "controller"]
            row = dict(enabled=enabled, event=event)
            if previous is not None:
                row['previousEnabled'] = previous
            maps.append(row)

    # Confirm what CameraTarget::virtual+0x2c returns for the non-null train selection.
    # TrainControls' secondary CameraTarget has offset 0x14. Its populated vehicle is +0x124.
    controls = n.alloc(0x200)
    n.write(controls + 0x124, car_a)
    train_slot = n.read(0xDEC390 + 0x2C)
    n.write(controls + 0x14, 0xDEC390)
    assert train_slot == 0x571604 and n.call(train_slot, [controls + 0x14])[0] == car_a
    map_object = n.alloc(0x400)
    camera_slot = n.read(0xDE96FC + 0x2C)
    n.write(map_object + 0x39C, 0xDE96FC)
    assert camera_slot == 0x4E11F4 and n.call(camera_slot, [map_object + 0x39C])[0] == map_object
    return dict(elfSha256=sha, producer="0x3e6ed8", cameraModeEntry="0x3e7248",
        targetEntryAfterResolution="0x3e7198", mapScriptSetter="0x411b18", mapProducer="0x4430a8",
        observedMessageFactory="0x8f0150", noRequestBoundary="0x3e7388", destinationWord=0,
        executedSpanSha256={f"{a:#x}-{b:#x}": hashlib.sha256(binary[a:b]).hexdigest()
            for a,b in ((0x3E6ED8,0x3E80D4),(0x4430A8,0x443518),(0x571604,0x571648),(0x4E11F4,0x4E1200))},
        eventFormat=["major", "minor", "sender"], modes=modes, targets=targets, map=maps,
        ownerProof=dict(trainControlsCameraTargetVtable="0xdec390", resolveVehicle="0x571604",
                        selectedVehicleField="+0x124", placedCameraVtable="0xde96fc", resolvePlacedCamera="0x4e11f4",
                        targetCache="new object's GSGameObject at +0x208", targetSender="new object's GSNode at +0x218",
                        controllerSender="GSNode at +0x10 on the controller script object stored at camera+0x234"),
        scope="Original ARM branches with controlled raw modes and resolved target objects. Recorded before message allocation, posting or script delivery. The Map cases record the explicit map-toggle notification before subsequent GUI work; interactive camera-mode normalization and incidental changes caused by opening or closing the map are outside the replay.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("--map-matrix", action="store_true")
    args = parser.parse_args()
    result = replay(args.map_matrix)
    with args.receipt.open("x", encoding="utf-8") as output:
        json.dump(result, output, indent=2)
        output.write("\n")
