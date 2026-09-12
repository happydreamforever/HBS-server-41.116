using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UCS.Core;

namespace UCS.WebAPI;

internal class Patch
{
	private static HttpListener Listener;

	private static int Port = 89;

	private static string URL = "http://*:" + Port + "/";

	public Patch()
	{
		new Thread((ThreadStart)delegate
		{
			try
			{
				if (!HttpListener.IsSupported)
				{
					Logger.Say("The current System doesn't support the WebAPI.");
					}
					else
					{
						Logger.Write("[PatchAPI] startup trace: creating HttpListener");
						Logger.Write("[PatchAPI] startup trace: URL=" + URL);
						Logger.Write("[PatchAPI] startup trace: Port=" + Port);
						Logger.Write("[PatchAPI] startup trace: OS=" + Environment.OSVersion);
						Logger.Write("[PatchAPI] startup trace: Runtime=" + Environment.Version);
						Logger.Write("[PatchAPI] startup trace: Is64BitProcess=" + Environment.Is64BitProcess);
						Logger.Write("[PatchAPI] startup trace: Is64BitOS=" + Environment.Is64BitOperatingSystem);
						Listener = new HttpListener();
						Logger.Write("[PatchAPI] startup trace: adding prefix " + URL);
						Listener.Prefixes.Add(URL);
						Logger.Write("[PatchAPI] startup trace: adding prefix " + URL + "api/");
						Listener.Prefixes.Add(URL + "api/");
						Logger.Write("[PatchAPI] startup trace: setting anonymous authentication");
						Listener.AuthenticationSchemes = AuthenticationSchemes.Anonymous;
						Logger.Write("[PatchAPI] startup trace: starting HttpListener");
						Listener.Start();
						Logger.Write("[PatchAPI] startup trace: HttpListener started successfully");
						Logger.Say("The Patch HttpListener has been started on '" + Port + "'");
					ThreadPool.QueueUserWorkItem(delegate
					{
						while (Listener.IsListening)
						{
							HttpListenerContext context = Listener.GetContext();
							ThreadPool.QueueUserWorkItem(delegate
							{
								try
								{
									string localPath = context.Request.Url.LocalPath;
									Logger.WriteDebug("context.Request.Url.LocalPath = " + localPath);
									Logger.WriteDebug("context.Request.Url.OriginalString = " + context.Request.Url.OriginalString);
									if (localPath == "/")
									{
										ServeFolderContent(context.Response, "./");
									}
									else
									{
										ServeFile(context, "." + localPath);
									}
								}
								catch (Exception ex2)
								{
									Console.WriteLine("处理请求时出现异常: " + ex2.Message);
								}
							});
						}
					});
				}
			}
				catch (Exception ex)
				{
					Logger.WriteError("[PatchAPI] startup failed: " + ex);
					Logger.Say("Please check if the Port '" + Port + "' is not in use.");
				}
		}).Start();
	}

	public static void Stop()
	{
		Listener.Stop();
	}

	public static void ServeFolderContent(HttpListenerResponse response, string folderPath)
	{
		try
		{
			string[] files = Directory.GetFiles(folderPath);
			string text = "<html><body><h2>文件夹内容：</h2><ul>";
			string[] array = files;
			foreach (string path in array)
			{
				string fileName = Path.GetFileName(path);
				text = text + "<li><a href=\"" + fileName + "\">" + fileName + "</a></li>";
			}
			text += "</ul></body></html>";
			byte[] bytes = Encoding.UTF8.GetBytes(text);
			response.ContentLength64 = bytes.Length;
			response.ContentType = "text/html; charset=utf-8";
			response.OutputStream.Write(bytes, 0, bytes.Length);
			response.OutputStream.Close();
		}
		catch (Exception ex)
		{
			Console.WriteLine("提供文件夹内容时出现异常: " + ex.Message);
		}
	}

	private static void ServeFile(HttpListenerContext context, string filePath)
	{
		try
		{
			byte[] array = File.ReadAllBytes(filePath);
			string fileName = Path.GetFileName(filePath);
			context.Response.AddHeader("Content-Disposition", "attachment; filename=" + fileName);
			context.Response.ContentLength64 = array.Length;
			context.Response.OutputStream.Write(array, 0, array.Length);
			context.Response.OutputStream.Close();
		}
		catch (Exception)
		{
			ServeFolderContent(context.Response, filePath);
		}
	}
}
