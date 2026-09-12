using System;
using System.Collections;
using System.Data;
using System.Text.RegularExpressions;

namespace UCS.Helpers;

public class HBEval
{
	public static double evalWithArguments(string expression, params double[] args)
	{
		for (byte b = 0; b < args.Length; b++)
		{
			expression = expression.Replace(((char)(97 + b)).ToString(), args[b].ToString());
		}
		try
		{
			return eval(expression);
		}
		catch (Exception)
		{
			return double.NaN;
		}
	}

	public static double eval(string expression)
	{
		Regex regex = new Regex("\\s");
		string expression2 = regex.Replace(expression, "");
		HBEval hBEval = new HBEval();
		try
		{
			return (double)hBEval.Eval_2(expression2);
		}
		catch (Exception)
		{
			return double.NaN;
		}
	}

	private string Precede(string p, string q)
	{
		if (p != null)
		{
			int length = p.Length;
			if (length == 1)
			{
				switch (p[0])
				{
				case '+':
				case '-':
					return ("*/(".IndexOf(q) != -1) ? "<" : ">";
				case '*':
				case '/':
					return (q == "(") ? "<" : ">";
				case '(':
					return (q == ")") ? "=" : "<";
				case ')':
					return (q == "(") ? "?" : ">";
				case '#':
					return (q == "#") ? "=" : "<";
				}
			}
		}
		return "?";
	}

	private double Operate(double a, char o, double b)
	{
		return o switch
		{
			'+' => a + b, 
			'-' => a - b, 
			'*' => a * b, 
			'/' => a / b, 
			_ => 0.0, 
		};
	}

	public object Eval_2(string Expression)
	{
		Stack stack = new Stack();
		Stack stack2 = new Stack();
		int num = 0;
		double num2 = 0.0;
		double num3 = 0.0;
		string text = "";
		MatchCollection matchCollection = Regex.Matches(Expression.Replace(" ", "") + "#", "(((?<=(^|\\())-)?\\d+(\\.\\d+)?|\\D)");
		stack2.Push('#');
		text = Convert.ToString(matchCollection[num++]);
		while (!(text == "#") || !(Convert.ToString(stack2.Peek()) == "#"))
		{
			if ("+-*/()#".IndexOf(text) != -1)
			{
				switch (Precede(stack2.Peek().ToString(), text))
				{
				case "<":
					stack2.Push(text);
					text = Convert.ToString(matchCollection[num++]);
					break;
				case "=":
					stack2.Pop();
					text = Convert.ToString(matchCollection[num++]);
					break;
				case ">":
				{
					char o = Convert.ToChar(stack2.Pop());
					num3 = Convert.ToDouble(stack.Pop());
					num2 = Convert.ToDouble(stack.Pop());
					stack.Push(Operate(num2, o, num3));
					break;
				}
				default:
					return "Error";
				}
			}
			else
			{
				stack.Push(text);
				text = Convert.ToString(matchCollection[num++]);
			}
		}
		return stack.Pop();
	}

	public static object Eval(string expression)
	{
		DataTable dataTable = new DataTable();
		DataColumn column = new DataColumn("col1", typeof(string), expression);
		dataTable.Columns.Add(column);
		dataTable.Rows.Add("");
		return dataTable.Rows[0][0];
	}
}
