#!/usr/bin/env python3
"""Start the published HBS.dll with temporary state and verify its listeners.

Uses alternate ports and a deliberately unavailable Mongo endpoint; no real
player save, SQL server or Mongo database is accessed. Python 3, no packages.
"""
import argparse
import json
import os
from pathlib import Path
import shutil
import socket
import ssl
import struct
import subprocess
import tempfile
import time
from urllib.error import HTTPError
from urllib.request import Request, urlopen


def free_ports(count):
    holders = [socket.socket() for _ in range(count)]
    try:
        for holder in holders:
            holder.bind(('127.0.0.1', 0))
        return [holder.getsockname()[1] for holder in holders]
    finally:
        for holder in holders:
            holder.close()


def read_exact(stream, count):
    data = bytearray()
    while len(data) < count:
        chunk = stream.recv(count - len(data))
        if not chunk:
            raise AssertionError('server closed before completing its response')
        data.extend(chunk)
    return bytes(data)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--dotnet', default='dotnet')
    parser.add_argument('--publish', type=Path, default=Path(__file__).resolve().parents[1] / 'bin/Release/netcoreapp3.1/publish')
    parser.add_argument('--log', type=Path, default=Path(tempfile.gettempdir()) / 'hbs-dotnet-smoke.log')
    parser.add_argument('--output', type=Path)
    parser.add_argument('--no-web-api', action='store_true', help='Verify background lifetime with the WebAPI disabled')
    parser.add_argument('--tls-pfx', type=Path, help='PFX for an isolated TLS startup check')
    parser.add_argument('--tls-cafile', type=Path, help='Trusted public certificate for localhost')
    parser.add_argument('--tls-password-env', default='HBS_TLS_TEST_PASSWORD')
    args = parser.parse_args()
    if bool(args.tls_pfx) != bool(args.tls_cafile):
        parser.error('--tls-pfx and --tls-cafile must be supplied together')
    publish = args.publish.resolve()
    dotnet = shutil.which(args.dotnet) or args.dotnet
    assert (publish / 'HBS.dll').is_file(), f'publish the netcoreapp3.1 server first: {publish}'
    args.log = args.log.resolve()
    ports = dict(zip(('game', 'api', 'ready', 'admin'), free_ports(4)))
    with tempfile.TemporaryDirectory(prefix='hbs-dotnet-smoke-') as temporary:
        run = Path(temporary)
        for entry in publish.iterdir():
            if entry.name in ('Saves', 'Logs', 'Config'):
                continue
            if entry.is_dir():
                shutil.copytree(entry, run / entry.name)
            else:
                shutil.copy2(entry, run / entry.name)
        shutil.copytree(publish / 'Config', run / 'Config')
        (run / 'Saves/pp').mkdir(parents=True)
        updates = {
            'ServerPort': str(ports['game']), 'APIPort': str(ports['api']), 'APIHost': '127.0.0.1',
            'ReadyNotifierPort': str(ports['ready']), 'AdminChatNotifierPort': str(ports['admin']),
            'UseWebAPI': str(not args.no_web_api).lower(), 'CacheServer': 'false', 'MaxOnlinePlayers': '10', 'Animation': 'false',
            'GameTlsEnabled': str(bool(args.tls_pfx)).lower(),
            'useCustomPatch': 'false', 'spectateMock': 'false', 'LogLevel': '1',
            'MongoConnectionString': 'mongodb://127.0.0.1:1/?serverSelectionTimeoutMS=100&connectTimeoutMS=100',
            'MongoDatabaseName': 'hdb_smoke_unused',
            'MysqlConnectionString': 'server=127.0.0.1;port=1;user id=smoke;password=;database=unused;connection timeout=1',
        }
        if args.tls_pfx:
            updates.update({
                'GameTlsCertificatePath': str(args.tls_pfx.resolve()),
                'GameTlsCertificatePasswordEnv': args.tls_password_env,
                'GameTlsCertificatePassword': '',
            })
        config = run / 'Config/server.properties'
        content = []
        for line in config.read_text().splitlines():
            key = line.split('=', 1)[0]
            if not line.startswith('#') and key in updates:
                content.append(key + '=' + updates.pop(key))
            else:
                content.append(line)
        content.extend(key + '=' + value for key, value in updates.items())
        config.write_text('\n'.join(content) + '\n')
        environment = dict(os.environ)
        environment['DOTNET_CLI_HOME'] = str(run / '.dotnet-home')
        with args.log.open('w') as log:
            process = subprocess.Popen([dotnet, 'HBS.dll'], cwd=run, env=environment,
                                       stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT)
            idle_admin = None
            try:
                deadline = time.monotonic() + 35
                while True:
                    if process.poll() is not None:
                        raise AssertionError(f'server exited {process.returncode}; see {args.log}')
                    try:
                        with socket.create_connection(('127.0.0.1', ports['game']), timeout=.2):
                            break
                    except OSError:
                        if time.monotonic() > deadline:
                            raise AssertionError(f'game listener did not start; see {args.log}')
                        time.sleep(.1)

                with socket.create_connection(('127.0.0.1', ports['game']), timeout=3) as client:
                    if args.tls_pfx:
                        context = ssl.create_default_context(cafile=str(args.tls_cafile.resolve()))
                        client = context.wrap_socket(client, server_hostname='localhost')
                        assert client.version() == 'TLSv1.2', client.version()
                    fingerprint = b'dotnet-smoke'
                    payload = struct.pack('>5i', 1, 5, 30, 0, 125) + struct.pack('>i', len(fingerprint)) + fingerprint + struct.pack('>2i', 2, 2)
                    client.sendall(struct.pack('>H', 10100) + len(payload).to_bytes(3, 'big') + b'\0\0' + payload)
                    header = read_exact(client, 7)
                    assert int.from_bytes(header[:2], 'big') == 20100, header.hex()
                    response = read_exact(client, int.from_bytes(header[2:5], 'big'))
                    assert len(response) == 28 and response[:4] == struct.pack('>i', 24)
                    client.close()

                if not args.no_web_api:
                    api = f"http://127.0.0.1:{ports['api']}"
                    # The WebAPI starts on a separate thread and initializes its
                    # optional SQL repository before opening its listener.
                    while True:
                        try:
                            with socket.create_connection(('127.0.0.1', ports['api']), timeout=.2):
                                break
                        except OSError:
                            if process.poll() is not None or time.monotonic() > deadline:
                                raise AssertionError(f'WebAPI listener did not start; see {args.log}')
                            time.sleep(.1)
                    # Valid routes that do not read/write a SQL backend.
                    with urlopen(api + '/api/players', timeout=3) as response:
                        assert response.status == 200
                        players = json.loads(response.read())
                        assert players == [], players
                    request = Request(api + '/api/login', data=b'{"username":"!","password":"123456"}', headers={'Content-Type': 'application/json'})
                    try:
                        urlopen(request, timeout=3)
                    except HTTPError as error:
                        assert error.code == 400 and json.loads(error.read())['error'] == 'invalid_username'
                    else:
                        raise AssertionError('auth validation did not reject malformed input')
                for kind in ('ready', 'admin'):
                    with socket.create_connection(('127.0.0.1', ports[kind]), timeout=3):
                        pass
                # Keep a partial line pending: shutdown must interrupt the
                # notifier's blocking reader on .NET Core 3.1/Linux.
                idle_admin = socket.create_connection(('127.0.0.1', ports['admin']), timeout=3)
                idle_admin.sendall(b'smoke-probe')
                time.sleep(1)
                assert process.poll() is None, 'server crashed after serving requests'
                assert not list((run / 'Saves/pp').glob('*.json')), 'smoke check created a player account'
                result = {'startup': True, 'handshake_10100_20100': True, 'players_api': not args.no_web_api,
                          'auth_input_validation': not args.no_web_api, 'notifier_listeners': True,
                          'temporary_state_only': True, 'tls': bool(args.tls_pfx),
                          'ports': ports, 'log': str(args.log)}
            finally:
                process.terminate()
                try:
                    process.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait(timeout=5)
                finally:
                    if idle_admin:
                        idle_admin.close()
            assert process.returncode == 0, f'unclean shutdown: {process.returncode}; see {args.log}'
            result['clean_shutdown'] = True
            result['idle_notifier_shutdown'] = True
            if args.output:
                args.output.write_text(json.dumps(result, indent=2) + '\n')
            print(json.dumps(result, indent=2))
            print('PASS .NET HBS.dll startup, game handshake, notifier listeners and clean shutdown'
                  + ('; WebAPI disabled' if args.no_web_api else '; WebAPI verified'))


if __name__ == '__main__':
    main()
