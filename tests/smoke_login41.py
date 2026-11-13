#!/usr/bin/env python3
"""Real HBS TCP login test with independent libsodium and an owned temporary Mongo."""
import argparse
import ctypes
import ctypes.util
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import signal
import socket
import struct
import subprocess
import tempfile
import time
import uuid

from smoke_dotnet import free_ports, read_exact, wait_listener
from smoke_mongo import TestMongo

ROOT = Path(__file__).resolve().parents[1]


class Sodium:
    def __init__(self):
        self.lib = ctypes.CDLL(ctypes.util.find_library('sodium') or 'libsodium.so.23')
        self.lib.sodium_init()
        pointer = ctypes.c_void_p
        for name, args in {
            'crypto_box_keypair': [pointer, pointer],
            'crypto_box_easy': [pointer, pointer, ctypes.c_ulonglong, pointer, pointer, pointer],
            'crypto_box_open_easy': [pointer, pointer, ctypes.c_ulonglong, pointer, pointer, pointer],
            'crypto_secretbox_easy': [pointer, pointer, ctypes.c_ulonglong, pointer, pointer],
            'crypto_secretbox_open_easy': [pointer, pointer, ctypes.c_ulonglong, pointer, pointer],
        }.items():
            getattr(self.lib, name).argtypes = args
            getattr(self.lib, name).restype = ctypes.c_int

    def keypair(self):
        public, private = ctypes.create_string_buffer(32), ctypes.create_string_buffer(32)
        assert self.lib.crypto_box_keypair(public, private) == 0
        return public.raw, private.raw

    def crypt(self, name, data, nonce, *keys):
        opening = 'open' in name
        size = len(data) + (-16 if opening else 16)
        assert size >= 0
        output = ctypes.create_string_buffer(max(1, size))
        assert getattr(self.lib, name)(output, data, len(data), nonce, *keys) == 0, 'NaCl MAC/box failure'
        return output.raw[:size]


def string(value):
    return struct.pack('>i', -1) if value is None else struct.pack('>i', len(value.encode())) + value.encode()


def frame(identifier, data):
    return struct.pack('>H', identifier) + len(data).to_bytes(3, 'big') + b'\0\0' + data


def receive(stream):
    header = read_exact(stream, 7)
    return int.from_bytes(header[:2], 'big'), read_exact(stream, int.from_bytes(header[2:5], 'big'))


def increment(nonce):
    return (int.from_bytes(nonce, 'little') + 2).to_bytes(24, 'little')


def login(port, sodium, server_key, user_id=0, token=None, major=41, fragmented=False, fixtures=None):
    with socket.create_connection(('127.0.0.1', port), timeout=20) as stream:
        hello = struct.pack('>5i', 1, 1, major, 0, 116) + string('fixture-fingerprint') + struct.pack('>2i', 2, 2)
        hello_frame = frame(10100, hello)
        if fragmented:
            for part in (hello_frame[:2], hello_frame[2:6], hello_frame[6:]):
                stream.sendall(part)
        else:
            stream.sendall(hello_frame)
        identifier, hello = receive(stream)
        assert identifier == 20100 and len(hello) == 28 and hello[:4] == struct.pack('>i', 24)
        public, private = sodium.keypair()
        client_nonce = os.urandom(24)
        payload = struct.pack('>q', user_id) + string(token) + struct.pack('>3i', major, 0, 116)
        payload += b''.join(string(s) for s in ('fixture-fingerprint', 'udid', 'open-udid', 'Android ARM'))
        payload += struct.pack('>i', 1400000) + b''.join(string(s) for s in ('en', None, '9'))
        payload += b'\x03' + b''.join(string(s) for s in ('device-1', '', 'device-3', 'device-4'))
        payload += b'\x01' + struct.pack('>i', 1234567) + string('') + string('account-field') + struct.pack('>i', 1)
        payload += struct.pack('>i', -1)
        nonce = hashlib.blake2b(public + server_key, digest_size=24).digest()
        encrypted = sodium.crypt('crypto_box_easy', hello[4:] + client_nonce + payload, nonce, server_key, private)
        stream.sendall(frame(10101, public + encrypted))
        identifier, encrypted = receive(stream)
        nonce = hashlib.blake2b(client_nonce + public + server_key, digest_size=24).digest()
        plain = sodium.crypt('crypto_box_open_easy', encrypted, nonce, server_key, private)
        server_nonce, session_key, response = plain[:24], plain[24:56], plain[56:]
        if major != 41:
            assert identifier == 20103 and struct.unpack_from('>i', response)[0] == 8
            if fixtures:
                (fixtures / 'login-failed41.bin').write_bytes(response)
            return {'result': 'version-rejected', 'code': 8}, None
        assert identifier == 20104
        account_id, home_id = struct.unpack_from('>qq', response)
        assert account_id > 0 and account_id == home_id
        token_size = struct.unpack_from('>i', response, 16)[0]
        returned_token = response[20:20 + token_size].decode()
        assert returned_token
        if user_id:
            assert account_id == user_id and returned_token == token, 'reconnect identity changed'
        if fixtures:
            (fixtures / 'server-hello41.bin').write_bytes(hello)
            (fixtures / 'login-ok41.bin').write_bytes(response)
        # Two encrypted frames in one TCP write exercise frame boundaries and counters.
        outgoing = b''
        for _ in range(2):
            client_nonce = increment(client_nonce)
            outgoing += frame(10108, sodium.crypt('crypto_secretbox_easy', b'', client_nonce, session_key))
        stream.sendall(outgoing)
        replies, messages = 0, []
        while replies < 2:
            identifier, encrypted = receive(stream)
            server_nonce = increment(server_nonce)
            response = sodium.crypt('crypto_secretbox_open_easy', encrypted, server_nonce, session_key)
            messages.append(identifier)
            if identifier == 20108:
                assert not response
                replies += 1
            assert len(messages) < 100, 'keepalive replies were not delivered'
        return {'result': 'authenticated', 'keepalives': replies, 'received_message_ids': messages}, (account_id, returned_token)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--dotnet', required=True)
    parser.add_argument('--bin', type=Path, default=ROOT / 'bin/Release/netcoreapp3.1')
    parser.add_argument('--mongod', default=shutil.which('mongod'))
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--fixtures', type=Path, required=True)
    parser.add_argument('--log', type=Path, required=True)
    args = parser.parse_args()
    assert args.mongod, 'mongod is required for an owned disposable database'
    assert (args.bin / 'HBS.dll').is_file()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.fixtures.mkdir(parents=True, exist_ok=True)
    args.log.parent.mkdir(parents=True, exist_ok=True)
    source = (ROOT / 'UCS.Core.Crypto/Key.cs').read_text()
    key_text = re.search(r'\bPublicKey\s*=\s*new byte\[32\]\s*\{([^}]+)', source).group(1)
    server_key = bytes(int(n) for n in re.findall(r'\d+', key_text))
    ports = dict(zip(('game', 'api', 'ready', 'admin', 'mongo'), free_ports(5)))
    with tempfile.TemporaryDirectory(prefix='boom41116-login-') as temporary, args.log.open('w') as log:
        run = Path(temporary)
        for entry in args.bin.iterdir():
            if entry.is_file(): shutil.copy2(entry, run / entry.name)
        shutil.copytree(ROOT / 'Config', run / 'Config')
        shutil.copytree(ROOT / 'Gamefiles', run / 'Gamefiles')
        (run / 'mongo').mkdir()
        database = 'hbs_test_smoke_' + uuid.uuid4().hex
        uri = f'mongodb://127.0.0.1:{ports["mongo"]}/?serverSelectionTimeoutMS=2000&connectTimeoutMS=1000&retryWrites=false'
        changes = {'ServerPort': ports['game'], 'APIPort': ports['api'], 'ReadyNotifierPort': ports['ready'],
                   'AdminChatNotifierPort': ports['admin'], 'UseWebAPI': 'false', 'LogLevel': 0,
                   'MongoConnectionString': uri, 'MongoDatabaseName': database, 'ClientVersion': '41.116'}
        config = run / 'Config/server.properties'
        lines = [line for line in config.read_text().splitlines() if line.split('=', 1)[0] not in changes]
        lines += [str(k) + '=' + str(v) for k, v in changes.items()]
        config.write_text('\n'.join(lines) + '\n')
        mongo_process = subprocess.Popen([args.mongod, '--bind_ip', '127.0.0.1', '--port', str(ports['mongo']),
            '--dbpath', str(run / 'mongo'), '--nounixsocket', '--wiredTigerCacheSizeGB', '0.25',
            '--setParameter', 'diagnosticDataCollectionEnabled=false'], stdout=log, stderr=subprocess.STDOUT)
        process = None
        try:
            mongo = TestMongo(uri, database)
            deadline = time.monotonic() + 30
            while True:
                try: mongo.ping(); break
                except (OSError, EOFError, RuntimeError):
                    if time.monotonic() >= deadline: raise
                    time.sleep(.1)
            assert mongo.player_counts() == {'Players': 0, 'Users': 0}
            environment = {k: v for k, v in os.environ.items() if not k.startswith('BOOM_GAME_TLS_')}
            process = subprocess.Popen([args.dotnet, 'HBS.dll'], cwd=run, env=environment,
                                       stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT)
            wait_listener(ports['game'], process, args.log)
            sodium = Sodium()
            rejected, _ = login(ports['game'], sodium, server_key, major=30, fixtures=args.fixtures)
            assert mongo.player_counts() == {'Players': 0, 'Users': 0}
            fresh, identity = login(ports['game'], sodium, server_key, fragmented=True, fixtures=args.fixtures)
            reconnect, _ = login(ports['game'], sodium, server_key, *identity)
            counts = mongo.player_counts()
            assert counts['Players'] == 1, 'reconnect created another player'
            report = {'runtime': '.NET Core 3.1', 'version_rejection': rejected, 'fresh_login': fresh,
                      'reconnect': reconnect, 'player_count': counts['Players'],
                      'scope': 'real TCP and Mongo login/crypto; home/gameplay payload schemas not validated'}
            args.output.write_text(json.dumps(report, indent=2) + '\n')
            print(json.dumps(report, indent=2))
            print('PASS: real server 41.116 login, reconnect, version rejection, fragmented/coalesced frames, and encrypted keepalives')
        finally:
            if process:
                process.send_signal(signal.SIGINT)
                try: process.wait(timeout=20)
                except subprocess.TimeoutExpired: process.kill(); process.wait()
            mongo_process.terminate()
            try: mongo_process.wait(timeout=20)
            except subprocess.TimeoutExpired: mongo_process.kill(); mongo_process.wait()


if __name__ == '__main__':
    main()
