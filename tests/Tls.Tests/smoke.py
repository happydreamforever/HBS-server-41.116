"""Verify a running TLS game server without logging in or changing player data."""

import argparse
import concurrent.futures
import socket
import ssl
import struct


def frame(identifier, payload=b""):
    return struct.pack(">H", identifier) + len(payload).to_bytes(3, "big") + b"\0\0" + payload


def receive(connection, count):
    data = bytearray()
    while len(data) < count:
        chunk = connection.recv(count - len(data))
        if not chunk:
            raise EOFError("Server closed before completing a game packet")
        data.extend(chunk)
    return bytes(data)


def receive_frame(connection):
    header = receive(connection, 7)
    length = int.from_bytes(header[2:5], "big")
    if length > 1048576:
        raise ValueError("Unexpected response size")
    return int.from_bytes(header[:2], "big"), receive(connection, length)


def check_session(args, context):
    with socket.create_connection((args.host, args.port), timeout=5) as tcp:
        with context.wrap_socket(tcp, server_hostname=args.server_name) as connection:
            if connection.version() != "TLSv1.2":
                raise AssertionError("Expected TLS 1.2")
            payload = struct.pack(">8i", 1, 1, 30, 0, 125, 0, 2, 0)
            request = frame(10100, payload)
            # Split the game header and body across separate TLS writes.
            for chunk in (request[:3], request[3:9], request[9:]):
                connection.sendall(chunk)
            identifier, response = receive_frame(connection)
            if identifier != 20100 or len(response) != 28 or response[:4] != struct.pack(">i", 24):
                raise AssertionError("Invalid SessionRequest / HandshakeSuccess roundtrip")
            # Two game packets in one TLS write must both receive a response.
            connection.sendall(frame(10108) + frame(10108))
            for _ in range(2):
                if receive_frame(connection) != (20108, b""):
                    raise AssertionError("Invalid coalesced keepalive response")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", default=9339, type=int)
    parser.add_argument("--server-name", default="localhost")
    parser.add_argument("--cafile", required=True)
    args = parser.parse_args()
    context = ssl.create_default_context(cafile=args.cafile)
    check_session(args, context)
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        list(pool.map(lambda _: check_session(args, context), range(16)))
    print("PASS: 17 verified TLS 1.2 sessions; fragmented game handshake and coalesced keepalive roundtrips.")


if __name__ == "__main__":
    main()
