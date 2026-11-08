"""Minimal Mongo commands for the smoke runner's disposable loopback database.

No authentication/TLS/SRV support: this helper deliberately accepts only a local
test mongod and operates only on a freshly generated hbs_test_smoke_* database.
The server under test still uses its real MongoDB driver and persistence code.
"""
import ipaddress
import socket
import struct
from urllib.parse import parse_qs, urlsplit


def loopback_endpoint(uri):
    parsed = urlsplit(uri)
    if parsed.scheme != 'mongodb' or parsed.username is not None or parsed.password is not None:
        raise ValueError('test Mongo must be an unauthenticated mongodb:// loopback URI')
    host = parsed.hostname
    try:
        local = host == 'localhost' or ipaddress.ip_address(host).is_loopback
    except ValueError:
        local = False
    if not local or parsed.path not in ('', '/') or parsed.fragment:
        raise ValueError('test Mongo must have one loopback host and no database path or fragment')
    options = {key.lower(): values for key, values in parse_qs(parsed.query).items()}
    if any(value.lower() != 'false' for key in ('tls', 'ssl') for value in options.get(key, [])):
        raise ValueError('test Mongo TLS is unsupported; use an owned disposable loopback mongod')
    return host, parsed.port or 27017


def document(fields):
    encoded = bytearray()
    for key, value in fields.items():
        name = key.encode('utf-8') + b'\0'
        if isinstance(value, str):
            raw = value.encode('utf-8') + b'\0'
            encoded += b'\x02' + name + struct.pack('<i', len(raw)) + raw
        elif isinstance(value, dict):
            encoded += b'\x03' + name + document(value)
        elif isinstance(value, int):
            if -(1 << 31) <= value < (1 << 31):
                encoded += b'\x10' + name + struct.pack('<i', value)
            else:
                encoded += b'\x12' + name + struct.pack('<q', value)
        else:
            raise TypeError('unsupported smoke BSON value')
    return struct.pack('<i', len(encoded) + 5) + encoded + b'\0'


def raw_fields(data):
    """Read BSON field boundaries without logging/decoding saved credential data."""
    if len(data) < 5:
        raise ValueError('truncated Mongo BSON response')
    length = struct.unpack_from('<i', data)[0]
    if length != len(data) or length < 5 or data[-1] != 0:
        raise ValueError('invalid Mongo BSON response')
    position = 4
    result = {}

    def available(count):
        if count < 0 or position + count > length - 1:
            raise ValueError('truncated Mongo BSON response')

    def value_length(minimum):
        available(4)
        size = struct.unpack_from('<i', data, position)[0]
        if size < minimum:
            raise ValueError('invalid Mongo BSON field length')
        return size

    def cstring_end():
        end = data.find(b'\0', position, length - 1)
        if end < 0:
            raise ValueError('unterminated Mongo BSON field')
        return end

    while position < length - 1:
        kind = data[position]
        position += 1
        end = cstring_end()
        name = data[position:end].decode('utf-8')
        position = end + 1
        start = position
        if kind in (1, 16, 18):
            format_ = {1: '<d', 16: '<i', 18: '<q'}[kind]
            available(struct.calcsize(format_))
            position += struct.calcsize(format_)
        elif kind in (2, 13, 14):
            size = value_length(1)
            available(4 + size)
            position += 4 + size
            if data[position - 1] != 0:
                raise ValueError('unterminated Mongo BSON string')
        elif kind in (3, 4, 15):
            size = value_length(14 if kind == 15 else 5)
            available(size)
            position += size
            if data[position - 1] != 0:
                raise ValueError('unterminated Mongo BSON document')
        elif kind == 5:
            size = value_length(0)
            available(5 + size)
            position += 5 + size
        elif kind in (7, 8, 9, 17, 19):
            size = {7: 12, 8: 1, 9: 8, 17: 8, 19: 16}[kind]
            available(size)
            position += size
        elif kind == 11:
            position = cstring_end() + 1
            position = cstring_end() + 1
        elif kind == 12:
            size = value_length(1)
            available(4 + size + 12)
            if data[position + 4 + size - 1] != 0:
                raise ValueError('unterminated Mongo BSON DBPointer')
            position += 4 + size + 12
        elif kind not in (6, 10, 127, 255):
            raise ValueError('unsupported Mongo BSON response type: ' + str(kind))
        if position > length - 1:
            raise ValueError('truncated Mongo BSON response')
        result[name] = (kind, data[start:position])
    return result


def numeric_fields(data):
    formats = {1: '<d', 16: '<i', 18: '<q'}
    return {name: struct.unpack(formats[kind], value)[0]
            for name, (kind, value) in raw_fields(data).items() if kind in formats}


def read_exact(stream, count):
    chunks = bytearray()
    while len(chunks) < count:
        block = stream.recv(count - len(chunks))
        if not block:
            raise EOFError('Mongo closed its test command connection')
        chunks.extend(block)
    return bytes(chunks)


class TestMongo:
    def __init__(self, uri, database):
        self.endpoint = loopback_endpoint(uri)
        suffix = database[len('hbs_test_smoke_'):]
        if not database.startswith('hbs_test_smoke_') or len(suffix) != 32 or any(c not in '0123456789abcdef' for c in suffix):
            raise ValueError('smoke commands require a fresh hbs_test_smoke_<UUID hex> database')
        self.database = database

    def command(self, fields, raw=False):
        fields = dict(fields, **{'$db': self.database})
        body = struct.pack('<i', 0) + b'\0' + document(fields)
        request_id = 71
        packet = struct.pack('<4i', 16 + len(body), request_id, 0, 2013) + body
        with socket.create_connection(self.endpoint, timeout=4) as connection:
            connection.sendall(packet)
            length, _, response_to, opcode = struct.unpack('<4i', read_exact(connection, 16))
            if opcode != 2013 or response_to != request_id or not 21 <= length <= 1024 * 1024:
                raise ValueError('unexpected Mongo test response header')
            reply = read_exact(connection, length - 16)
        flags = struct.unpack_from('<I', reply)[0]
        if reply[4] != 0 or flags & 2:
            raise ValueError('unexpected Mongo test response flags/sections')
        payload = reply[5:-4] if flags & 1 else reply[5:]
        result = numeric_fields(payload)
        if result.get('ok') != 1:
            raise RuntimeError('disposable Mongo test command failed')
        return payload if raw else result

    def ping(self):
        self.command({'ping': 1})

    def player_counts(self):
        return {name: self.command({'count': name, 'query': {}})['n'] for name in ('Players', 'Users')}

    def paired_player_state(self, player_id):
        # Inspect only our one throwaway account. Compare raw state across login
        # without exposing its stored token or other fields in test output.
        reply = raw_fields(self.command({'find': 'Players', 'filter': {'_id': player_id},
            'projection': {'_id': 0, 'Avatar': 1, 'Home': 1, 'Revision': 1},
            'limit': 1, 'batchSize': 1}, raw=True))
        cursor = raw_fields(reply['cursor'][1])
        batch = raw_fields(cursor['firstBatch'][1])
        if set(batch) != {'0'} or batch['0'][0] != 3:
            raise AssertionError('throwaway player state was not found')
        state = batch['0'][1]
        fields = raw_fields(state)
        if not {'Avatar', 'Home', 'Revision'}.issubset(fields) or any(fields[name][0] not in (2, 3) for name in ('Avatar', 'Home')):
            raise AssertionError('throwaway account lacks a paired avatar/home')
        return state

    def drop(self):
        self.command({'dropDatabase': 1})
