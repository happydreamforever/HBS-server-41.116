using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.List;

namespace UCS.Logic.Manager;

public class TestValueManager
{
	public static void ExceptionTracer(Exception e)
	{
		Logger.WriteDebug("ExceptionTracer发现了异常！");
		Logger.WriteDebug("【异常类型】 " + e.ToString());
		Logger.WriteDebug("【异常来源】 " + e.Message);
		Logger.WriteDebug("【错误源】 " + e.Source);
		Logger.WriteDebug("【堆栈信息】 " + e.StackTrace);
		Logger.WriteDebug("异常报告完毕！");
	}

	public static List<byte> ReadJToken(JToken jToken)
	{
		List<byte> list = new List<byte>();
		foreach (JToken item in (IEnumerable<JToken>)jToken)
		{
			if (item.Type == JTokenType.Integer)
			{
				list.AddInt(item.Value<int>());
			}
			else if (item.Type == JTokenType.Boolean)
			{
				list.AddBool(item.Value<bool>());
			}
			else if (item.Type == JTokenType.Object)
			{
				list.AddString(Regex.Replace(item.Value<JObject>().ToString(), "\\s", ""));
			}
			else
			{
				if (item.Type != JTokenType.String)
				{
					continue;
				}
				string text = item.Value<string>();
				if (text.StartsWith("BYTE:", StringComparison.OrdinalIgnoreCase))
				{
					string s = text.Substring(5);
					if (byte.TryParse(s, out var result))
					{
						list.AddByte(result);
					}
					else
					{
						list.AddByte(0);
					}
				}
				else if (!text.StartsWith("#", StringComparison.OrdinalIgnoreCase))
				{
					list.AddString(text);
				}
			}
		}
		return list;
	}
}
