using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace UCS.Core.Network;

internal sealed class GameTlsOptions : IDisposable
{
	internal bool Enabled { get; private set; }
	internal X509Certificate2 Certificate { get; private set; }
	internal TimeSpan HandshakeTimeout { get; private set; }
	internal int MaximumPacketBytes { get; private set; }

	internal static GameTlsOptions Load(IDictionary<string, string> settings)
	{
		string Read(string key, string fallback) => settings.TryGetValue(key, out string value) ? value.Trim() : fallback;
		if (!bool.TryParse(Read("GameTlsEnabled", "false"), out bool enabled))
			throw new InvalidOperationException("GameTlsEnabled must be true or false.");
		var options = new GameTlsOptions { Enabled = enabled };
		if (!enabled)
			return options;

		if (!int.TryParse(Read("GameTlsHandshakeTimeoutSeconds", "10"), out int seconds) || seconds < 1 || seconds > 300)
			throw new InvalidOperationException("GameTlsHandshakeTimeoutSeconds must be between 1 and 300.");
		options.HandshakeTimeout = TimeSpan.FromSeconds(seconds);
		if (!int.TryParse(Read("GameTlsMaxPacketBytes", "1048576"), out int maximumPacketBytes) || maximumPacketBytes < 1 || maximumPacketBytes > 0xFFFFFF)
			throw new InvalidOperationException("GameTlsMaxPacketBytes must be between 1 and 16777215.");
		options.MaximumPacketBytes = maximumPacketBytes;
		string path = Read("GameTlsCertificatePath", "");
		if (string.IsNullOrWhiteSpace(path))
			throw new InvalidOperationException("GameTlsCertificatePath is required when GameTlsEnabled=true (PFX/PKCS#12 with a private key).");
		path = Path.GetFullPath(path);
		if (!File.Exists(path))
			throw new FileNotFoundException("TLS certificate file was not found: " + path, path);

		string passwordVariable = Read("GameTlsCertificatePasswordEnv", "HBS_TLS_CERT_PASSWORD");
		string password = string.IsNullOrWhiteSpace(passwordVariable) ? null : Environment.GetEnvironmentVariable(passwordVariable);
		if (password == null)
			password = settings.TryGetValue("GameTlsCertificatePassword", out string configuredPassword) ? configuredPassword : "";
		try
		{
			options.Certificate = new X509Certificate2(path, password, X509KeyStorageFlags.EphemeralKeySet);
			if (!options.Certificate.HasPrivateKey)
				throw new InvalidOperationException("TLS certificate must include its private key; supply a PFX/PKCS#12 file.");
			DateTime now = DateTime.UtcNow;
			if (now < options.Certificate.NotBefore.ToUniversalTime() || now >= options.Certificate.NotAfter.ToUniversalTime())
				throw new InvalidOperationException("TLS certificate is expired or not yet valid.");
			return options;
		}
		catch (CryptographicException ex)
		{
			options.Dispose();
			throw new InvalidOperationException("Cannot load TLS certificate. Check the PFX format, password, file permissions, and runtime compatibility.", ex);
		}
		catch
		{
			options.Dispose();
			throw;
		}
	}

	public void Dispose() => Certificate?.Dispose();
}
