using System;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files.CSV_Logic;
using UCS.Logic.Manager;

namespace UCS.Helpers;

public class ValueProvider
{
	public double EvalParam_A = 0.0;

	public double EvalParam_B = 0.0;

	public double EvalParam_C = 0.0;

	public double EvalParam_D = 0.0;

	public double EvalParam_E = 0.0;

	public double EvalParam_F = 0.0;

	public double EvalParam_G = 0.0;

	public double EvalParam_H = 0.0;

	public double EvalParam_I = 0.0;

	public double EvalParam_J = 0.0;

	public double EvalParam_K = 0.0;

	public double EvalParam_L = 0.0;

	public double EvalParam_M = 0.0;

	public double EvalParam_N = 0.0;

	public double EvalParam_O = 0.0;

	public double EvalParam_P = 0.0;

	public double EvalParam_Q = 0.0;

	public double EvalParam_S = 0.0;

	public double EvalParam_T = 0.0;

	public double EvalParam_U = 0.0;

	public double EvalParam_V = 0.0;

	public double EvalParam_W = 0.0;

	public double EvalParam_X = 0.0;

	public double EvalParam_Y = 0.0;

	public double EvalParam_Z = 0.0;

	public Random Randomizer;

	public ValueProvider(Random randomizer)
	{
		Randomizer = randomizer;
	}

	public double GetValue(JToken token)
	{
		ValueProvider valueProvider = new ValueProvider(Randomizer);
		if (token == null)
		{
			return 0.0;
		}
		if (token.Type == JTokenType.Integer)
		{
			return (double)token;
		}
		if (token.Type == JTokenType.Float)
		{
			return (double)token;
		}
		if (token.Type == JTokenType.Boolean)
		{
			if (!(bool)token)
			{
				return 0.0;
			}
			return 1.0;
		}
		if (token.Type == JTokenType.String)
		{
			string expression = (string)token;
			return HBEval.evalWithArguments(expression, EvalParam_A, EvalParam_B, EvalParam_C, EvalParam_D, EvalParam_E, EvalParam_F, EvalParam_G, EvalParam_H, EvalParam_I, EvalParam_J, EvalParam_K, EvalParam_L, EvalParam_M, EvalParam_N, EvalParam_O, EvalParam_P, EvalParam_Q, Randomizer.NextDouble(), EvalParam_S, EvalParam_T, EvalParam_U, EvalParam_V, EvalParam_W, EvalParam_X, EvalParam_Y, EvalParam_Z);
		}
		if (token.Type == JTokenType.Object)
		{
			JObject jObject = (JObject)token;
			double num;
			switch (jObject.Value<string>("type"))
			{
			case "constant":
				num = valueProvider.GetValue(jObject["value"]);
				break;
			case "power":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				double value2 = valueProvider.GetValue(jObject["y"]);
				num = Math.Pow(value, value2);
				break;
			}
			case "ln":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				num = Math.Log(value);
				break;
			}
			case "log":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				double value2 = valueProvider.GetValue(jObject["y"]);
				num = Math.Log(value, value2);
				break;
			}
			case "min":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				double value2 = valueProvider.GetValue(jObject["y"]);
				num = Math.Min(value, value2);
				break;
			}
			case "max":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				double value2 = valueProvider.GetValue(jObject["y"]);
				num = Math.Max(value, value2);
				break;
			}
			case "not":
			case "!":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				num = ((value == 0.0) ? 1.0 : 0.0);
				break;
			}
			case "==":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				double value2 = valueProvider.GetValue(jObject["y"]);
				num = ((value == value2) ? 1.0 : 0.0);
				break;
			}
			case "!=":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				double value2 = valueProvider.GetValue(jObject["y"]);
				num = ((value != value2) ? 1.0 : 0.0);
				break;
			}
			case ">":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				double value2 = valueProvider.GetValue(jObject["y"]);
				num = ((value > value2) ? 1.0 : 0.0);
				break;
			}
			case "<":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				double value2 = valueProvider.GetValue(jObject["y"]);
				num = ((value < value2) ? 1.0 : 0.0);
				break;
			}
			case ">=":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				double value2 = valueProvider.GetValue(jObject["y"]);
				num = ((value >= value2) ? 1.0 : 0.0);
				break;
			}
			case "<=":
			{
				double value = valueProvider.GetValue(jObject["x"]);
				double value2 = valueProvider.GetValue(jObject["y"]);
				num = ((value <= value2) ? 1.0 : 0.0);
				break;
			}
			case "uniform":
			{
				double value3 = valueProvider.GetValue(jObject["min"]);
				double value4 = valueProvider.GetValue(jObject["max"]);
				num = value3 + (value4 - value3) * Randomizer.NextDouble();
				break;
			}
			case "binomial":
			{
				int n = (int)Math.Round(valueProvider.GetValue(jObject["n"]));
				double p = Math.Round(valueProvider.GetValue(jObject["p"]));
				num = HBMath.getRandomBinomial(n, p, Randomizer);
				break;
			}
			case "eval":
			{
				string expression2 = jObject.Value<string>("expression");
				num = HBEval.evalWithArguments(expression2, (jObject.Property("a") == null) ? EvalParam_A : ((double)jObject["a"]), (jObject.Property("b") == null) ? EvalParam_B : ((double)jObject["b"]), (jObject.Property("c") == null) ? EvalParam_C : ((double)jObject["c"]), (jObject.Property("d") == null) ? EvalParam_D : ((double)jObject["d"]), (jObject.Property("e") == null) ? EvalParam_E : ((double)jObject["e"]), (jObject.Property("f") == null) ? EvalParam_F : ((double)jObject["f"]), (jObject.Property("g") == null) ? EvalParam_G : ((double)jObject["g"]), (jObject.Property("h") == null) ? EvalParam_H : ((double)jObject["h"]), (jObject.Property("i") == null) ? EvalParam_I : ((double)jObject["i"]), (jObject.Property("j") == null) ? EvalParam_J : ((double)jObject["j"]), (jObject.Property("k") == null) ? EvalParam_K : ((double)jObject["k"]), (jObject.Property("l") == null) ? EvalParam_L : ((double)jObject["l"]), (jObject.Property("m") == null) ? EvalParam_M : ((double)jObject["m"]), (jObject.Property("n") == null) ? EvalParam_N : ((double)jObject["n"]), (jObject.Property("o") == null) ? EvalParam_O : ((double)jObject["o"]), (jObject.Property("p") == null) ? EvalParam_P : ((double)jObject["p"]), (jObject.Property("q") == null) ? EvalParam_Q : ((double)jObject["q"]), Randomizer.NextDouble(), (jObject.Property("s") == null) ? EvalParam_S : ((double)jObject["s"]), (jObject.Property("t") == null) ? EvalParam_T : ((double)jObject["t"]), (jObject.Property("u") == null) ? EvalParam_U : ((double)jObject["u"]), (jObject.Property("v") == null) ? EvalParam_V : ((double)jObject["v"]), (jObject.Property("w") == null) ? EvalParam_W : ((double)jObject["w"]), (jObject.Property("x") == null) ? EvalParam_X : ((double)jObject["x"]), (jObject.Property("y") == null) ? EvalParam_Y : ((double)jObject["y"]), (jObject.Property("z") == null) ? EvalParam_Z : ((double)jObject["z"]));
				break;
			}
			case "pool":
			{
				JToken jToken = jObject["pool"];
				if (jToken != null && jToken.Type == JTokenType.Object)
				{
					JObject dic = jObject.Value<JObject>("pool");
					num = 0.0;
					try
					{
						num = Convert.ToDouble(HBMath.weightRandom(dic, Randomizer));
					}
					catch (FormatException)
					{
						Logger.WriteWarning("在 数值提供器pool模式下出现 FormatException 异常！请检查数值提供器JSON中的pool内的键名是否可解析为数值的字符串。");
					}
				}
				else
				{
					num = 0.0;
				}
				break;
			}
			case "level_count":
			{
				int num2 = (int)valueProvider.GetValue(jObject["data"]);
				num = CSVManager.Tables.GetWithGlobalID(num2).LevelCount;
				break;
			}
			case "default_defense_value":
			{
				int num2 = (int)valueProvider.GetValue(jObject["data"]);
				int num3 = (int)valueProvider.GetValue(jObject["lvl"]);
				num = ((num2 / 1000000 != 1) ? ((num2 / 1000000 != 12) ? 0.0 : ((double)((Traps)CSVManager.Tables.GetWithGlobalID(num2)).DefenseValue[num3])) : ((double)((Buildings)CSVManager.Tables.GetWithGlobalID(num2)).DefenseValue[num3]));
				break;
			}
			default:
				num = 0.0;
				break;
			}
			double num4 = 1.0;
			if (jObject.Property("scale") != null)
			{
				num4 = valueProvider.GetValue(jObject["scale"]);
			}
			if (jObject.Property("debug") != null && jObject.Value<bool>("debug"))
			{
				Logger.WriteDebug("--ValueProvider Debug Start--");
				Logger.WriteDebug($"result:   {num}");
				Logger.WriteDebug($"scale:    {num4}");
				Logger.WriteDebug($"output:   {num * num4}");
				Logger.WriteDebug("--ValueProvider Debug End  --");
			}
			return num * num4;
		}
		return 0.0;
	}
}
