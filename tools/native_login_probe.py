#!/usr/bin/env python3
"""Execute stock 41.116 ARM response decoders against exported server payloads.

Requires pyelftools and unicorn. This is an isolated native codec test, not an
Android startup, transport/trust-key patch, or gameplay compatibility test.
"""
import argparse
import hashlib
import io
import json
from pathlib import Path
import struct

from elftools.elf.elffile import ELFFile
from unicorn import Uc, UC_ARCH_ARM, UC_MODE_ARM, UC_HOOK_CODE, UC_HOOK_MEM_READ
from unicorn.arm_const import UC_ARM_REG_R0, UC_ARM_REG_R1, UC_ARM_REG_R2, UC_ARM_REG_R3, UC_ARM_REG_SP, UC_ARM_REG_LR, UC_ARM_REG_PC

SHA256 = "9d67d3d853f36027f284dd8fa15d023743e554045b9ef7c1b1f3cb972058617d"
REGS = [UC_ARM_REG_R0, UC_ARM_REG_R1, UC_ARM_REG_R2, UC_ARM_REG_R3]
IMPORTS, STOP, STACK, HEAP = 0x1000000, 0x1800000, 0x2000000, 0x3000000


class Codec:
    def __init__(self, library):
        data = library.read_bytes()
        if hashlib.sha256(data).hexdigest() != SHA256:
            raise ValueError("This probe requires the unmodified 41.116 ARM library")
        elf = ELFFile(io.BytesIO(data))
        self.uc = Uc(UC_ARCH_ARM, UC_MODE_ARM)
        segments = [s for s in elf.iter_segments() if s['p_type'] == 'PT_LOAD']
        maximum = max(s['p_vaddr'] + s['p_memsz'] for s in segments)
        self.uc.mem_map(0, (maximum + 4095) & -4096)
        for segment in segments:
            self.uc.mem_write(segment['p_vaddr'], segment.data())
        for address, size in [(IMPORTS, 0x100000), (STOP, 4096), (STACK, 0x100000), (HEAP, 0x2000000)]:
            self.uc.mem_map(address, size)
        self.next_heap = HEAP
        self.callbacks, imports = {}, {}
        self.payload_range = None
        for section in elf.iter_sections():
            if section['sh_type'] not in ('SHT_REL', 'SHT_RELA'):
                continue
            symbols = elf.get_section(section['sh_link'])
            for relocation in section.iter_relocations():
                if not relocation['r_info_sym']:
                    continue  # R_ARM_RELATIVE with load bias zero
                symbol = symbols.get_symbol(relocation['r_info_sym'])
                value, target, kind = symbol['st_value'], relocation['r_offset'], relocation['r_info_type']
                if not value:
                    name = symbol.name
                    if name not in imports:
                        imports[name] = IMPORTS + 16 * len(imports)
                        self.uc.mem_write(imports[name], bytes.fromhex('1eff2fe1'))
                        self.callbacks[imports[name]] = lambda name=name: self.import_call(name)
                    value = imports[name]
                    if name == '__stack_chk_guard':
                        value = self.alloc(4)
                        self.put(value, 0x13579bdf)
                if kind in (21, 22):
                    self.put(target, value)
                elif kind == 2:
                    self.put(target, value + relocation.entry.get('r_addend', self.u32(target)))
        # Local C++ allocation wrappers; no game/network behavior is replaced.
        for address in (0x7218d0, 0x72188c):
            self.callbacks[address] = lambda: self.ret(self.alloc(self.uc.reg_read(UC_ARM_REG_R0)))
        self.uc.hook_add(UC_HOOK_CODE, self.code_hook)
        self.uc.hook_add(UC_HOOK_MEM_READ, self.read_hook)
        if self.u32(0x7bba68 + 0x60) != 0x2d429c:
            raise ValueError("Unexpected ByteStream vtable")

    def alloc(self, size):
        if size < 0 or size > 0x1000000:
            raise ValueError("Unexpected native allocation")
        pointer = self.next_heap
        self.next_heap += (max(size, 1) + 15) & -16
        if self.next_heap >= HEAP + 0x2000000:
            raise ValueError("Probe heap exhausted")
        return pointer

    def u32(self, address):
        return struct.unpack('<I', self.uc.mem_read(address, 4))[0]

    def put(self, address, value):
        self.uc.mem_write(address, struct.pack('<I', value & 0xffffffff))

    def ret(self, value=0):
        self.uc.reg_write(UC_ARM_REG_R0, value)
        self.uc.reg_write(UC_ARM_REG_PC, self.uc.reg_read(UC_ARM_REG_LR))

    def import_call(self, name):
        a, b, c, _ = [self.uc.reg_read(r) for r in REGS]
        if name in ('malloc', '_Znwj', '_Znaj'):
            return self.ret(self.alloc(a))
        if name == 'calloc':
            return self.ret(self.alloc(a * b))
        if name in ('free', '_ZdlPv', '_ZdaPv'):
            return self.ret()
        if name.startswith(('__aeabi_memcpy', '__aeabi_memmove')) or name in ('memcpy', 'memmove'):
            self.uc.mem_write(a, bytes(self.uc.mem_read(b, c)))
            return self.ret(a)
        if name.startswith('__aeabi_memclr'):
            self.uc.mem_write(a, bytes(b))
            return self.ret(a)
        if name == 'memset':
            self.uc.mem_write(a, bytes([b & 255]) * c)
            return self.ret(a)
        if name in ('strlen', 'strnlen'):
            limit = min(b, 0x100000) if name == 'strnlen' else 0x10000
            return self.ret(len(bytes(self.uc.mem_read(a, limit)).split(b'\0', 1)[0]))
        if name == 'strncpy':
            raw = bytes(self.uc.mem_read(b, c)).split(b'\0', 1)[0]
            self.uc.mem_write(a, raw + bytes(max(0, c - len(raw))))
            return self.ret(a)
        raise ValueError("Unexpected native import: " + name)

    def code_hook(self, uc, address, size, data):
        if address == STOP:
            uc.emu_stop()
        elif address in self.callbacks:
            self.callbacks[address]()

    def read_hook(self, uc, access, address, size, value, data):
        if self.payload_range:
            start, end, allocated_end = self.payload_range
            if address < allocated_end and address + size > start and (address < start or address + size > end):
                raise ValueError("Native codec read beyond the declared payload")

    def call(self, address, *arguments):
        self.uc.reg_write(UC_ARM_REG_SP, STACK + 0x100000 - 256)
        self.uc.reg_write(UC_ARM_REG_LR, STOP)
        for register, value in zip(REGS, arguments):
            self.uc.reg_write(register, value)
        self.uc.emu_start(address, STOP, count=1000000)
        if self.uc.reg_read(UC_ARM_REG_PC) != STOP:
            raise ValueError("Native instruction budget exceeded")
        return self.uc.reg_read(UC_ARM_REG_R0)

    def decode(self, payload, message_id):
        message, source = self.alloc(0x400), self.alloc(len(payload) + 0x10000)
        stream = message + 8
        self.uc.mem_write(source, payload)
        self.put(stream, 0x7bba68)
        self.put(stream + 0x14, len(payload))
        self.put(stream + 0x1c, source)
        self.put(stream + 0x20, len(payload))
        self.payload_range = source, source + len(payload), self.next_heap
        self.call({20100: 0x60a708, 20104: 0x56d0e5, 20103: 0x2304cd}[message_id], message)
        consumed = self.u32(stream + 0x10)
        if consumed != len(payload):
            raise ValueError(f"Native {message_id} consumed {consumed}/{len(payload)} bytes")
        result = dict(message=message_id, consumed=consumed)
        if message_id == 20104:
            result['version'] = [self.u32(message + off) for off in (0x70, 0x74, 0x78)]
            if result['version'] != [41, 116, 0]:
                raise ValueError("Native LoginOk decoded the wrong version fields")
        return result

    def verify_request_encoder(self, expected):
        def stream(data=b''):
            pointer, buffer = self.alloc(0x80), self.alloc(len(data) + 8192)
            self.uc.mem_write(buffer, data)
            self.put(pointer, 0x7bba68)
            self.put(pointer + 0x14, len(data))
            self.put(pointer + 0x1c, buffer)
            self.put(pointer + 0x20, len(data) + 8192)
            return pointer

        def string(value):
            raw = struct.pack('>i', -1) if value is None else struct.pack('>i', len(value.encode())) + value.encode()
            return self.call(0x238dcc, stream(raw), 900000)

        message = self.alloc(0x400)
        reader = stream()
        self.uc.mem_write(message + 8, bytes(self.uc.mem_read(reader, 0x40)))
        self.put(message + 0x50, 1)
        self.put(message + 0x54, self.call(0x160720, stream(struct.pack('>q', 12345))))
        self.put(message + 0x58, string('test-token'))
        self.put(message + 0x5c, 41)
        self.put(message + 0x60, 116)
        for offset, value in [(0x64, 'fixture-fingerprint'), (0x68, 'udid'), (0x6c, 'open-udid'),
                              (0x70, 'Android ARM'), (0x88, None), (0x8c, '9')]:
            self.put(message + offset, string(value))
        locale = self.alloc(0x20)
        self.put(locale + 0xc, 1400000)
        self.put(message + 0x84, locale)
        for offset, value in [(0x74, 'en'), (0xb4, 'device-1'), (0xc4, ''), (0xd4, 'device-3'),
                              (0xe4, 'device-4'), (0x94, ''), (0xa4, 'account-field')]:
            pointer = string(value)
            self.uc.mem_write(message + offset, bytes(self.uc.mem_read(pointer, 16)))
        self.put(message + 0x90, 1234567)
        self.uc.mem_write(message + 0xf4, b'\x01\x01\x01')
        # Skip only the obfuscated prelude in this isolated test.
        # The actual encoder body, tail call and all ByteStream writers execute.
        self.callbacks[0x4aa9fe] = lambda: self.uc.reg_write(UC_ARM_REG_PC, 0x4ab405)
        self.call(0x4aa9e1, message)
        length = self.u32(message + 8 + 0x10)
        buffer = self.u32(message + 8 + 0x1c)
        actual = bytes(self.uc.mem_read(buffer, length))
        if actual != expected:
            raise ValueError(f'Native Login encoder disagrees with the server fixture ({len(actual)}/{len(expected)} bytes)')
        return dict(message=10101, encoded=length, obfuscation_prelude_skipped=True, matches_server_fixture=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--lib', required=True, type=Path)
    parser.add_argument('--fixtures', required=True, type=Path)
    parser.add_argument('--output', type=Path)
    args = parser.parse_args()
    results = [Codec(args.lib).decode((args.fixtures / name).read_bytes(), identifier)
               for name, identifier in [('server-hello41.bin', 20100), ('login-ok41.bin', 20104), ('login-failed41.bin', 20103)]]
    request = args.fixtures / 'login41.bin'
    encoded = Codec(args.lib).verify_request_encoder(request.read_bytes()) if request.exists() else None
    report = json.dumps(dict(lib_sha256=SHA256, native_decoders=results, native_request_encoder=encoded), indent=2)
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(report + '\n')
    print(report)
    print('PASS: stock 41.116 native response decoders consumed every payload byte')


if __name__ == '__main__':
    main()
