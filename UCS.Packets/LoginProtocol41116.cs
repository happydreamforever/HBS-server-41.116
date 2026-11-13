using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Packets;

// Native evidence: libg SHA256 9d67d3d853f36027f284dd8fa15d023743e554045b9ef7c1b1f3cb972058617d.
// Login encode body 0x4ab404..0x4ab524 (including its byte-array tail call);
// LoginOk encode 0x14d9c0;
// LoginFailed decode 0x2304cc. Addresses are ELF virtual addresses, without load bias.
internal static class LoginProtocol41116
{
    internal sealed class Login
    {
        internal long AccountId;
        internal string Token, Fingerprint, Udid, OpenUdid, Model, Language, AdvertisingId, OsVersion;
        internal int Major, Content, Build, Locale, Seed, KeyVersion;
        internal bool Android, Tracking, Flag;
        internal byte[] ExtraData;
        internal readonly string[] DeviceFields = new string[4];
        internal readonly string[] AccountFields = new string[2];
    }

    private static void Require(Reader reader, int length)
    {
        if (length < 0 || length > reader.BaseStream.Length - reader.BaseStream.Position)
            throw new InvalidDataException("Truncated 41.116 login payload.");
    }

    private static int Int(Reader reader)
    {
        Require(reader, 4);
        return reader.ReadInt32();
    }

    private static string String(Reader reader)
    {
        int length = Int(reader);
        if (length == -1) return null;
        if (length < 0 || length > 900000)
            throw new InvalidDataException("Invalid 41.116 login string length.");
        Require(reader, length);
        return Encoding.UTF8.GetString(reader.ReadBytes(length));
    }

    internal static Login Decode(Reader reader)
    {
        Require(reader, 8);
        var login = new Login { AccountId = reader.ReadInt64() };
        login.Token = String(reader);
        login.Major = Int(reader);
        login.Content = Int(reader);
        login.Build = Int(reader);
        login.Fingerprint = String(reader);
        login.Udid = String(reader);
        login.OpenUdid = String(reader);
        login.Model = String(reader);
        login.Locale = Int(reader);
        login.Language = String(reader);
        login.AdvertisingId = String(reader);
        login.OsVersion = String(reader);
        Require(reader, 1);
        byte flags = reader.ReadByte();
        if ((flags & ~3) != 0) throw new InvalidDataException("Invalid packed login flags.");
        login.Android = (flags & 1) != 0;
        login.Tracking = (flags & 2) != 0;
        for (int i = 0; i < 4; i++) login.DeviceFields[i] = String(reader);
        Require(reader, 1);
        login.Flag = reader.ReadBoolean();
        login.Seed = Int(reader);
        for (int i = 0; i < 2; i++) login.AccountFields[i] = String(reader);
        login.KeyVersion = Int(reader);
        int extraLength = Int(reader);
        if (extraLength == -1) login.ExtraData = null;
        else
        {
            Require(reader, extraLength);
            login.ExtraData = reader.ReadBytes(extraLength);
        }
        if (!reader.EndOfStream) throw new InvalidDataException("Unexpected 41.116 login suffix.");
        return login;
    }

    internal static List<byte> Success(long accountId, string token, int major, int build, int content)
    {
        var data = new List<byte>();
        data.AddLong(accountId);
        data.AddLong(accountId);
        data.AddString(token);
        data.AddString(null);
        data.AddString(null);
        data.AddInt(major);
        data.AddInt(build);
        data.AddInt(content);
        data.AddString("prod");
        data.AddString(null);
        data.AddString(null);
        data.AddString(null);
        data.AddString(null);
        // Nullable compressible string and remote configuration: two packed bits.
        data.AddByte(0);
        data.AddString(null);
        data.AddInt(0);
        data.AddString(null);
        data.AddString(null);
        data.AddInt(-1); // CDN URL list
        data.AddInt(-1); // event URL list
        data.AddInt(-1); // nullable byte array
        data.AddByte(2); // two packed flags: false, true (inverted native field 0xa5)
        data.AddVInt(0);
        data.AddString(null);
        data.AddString(null);
        data.AddInt(0);
        return data;
    }

    internal static List<byte> Failure(int error, string fingerprint, string contentUrl,
        string updateUrl, string reason, int remaining)
    {
        var data = new List<byte>();
        data.AddInt(error);
        data.AddString(fingerprint);
        data.AddString(null);
        data.AddString(contentUrl);
        data.AddString(updateUrl);
        data.AddString(reason);
        data.AddInt(remaining);
        data.AddByte(0); // contact-support flag, optional account-id-present flag
        data.AddInt(-1);
        data.AddInt(-1);
        return data;
    }
}
