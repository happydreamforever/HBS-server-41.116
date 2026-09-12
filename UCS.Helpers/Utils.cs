using System;
using System.Collections.Concurrent;
using System.Linq;
using UCS.Core;

namespace UCS.Helpers;

internal static class Utils
{
	public static string Padding(string _String, int _Limit = 23)
	{
		if (_String.Length > _Limit)
		{
			_String = _String.Remove(_String.Length - (_String.Length - _Limit + 3), _String.Length - _Limit + 3) + "...";
		}
		else if (_String.Length < _Limit)
		{
			int num = _Limit - _String.Length;
			for (int i = 0; i < num; i++)
			{
				_String += " ";
			}
		}
		return _String;
	}

	public static byte[] CreateRandomByteArray()
	{
		byte[] array = new byte[Resources.Random.Next(20)];
		Resources.Random.NextBytes(array);
		return array;
	}

	public static void Increment(this byte[] nonce, int timesToIncrease = 2)
	{
		for (int i = 0; i < timesToIncrease; i++)
		{
			ushort num = 1;
			for (uint num2 = 0u; num2 < nonce.Length; num2++)
			{
				num += nonce[num2];
				nonce[num2] = (byte)num;
				num >>= 8;
			}
		}
	}

	public static int ParseConfigInt(string str)
	{
		return int.Parse(ConfigurationManager.AppSettings[str]);
	}

	public static bool ParseConfigBoolean(string str)
	{
		return bool.Parse(ConfigurationManager.AppSettings[str]);
	}

	public static string ParseConfigString(string str)
	{
		return ConfigurationManager.AppSettings[str];
	}

	public static string ParseConfigString(string str, string defaultValue)
	{
		if (ConfigurationManager.AppSettings != null && ConfigurationManager.AppSettings.ContainsKey(str))
		{
			return ConfigurationManager.AppSettings[str];
		}
		return defaultValue;
	}

	public static bool TryRemove<TKey, TValue>(this ConcurrentDictionary<TKey, TValue> self, TKey key)
	{
		TValue value;
		return self.TryRemove(key, out value);
	}

	public static byte[] ToBytes(this string hex)
	{
		return (from x in Enumerable.Range(0, hex.Length)
			where x % 2 == 0
			select Convert.ToByte(hex.Substring(x, 2), 16)).ToArray();
	}

	public static bool Contains(this string str, string substring, StringComparison comp)
	{
		if (substring == null)
		{
			throw new ArgumentNullException("substring", "substring cannot be null.");
		}
		if (!Enum.IsDefined(typeof(StringComparison), comp))
		{
			throw new ArgumentException("comp is not a member of StringComparison", "comp");
		}
		return str.IndexOf(substring, comp) >= 0;
	}
}
