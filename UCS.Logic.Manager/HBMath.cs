using System;
using Newtonsoft.Json.Linq;

namespace UCS.Logic.Manager;

public class HBMath
{
	public static string weightRandom(JObject dic, Random randomizer)
	{
		int num = 0;
		JObject jObject = new JObject();
		JArray jArray = new JArray { 0 };
		foreach (JProperty item in dic.Properties())
		{
			string name = item.Name;
			num += dic.Value<int>(name);
			jObject[name] = num;
			jArray.Add(num);
		}
		int num2 = randomizer.Next(0, jArray.Value<int>(jArray.Count - 1));
		int num3 = -1;
		for (int i = 0; i < jArray.Count - 1; i++)
		{
			if (num2 >= jArray.Value<int>(i) && num2 < jArray.Value<int>(i + 1))
			{
				num3 = jArray.Value<int>(i + 1);
				break;
			}
		}
		foreach (JProperty item2 in jObject.Properties())
		{
			string name2 = item2.Name;
			if (jObject.Value<int>(name2) == num3)
			{
				return name2;
			}
		}
		throw new HBMathException("在加权随机时随机出了寂寞。");
	}

	public static int getRandomBinomial(int n, double p, Random rand)
	{
		int num = 0;
		for (int i = 0; i < n; i++)
		{
			double num2 = rand.NextDouble();
			if (num2 < p)
			{
				num++;
			}
		}
		return num;
	}
}
