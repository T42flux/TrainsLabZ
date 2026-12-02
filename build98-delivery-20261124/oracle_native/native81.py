"""Restore the archived harness's missing ARM loader and import inventory.

The Surveyor replay maps the captured process over this initial image. Import
addresses are read from the original ELF and rebound by the existing captured
runtime. Only the harness's expressly installed service hooks can intercept
execution.
"""
from pathlib import Path
import struct

from elftools.elf.elffile import ELFFile
from elftools.elf.relocation import RelocationSection
from unicorn import Uc, UC_ARCH_ARM, UC_MODE_ARM, UC_HOOK_CODE
from unicorn.arm_const import (
    UC_ARM_REG_FPEXC, UC_ARM_REG_LR, UC_ARM_REG_PC,
    UC_ARM_REG_R0, UC_ARM_REG_R1, UC_ARM_REG_R2, UC_ARM_REG_R3, UC_ARM_REG_SP,
)

BINARY = Path(__file__).absolute().parents[2] / "TrainsLabZ/research/references/apk-libs/libtrainz_ang1gs.so"
REGS = (UC_ARM_REG_R0, UC_ARM_REG_R1, UC_ARM_REG_R2, UC_ARM_REG_R3)
IMPORTS = {}
with BINARY.open("rb") as stream:
    image = ELFFile(stream)
    for table in image.iter_sections():
        if not isinstance(table, RelocationSection):
            continue
        symbols = image.get_section(table["sh_link"])
        for relocation in table.iter_relocations():
            index = relocation["r_info_sym"]
            if index and relocation["r_info_type"] in (21, 22):
                symbol = symbols.get_symbol(index)
                if symbol["st_shndx"] == "SHN_UNDEF":
                    IMPORTS[relocation["r_offset"]] = symbol.name


def word_f(value):
    return struct.unpack("<I", struct.pack("<f", value))[0]


def words_d(value):
    return struct.unpack("<II", struct.pack("<d", value))


class Native:
    def __init__(self):
        self.uc = Uc(UC_ARCH_ARM, UC_MODE_ARM)
        self.uc.mem_map(0, 0x1100000)
        self.uc.mem_map(0x2000000, 0x100000)
        self.uc.mem_map(0x3000000, 0x100000)
        self.uc.reg_write(UC_ARM_REG_FPEXC, 0x40000000)
        with BINARY.open("rb") as stream:
            for segment in ELFFile(stream).iter_segments():
                if segment["p_type"] == "PT_LOAD":
                    self.uc.mem_write(segment["p_vaddr"], segment.data())
        self.next_alloc = 0x2001000
        self.hooks = {}
        self.trace = []
        self.service_dispatch = self.uc.hook_add(UC_HOOK_CODE, self._service_hook)

    def narrow_service_dispatch(self):
        """Install the existing service callbacks at their exact entry addresses."""
        self.uc.hook_del(self.service_dispatch)
        self.service_dispatch = tuple(self.uc.hook_add(UC_HOOK_CODE, self._service_hook,
            begin=address, end=address) for address in sorted(self.hooks))

    def _service_hook(self, uc, address, size, data):
        callback = self.hooks.get(address)
        if callback is not None:
            callback(self)
            uc.reg_write(UC_ARM_REG_PC, uc.reg_read(UC_ARM_REG_LR))

    def alloc(self, size, align=8):
        start = (self.next_alloc + align - 1) & -align
        self.next_alloc = start + size
        self.uc.mem_write(start, bytes(size))
        return start

    def read(self, address, kind="I"):
        fmt = "<" + kind
        return struct.unpack(fmt, self.uc.mem_read(address, struct.calcsize(fmt)))[0]

    def write(self, address, value, kind="I"):
        self.uc.mem_write(address, struct.pack("<" + kind, value & 0xFFFFFFFF if kind == "I" else value))

    def call(self, address, words, stack=b"", count=100000):
        sp, stop = 0x30FF000, 0x30FE000
        for i, register in enumerate(REGS):
            self.uc.reg_write(register, words[i] if i < len(words) else 0)
        self.uc.reg_write(UC_ARM_REG_SP, sp)
        self.uc.reg_write(UC_ARM_REG_LR, stop)
        if stack:
            self.uc.mem_write(sp, stack)
        self.uc.emu_start(address, stop, count=count)
        if self.uc.reg_read(UC_ARM_REG_PC) != stop:
            raise RuntimeError("Original ARM call did not return within its instruction budget")
        return self.uc.reg_read(REGS[0]), self.uc.reg_read(REGS[1])
