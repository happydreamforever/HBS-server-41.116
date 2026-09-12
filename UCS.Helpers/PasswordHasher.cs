using System;
using System.Security.Cryptography;

namespace UCS.Helpers;

internal static class PasswordHasher
{
    private const int SaltBytes = 16;
    private const int HashBytes = 32;
    private const int Iterations = 100_000;

	public static string Hash(string password)
	{
	    byte[] salt = new byte[SaltBytes];
	    using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
	    {
	        rng.GetBytes(salt);
	    }
	    byte[] hash = Pbkdf2(password, salt);
	    return $"PBKDF2-SHA256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
	}

    public static bool Verify(string password, string stored)
    {
        if (string.IsNullOrEmpty(stored)) return false;
        string[] parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != "PBKDF2-SHA256") return false;
        if (!int.TryParse(parts[1], out int iters) || iters < 1000) return false;

        byte[] salt, expected;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

	    byte[] actual = Pbkdf2(password, salt, iters, expected.Length);
	    return FixedTimeEquals(actual, expected);
	}

    private static byte[] Pbkdf2(string password, byte[] salt, int iterations = Iterations, int outBytes = HashBytes)
    {
        using var kdf = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256);
        return kdf.GetBytes(outBytes);
    }

	public static string GenerateToken(int chars = 20)
	{
	    // Mirrors the legacy device-account convention but uses crypto RNG and
	    // the full A-Z range (the legacy Random.Next(65, 90) is exclusive of Z).
	    const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
	    byte[] buf = new byte[chars];
	    using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
	    {
	        rng.GetBytes(buf);
	    }
	    char[] outc = new char[chars];
	    for (int i = 0; i < chars; i++) outc[i] = alphabet[buf[i] % alphabet.Length];
	    return new string(outc);
	}

	private static bool FixedTimeEquals(byte[] left, byte[] right)
	{
	    if (left == null || right == null || left.Length != right.Length) return false;

	    int diff = 0;
	    for (int i = 0; i < left.Length; i++)
	    {
	        diff |= left[i] ^ right[i];
	    }
	    return diff == 0;
	}
}
