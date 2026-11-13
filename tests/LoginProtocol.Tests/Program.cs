using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using UCS.Core.Crypto;
using UCS.Helpers;
using UCS.Helpers.Binary;
using UCS.Helpers.List;
using UCS.Logic.Enums;
using UCS.Packets;
using UCS.Packets.Messages.Client;
using UCS.Packets.Messages.Server;
using UCS.Utilities.Blake2B;
using UCS.Utilities.Sodium;
using UCS.Utilities.TweetNaCl;

internal static class Program
{
    private static int checks;
    private static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        checks++;
    }
    private static void Reject(Action action, string name)
    {
        try { action(); }
        catch (InvalidDataException) { checks++; return; }
        catch (CryptographicException) { checks++; return; }
        catch (EndOfStreamException) { checks++; return; }
        throw new Exception("Accepted " + name);
    }
    private static byte[] Hash(params byte[][] parts)
    {
        var hash = new Blake2BHasher();
        foreach (byte[] part in parts) hash.Update(part);
        return hash.Finish();
    }
    private static Device Device()
    {
        var device = new Device(new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp));
        var hello = new HandshakeSuccess(device, null);
        hello.Encode();
        Check(hello.Data.Count == 28 && hello.Data.Skip(4).SequenceEqual(device.Keys.Challenge), "server hello challenge");
        return device;
    }
    private static byte[] LoginFixture()
    {
        var data = new List<byte>();
        data.AddLong(12345);
        data.AddString("test-token");
        data.AddInt(41); data.AddInt(0); data.AddInt(116);
        foreach (string value in new[] { "fixture-fingerprint", "udid", "open-udid", "Android ARM" }) data.AddString(value);
        data.AddInt(1400000);
        foreach (string value in new[] { "en", null, "9" }) data.AddString(value);
        data.AddByte(3);
        foreach (string value in new[] { "device-1", "", "device-3", "device-4" }) data.AddString(value);
        data.AddByte(1); data.AddInt(1234567);
        data.AddString(""); data.AddString("account-field"); data.AddInt(1);
        data.AddInt(-1); // nullable byte-array tail, emitted through the native tail call
        return data.ToArray();
    }
    private static Authentication Open(Device device, byte[] envelope)
    {
        var login = new Authentication(device, new Reader(envelope)) { Length = envelope.Length };
        login.Decrypt(); login.Decode();
        return login;
    }
    private static int Main(string[] args)
    {
        try
        {
            ConfigurationManager.AppSettings = new Dictionary<string, string> { ["LogLevel"] = "0" };
            byte[] fixture = LoginFixture();
            var decoded = LoginProtocol41116.Decode(new Reader(fixture));
            Check(decoded.Major == 41 && decoded.Build == 116 && decoded.AccountId == 12345, "login prefix");
            Check(decoded.Locale == 1400000 && decoded.Android && decoded.Tracking && decoded.Flag, "locale and packed flags");
            Check(decoded.AdvertisingId == null && decoded.DeviceFields[1] == "" && decoded.AccountFields[1] == "account-field", "nullable/empty strings");
            var extra = fixture.Take(fixture.Length - 4).ToList();
            extra.AddInt(3); extra.AddRange(new byte[] {1, 2, 3});
            Check(LoginProtocol41116.Decode(new Reader(extra.ToArray())).ExtraData.SequenceEqual(new byte[] {1, 2, 3}), "non-null byte-array tail");
            for (int i = 0; i < fixture.Length; i++)
            {
                int length = i;
                Reject(() => LoginProtocol41116.Decode(new Reader(fixture.Take(length).ToArray())), "truncated login " + i);
            }
            Reject(() => LoginProtocol41116.Decode(new Reader(fixture.Concat(new byte[] {0}).ToArray())), "surplus login bytes");
            byte[] clientPrivate = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
            byte[] clientPublic = new byte[32];
            curve25519xsalsa20poly1305.crypto_box_getpublickey(clientPublic, clientPrivate);
            byte[] derivedServer = new byte[32];
            curve25519xsalsa20poly1305.crypto_box_getpublickey(derivedServer, Key.PrivateKey);
            Check(derivedServer.SequenceEqual(Key.PublicKey), "server key pair");
            byte[] nonce = Enumerable.Range(50, 24).Select(i => (byte)i).ToArray();
            var clientBox = new PublicBox(clientPrivate, Key.PublicKey);
            byte[] Seal(Device device, bool wrongChallenge = false)
            {
                byte[] challenge = (byte[])device.Keys.Challenge.Clone();
                if (wrongChallenge) challenge[0] ^= 1;
                return clientPublic.Concat(clientBox.Encrypt(challenge.Concat(nonce).Concat(fixture).ToArray(),
                    Hash(clientPublic, Key.PublicKey))).ToArray();
            }
            var device = Device();
            var other = Device();
            Check(!device.Keys.Challenge.SequenceEqual(other.Keys.Challenge), "per-connection challenges");
            Reject(() => Open(other, Seal(device)), "challenge replay on another connection");
            Reject(() => Open(Device(), Seal(device, true)), "wrong challenge");
            for (int i = 0; i < 16; i++)
            {
                var target = Device();
                byte[] bad = Seal(target); bad[32 + i] ^= 1;
                Reject(() => Open(target, bad), "tampered MAC byte " + i);
                Check(!target.Keys.LoginValidated, "tampered login never validates");
                target.Socket.Dispose();
            }
            byte[] envelope = Seal(device);
            Authentication login = Open(device, envelope);
            Check(login.UserID == 12345 && device.Keys.LoginValidated, "authenticated login decoded");
            Reject(() => Open(device, envelope), "duplicate login");
            byte[] success = LoginProtocol41116.Success(12345, "test-token", 41, 116, 0).ToArray();
            var reply = new Message(device) { Data = success.ToList() };
            reply.EncryptLoginReply();
            byte[] opened = clientBox.Decrypt(reply.Data.ToArray(), Hash(nonce, clientPublic, Key.PublicKey));
            Check(opened.Take(24).SequenceEqual(device.Keys.RNonce), "server nonce in login reply");
            Check(opened.Skip(24).Take(32).SequenceEqual(device.Keys.SessionKey), "session key in login reply");
            Check(opened.Skip(56).SequenceEqual(success), "login success payload envelope");
            Check(!device.Keys.SessionKey.SequenceEqual(clientPublic), "independent session key");
            device.Keys.Established = true; device.PlayerState = State.LOGGED;
            byte[] pingNonce = (byte[])nonce.Clone(); pingNonce.Increment();
            byte[] ping = new SecretBox(device.Keys.SessionKey).Encrypt(Array.Empty<byte>(), pingNonce).Skip(16).ToArray();
            var inbound = new Message(device, new Reader(ping)) { Length = ping.Length };
            inbound.Decrypt();
            Check(inbound.Length == 0, "post-login secretbox nonce progression");
            Reject(() => new Message(device, new Reader(ping)) { Length = ping.Length }.Decrypt(), "replayed encrypted frame");
            if (args.Length == 1)
            {
                Directory.CreateDirectory(args[0]);
                File.WriteAllBytes(Path.Combine(args[0], "login41.bin"), fixture);
                var hello = new HandshakeSuccess(device, null); hello.Encode();
                File.WriteAllBytes(Path.Combine(args[0], "server-hello41.bin"), hello.Data.ToArray());
                File.WriteAllBytes(Path.Combine(args[0], "login-ok41.bin"), success);
                File.WriteAllBytes(Path.Combine(args[0], "login-failed41.bin"),
                    LoginProtocol41116.Failure(8, null, null, "https://example.com/update", "Version mismatch", 0).ToArray());
            }
            device.Socket.Dispose(); other.Socket.Dispose();
            Console.WriteLine("PASS: " + checks + " login/crypto checks");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
