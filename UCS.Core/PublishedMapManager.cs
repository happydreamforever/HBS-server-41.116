using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UCS.Files;
using UCS.Files.CSV_Logic;
using UCS.Helpers;

namespace UCS.Core;

/// <summary>
/// A validated, immutable view of one map-editor assignment.
///
/// The browser never supplies any of these values to NpcDataMessage. The
/// administrator-only publisher writes the registry and immutable artifact;
/// this manager verifies both before exposing them to the game protocol.
/// </summary>
internal sealed class PublishedMapAssignment
{
	internal string SlotId { get; init; }

	internal long SlotRevision { get; init; }

	internal int RegionRowIndex { get; init; }

	internal int NodeIndex { get; init; }

	internal int LevelId { get; init; }

	internal string LandId { get; init; }

	internal string ClientBaseLevelFile { get; init; }

	internal int NpcGlobalId { get; init; }

	internal string BuildId { get; init; }

	internal string ArtifactHash { get; init; }

	internal string LevelFile { get; init; }

	internal string LevelJson { get; init; }
}

/// <summary>
/// Loads the administrator-owned map-editor registry and resolves its active
/// tile assignments. Invalid updates never partially activate: the complete
/// candidate registry is checked and then swapped in under one lock.
/// </summary>
internal static class PublishedMapManager
{
	private const int SupportedFormatVersion = 1;

	private const int MaximumRegistryBytes = 8 * 1024 * 1024;

	// LogicByteArray::readString in the 1017 client rejects strings above
	// 900,000 bytes. Rejecting here keeps an administrator error from becoming
	// a client disconnect later in NpcDataMessage decoding.
	private const int MaximumArtifactBytes = 900000;

	private const int MaximumAssignmentCount = 10000;

	private const long RegistryPollIntervalMilliseconds = 1000;

	private const string DefaultRegistryFile = "map-editor/published-maps.json";

	private const string RegistryFileSetting = "MapEditorPublishedMapsFile";

	private static readonly Regex SlotIdPattern = new Regex(
		"^[a-z0-9][a-z0-9-]{0,63}$",
		RegexOptions.CultureInvariant | RegexOptions.Compiled);

	private static readonly Regex BuildIdPattern = new Regex(
		"^[a-f0-9]{64}$",
		RegexOptions.CultureInvariant | RegexOptions.Compiled);

	private static readonly Regex ArtifactHashPattern = new Regex(
		"^sha256:[a-f0-9]{64}$",
		RegexOptions.CultureInvariant | RegexOptions.Compiled);

	private static readonly IReadOnlyDictionary<string, string> LandLayouts =
		new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["factory"] = "layout/factory.level",
			["harbor"] = "layout/harbor.level",
			["enemybase"] = "layout/enemybase.level",
			["med_a"] = "layout/med_a.level",
			["small_a"] = "layout/small_a.level",
			["small_b"] = "layout/small_b.level",
			["mainland_a"] = "layout/mainland_a.level",
			["mainland_b"] = "layout/mainland_b.level",
			["octobase"] = "layout/octobase.level",
			["warship"] = "layout/warship.level",
			["turtlebase"] = "layout/turtlebase.level",
			["playerbase"] = "layout/playerbase.level"
		};

	private static readonly object Sync = new object();

	private static Dictionary<int, PublishedMapAssignment> _assignments = new Dictionary<int, PublishedMapAssignment>();

	private static string _gamefilesRoot;

	private static string _registryPath;

	private static string _acceptedRegistryHash;

	private static string _rejectedRegistryHash;

	private static long _acceptedRevision = -1;

	private static long _nextRegistryPollTick;

	private static bool _initialized;

	private static bool _configurationValid;

	internal static void Initialize()
	{
		lock (Sync)
		{
			if (_initialized)
			{
				return;
			}

			_initialized = true;
			_gamefilesRoot = Path.GetFullPath("Gamefiles");
			string configuredFile = DefaultRegistryFile;
			if (ConfigurationManager.AppSettings != null &&
				ConfigurationManager.AppSettings.TryGetValue(RegistryFileSetting, out string configuredValue) &&
				!string.IsNullOrWhiteSpace(configuredValue))
			{
				configuredFile = configuredValue.Trim();
			}

			if (!TryResolveRelativePath(_gamefilesRoot, configuredFile, out _registryPath, out string pathError))
			{
				_configurationValid = false;
				Logger.WriteError($"[PublishedMap] Registry disabled: {RegistryFileSetting} is invalid: {pathError}");
				return;
			}

			if (!string.Equals(Path.GetExtension(_registryPath), ".json", StringComparison.OrdinalIgnoreCase))
			{
				_configurationValid = false;
				Logger.WriteError($"[PublishedMap] Registry disabled: {RegistryFileSetting} must name a .json file beneath Gamefiles.");
				return;
			}

			_configurationValid = true;
			ReloadIfChangedLocked(initialLoad: true);
		}
	}

	/// <summary>
	/// Returns the validated active assignment for a normal NPC tile, or null
	/// when that tile is unassigned. The caller then preserves legacy behavior.
	/// </summary>
	internal static PublishedMapAssignment Resolve(int levelId)
	{
		if (!_initialized)
		{
			Initialize();
		}

		lock (Sync)
		{
			if (!_configurationValid)
			{
				return null;
			}

			long now = Environment.TickCount64;
			if (now >= _nextRegistryPollTick)
			{
				_nextRegistryPollTick = now + RegistryPollIntervalMilliseconds;
				ReloadIfChangedLocked(initialLoad: false);
			}
			return _assignments.TryGetValue(levelId, out PublishedMapAssignment assignment)
				? assignment
				: null;
		}
	}

	private static void ReloadIfChangedLocked(bool initialLoad)
	{
		if (!File.Exists(_registryPath))
		{
			if (initialLoad)
			{
				Logger.WriteWarning($"[PublishedMap] No registry at {_registryPath}; all NPC tiles use legacy HBS data.");
			}
			else if (_acceptedRegistryHash != null && _rejectedRegistryHash != "missing")
			{
				// A publisher must deactivate maps by writing a valid empty registry.
				// Retaining the last known-good snapshot also avoids a transient gap
				// during an atomic replace from changing scout/attack content.
				_rejectedRegistryHash = "missing";
				Logger.WriteError("[PublishedMap] Registry disappeared; retaining the last known-good assignments.");
			}
			return;
		}

		byte[] registryBytes;
		try
		{
			FileInfo registryInfo = new FileInfo(_registryPath);
			registryInfo.Refresh();
			long registryLength = registryInfo.Length;
			if (registryLength > MaximumRegistryBytes)
			{
				RejectCandidate("oversize", $"registry exceeds {MaximumRegistryBytes} bytes");
				return;
			}
			if (!HasNoSymbolicLinks(_gamefilesRoot, _registryPath, out string linkError))
			{
				RejectCandidate("symlink", linkError);
				return;
			}
			registryBytes = File.ReadAllBytes(_registryPath);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			RejectCandidate("read-error:" + ex.GetType().Name, "cannot read registry: " + ex.Message);
			return;
		}

		string registryHash = Sha256(registryBytes);
		if (string.Equals(registryHash, _acceptedRegistryHash, StringComparison.Ordinal))
		{
			return;
		}

		try
		{
			JObject registry = ParseUtf8Object(registryBytes, "registry");
			int formatVersion = RequiredInt(registry, "formatVersion", "registry");
			if (formatVersion != SupportedFormatVersion)
			{
				throw new InvalidDataException($"registry.formatVersion must be {SupportedFormatVersion}");
			}

			long revision = RequiredLong(registry, "revision", "registry");
			if (revision < 0)
			{
				throw new InvalidDataException("registry.revision cannot be negative");
			}
			if (_acceptedRegistryHash != null && revision <= _acceptedRevision)
			{
				throw new InvalidDataException(
					$"registry.revision {revision} must be greater than active revision {_acceptedRevision}");
			}

			JArray rawAssignments = RequiredArray(registry, "assignments", "registry");
			if (rawAssignments.Count > MaximumAssignmentCount)
			{
				throw new InvalidDataException($"registry.assignments exceeds {MaximumAssignmentCount} entries");
			}
			if (revision == 0)
			{
				if (registry["updatedAtUtc"]?.Type != JTokenType.Null || rawAssignments.Count != 0)
				{
					throw new InvalidDataException("revision-zero registry must have null updatedAtUtc and no assignments");
				}
			}
			else
			{
				RequiredTimestamp(registry, "updatedAtUtc", "registry");
			}

			Dictionary<int, PublishedMapAssignment> candidate = new Dictionary<int, PublishedMapAssignment>();
			HashSet<string> candidateSlots = new HashSet<string>(StringComparer.Ordinal);
			for (int index = 0; index < rawAssignments.Count; index++)
			{
				if (rawAssignments[index] is not JObject rawAssignment)
				{
					throw new InvalidDataException($"registry.assignments[{index}] must be an object");
				}
				PublishedMapAssignment assignment = ValidateAssignment(rawAssignment, index);
				if (!candidate.TryAdd(assignment.LevelId, assignment))
				{
					throw new InvalidDataException($"duplicate active assignment for levelId {assignment.LevelId}");
				}
				if (!candidateSlots.Add(assignment.SlotId))
				{
					throw new InvalidDataException($"duplicate active assignment for slotId '{assignment.SlotId}'");
				}
			}

			_assignments = candidate;
			_acceptedRevision = revision;
			_acceptedRegistryHash = registryHash;
			_rejectedRegistryHash = null;
			Logger.Write($"[PublishedMap] Activated registry revision {revision} with {candidate.Count} assignment(s).");
		}
		catch (Exception ex) when (ex is JsonException || ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException)
		{
			// Retry the same registry bytes on a later poll. A referenced immutable
			// artifact may have been temporarily unavailable while files were being
			// distributed. RejectCandidate suppresses duplicate log spam without
			// turning the rejected hash into a permanent negative cache.
			RejectCandidate(registryHash, ex.Message);
		}
	}

	private static PublishedMapAssignment ValidateAssignment(JObject value, int index)
	{
		string context = $"registry.assignments[{index}]";
		string slotId = RequiredString(value, "slotId", context);
		if (!SlotIdPattern.IsMatch(slotId))
		{
			throw new InvalidDataException($"{context}.slotId is not canonical lowercase kebab-case");
		}

		long slotRevision = RequiredLong(value, "slotRevision", context);
		if (slotRevision < 1)
		{
			throw new InvalidDataException($"{context}.slotRevision must be positive");
		}

		int regionRowIndex = RequiredInt(value, "regionRowIndex", context);
		int nodeIndex = RequiredInt(value, "nodeIndex", context);
		int levelId = RequiredInt(value, "levelId", context);
		if (regionRowIndex < 0 || regionRowIndex > (int.MaxValue >> 8) ||
			nodeIndex < 0 || nodeIndex > byte.MaxValue || levelId <= 0)
		{
			throw new InvalidDataException($"{context} contains an invalid region, node, or levelId");
		}
		int expectedLevelId = checked((regionRowIndex << 8) | nodeIndex);
		if (levelId != expectedLevelId)
		{
			throw new InvalidDataException(
				$"{context}.levelId {levelId} does not equal ({regionRowIndex} << 8) | {nodeIndex} ({expectedLevelId})");
		}

		string landId = RequiredString(value, "landId", context);
		if (!LandLayouts.TryGetValue(landId, out string expectedLayout))
		{
			throw new InvalidDataException($"{context}.landId '{landId}' is not client-known");
		}
		string clientBaseLevelFile = NormalizeGameRelativePath(
			RequiredString(value, "clientBaseLevelFile", context),
			$"{context}.clientBaseLevelFile");
		if (!string.Equals(clientBaseLevelFile, expectedLayout, StringComparison.Ordinal))
		{
			throw new InvalidDataException(
				$"{context}.clientBaseLevelFile '{clientBaseLevelFile}' does not match land '{landId}' ({expectedLayout})");
		}

		int npcGlobalId = RequiredInt(value, "npcGlobalId", context);
		Npcs npc = GetClientKnownNpc(npcGlobalId, context);
		string npcLayout = NormalizeGameRelativePath(npc.BaseLevelFile, $"NPC {npcGlobalId} BaseLevelFile");
		if (!string.Equals(npcLayout, expectedLayout, StringComparison.Ordinal))
		{
			throw new InvalidDataException(
				$"{context}.npcGlobalId {npcGlobalId} uses '{npcLayout}', expected '{expectedLayout}'");
		}

		ValidateRegionLayout(regionRowIndex, nodeIndex, expectedLayout, context);

		string buildId = RequiredString(value, "buildId", context);
		if (!BuildIdPattern.IsMatch(buildId))
		{
			throw new InvalidDataException($"{context}.buildId must be 64 lowercase hexadecimal characters");
		}
		string artifactHash = RequiredString(value, "artifactHash", context);
		if (!ArtifactHashPattern.IsMatch(artifactHash))
		{
			throw new InvalidDataException($"{context}.artifactHash must be canonical sha256:<64 lowercase hex>");
		}

		string levelFile = NormalizeGameRelativePath(RequiredString(value, "levelFile", context), $"{context}.levelFile");
		string expectedLevelFile = $"level/editor/{slotId}/{buildId}.json";
		if (!string.Equals(levelFile, expectedLevelFile, StringComparison.Ordinal))
		{
			throw new InvalidDataException(
				$"{context}.levelFile must be the publisher-owned path '{expectedLevelFile}'");
		}

		if (!TryResolveRelativePath(_gamefilesRoot, levelFile, out string fullLevelPath, out string pathError))
		{
			throw new InvalidDataException($"{context}.levelFile is invalid: {pathError}");
		}
		if (!File.Exists(fullLevelPath))
		{
			throw new InvalidDataException($"{context}.levelFile does not exist: {levelFile}");
		}
		if (!HasNoSymbolicLinks(_gamefilesRoot, fullLevelPath, out string linkError))
		{
			throw new InvalidDataException($"{context}.levelFile is invalid: {linkError}");
		}

		FileInfo artifactInfo = new FileInfo(fullLevelPath);
		if (artifactInfo.Length > MaximumArtifactBytes)
		{
			throw new InvalidDataException(
				$"{context}.levelFile exceeds the 1017 client's {MaximumArtifactBytes}-byte string limit");
		}
		byte[] artifactBytes = File.ReadAllBytes(fullLevelPath);
		string actualArtifactHash = "sha256:" + Sha256(artifactBytes);
		if (!string.Equals(actualArtifactHash, artifactHash, StringComparison.Ordinal))
		{
			throw new InvalidDataException(
				$"{context}.artifactHash mismatch for {levelFile}: expected {artifactHash}, found {actualArtifactHash}");
		}
		JObject level = ParseUtf8Object(artifactBytes, $"artifact {levelFile}");
		RequireLevelArray(level, "buildings", context);
		RequireLevelArray(level, "traps", context);
		RequireLevelArray(level, "obstacles", context);
		RequireLevelArray(level, "decos", context);
		string levelJson = level.ToString(Formatting.None);
		int encodedLevelJsonBytes = Encoding.UTF8.GetByteCount(levelJson);
		if (encodedLevelJsonBytes > MaximumArtifactBytes)
		{
			throw new InvalidDataException(
				$"{context}.levelFile minifies to {encodedLevelJsonBytes} bytes, above the 1017 client's {MaximumArtifactBytes}-byte string limit");
		}

		RequiredTimestamp(value, "activatedAtUtc", context);

		return new PublishedMapAssignment
		{
			SlotId = slotId,
			SlotRevision = slotRevision,
			RegionRowIndex = regionRowIndex,
			NodeIndex = nodeIndex,
			LevelId = levelId,
			LandId = landId,
			ClientBaseLevelFile = clientBaseLevelFile,
			NpcGlobalId = npcGlobalId,
			BuildId = buildId,
			ArtifactHash = artifactHash,
			LevelFile = levelFile,
			LevelJson = levelJson
		};
	}

	private static Npcs GetClientKnownNpc(int npcGlobalId, string context)
	{
		const int NpcClassId = 17;
		const int NpcGlobalIdBase = NpcClassId * 1000000;
		int index = npcGlobalId - NpcGlobalIdBase;
		DataTable npcTable = CSVManager.Tables?.Get(NpcClassId);
		if (npcTable == null || index < 0 || index >= npcTable.Datas.Count || npcTable.Datas[index] is not Npcs npc)
		{
			throw new InvalidDataException($"{context}.npcGlobalId {npcGlobalId} is not present in the loaded client NPC table");
		}
		if (npc.GetGlobalID() != npcGlobalId || string.IsNullOrWhiteSpace(npc.Name))
		{
			throw new InvalidDataException($"{context}.npcGlobalId {npcGlobalId} does not identify a client-known NPC row");
		}
		return npc;
	}

	private static void ValidateRegionLayout(int regionRowIndex, int nodeIndex, string expectedLayout, string context)
	{
		DataTable regionTable = CSVManager.Tables?.Get(38);
		if (regionTable == null || regionRowIndex >= regionTable.Datas.Count ||
			regionTable.Datas[regionRowIndex] is not Regions region)
		{
			throw new InvalidDataException($"{context}.regionRowIndex {regionRowIndex} is not present in regions.csv");
		}
		if (region.Nodes == null || nodeIndex >= region.Nodes.Length ||
			region.RequiredBaseLevelFile == null || nodeIndex >= region.RequiredBaseLevelFile.Length)
		{
			throw new InvalidDataException($"{context}.nodeIndex {nodeIndex} is not present in region row {regionRowIndex}");
		}
		if (!string.Equals(region.Nodes[nodeIndex], "npc_base", StringComparison.Ordinal))
		{
			throw new InvalidDataException(
				$"{context} targets region node type '{region.Nodes[nodeIndex]}', expected 'npc_base'");
		}
		string regionLayout = NormalizeGameRelativePath(
			region.RequiredBaseLevelFile[nodeIndex],
			$"region {regionRowIndex} node {nodeIndex} RequiredBaseLevelFile");
		if (!string.Equals(regionLayout, expectedLayout, StringComparison.Ordinal))
		{
			throw new InvalidDataException(
				$"{context} targets region layout '{regionLayout}', expected '{expectedLayout}'");
		}
	}

	private static JObject ParseUtf8Object(byte[] bytes, string context)
	{
		string json;
		try
		{
			json = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
			if (json.Length > 0 && json[0] == '\uFEFF')
			{
				json = json.Substring(1);
			}
		}
		catch (DecoderFallbackException ex)
		{
			throw new InvalidDataException($"{context} is not valid UTF-8", ex);
		}

		using StringReader stringReader = new StringReader(json);
		// Registry timestamps are part of a strict JSON contract. Keep them as
		// string tokens here; Json.NET's default DateTime coercion would otherwise
		// make RequiredTimestamp reject every valid publisher-produced timestamp.
		using JsonTextReader jsonReader = new JsonTextReader(stringReader)
		{
			MaxDepth = 64,
			DateParseHandling = DateParseHandling.None
		};
		try
		{
			JToken token = JToken.Load(jsonReader, new JsonLoadSettings
			{
				DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
			});
			if (jsonReader.Read())
			{
				throw new InvalidDataException($"{context} contains trailing JSON content");
			}
			if (token is not JObject result)
			{
				throw new InvalidDataException($"{context} must contain one JSON object");
			}
			return result;
		}
		catch (JsonReaderException ex)
		{
			throw new InvalidDataException($"{context} is invalid JSON: {ex.Message}", ex);
		}
	}

	private static string RequiredString(JObject value, string property, string context)
	{
		JToken token = value[property];
		if (token == null || token.Type != JTokenType.String || string.IsNullOrWhiteSpace(token.Value<string>()))
		{
			throw new InvalidDataException($"{context}.{property} must be a non-empty string");
		}
		return token.Value<string>();
	}

	private static int RequiredInt(JObject value, string property, string context)
	{
		JToken token = value[property];
		if (token == null || token.Type != JTokenType.Integer)
		{
			throw new InvalidDataException($"{context}.{property} must be an integer");
		}
		try
		{
			return token.Value<int>();
		}
		catch (Exception ex) when (ex is OverflowException || ex is FormatException)
		{
			throw new InvalidDataException($"{context}.{property} is outside the Int32 range", ex);
		}
	}

	private static long RequiredLong(JObject value, string property, string context)
	{
		JToken token = value[property];
		if (token == null || token.Type != JTokenType.Integer)
		{
			throw new InvalidDataException($"{context}.{property} must be an integer");
		}
		try
		{
			return token.Value<long>();
		}
		catch (Exception ex) when (ex is OverflowException || ex is FormatException)
		{
			throw new InvalidDataException($"{context}.{property} is outside the Int64 range", ex);
		}
	}

	private static JArray RequiredArray(JObject value, string property, string context)
	{
		if (value[property] is not JArray result)
		{
			throw new InvalidDataException($"{context}.{property} must be an array");
		}
		return result;
	}

	private static void RequiredTimestamp(JObject value, string property, string context)
	{
		string raw = RequiredString(value, property, context);
		if (!DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _))
		{
			throw new InvalidDataException($"{context}.{property} must be an ISO-8601 timestamp");
		}
	}

	private static void RequireLevelArray(JObject level, string property, string context)
	{
		if (level[property] is not JArray)
		{
			throw new InvalidDataException($"{context} artifact must contain a '{property}' array");
		}
	}

	private static string NormalizeGameRelativePath(string value, string context)
	{
		if (string.IsNullOrWhiteSpace(value) || Path.IsPathRooted(value) || value.IndexOf(':') >= 0 || value.IndexOf('\0') >= 0)
		{
			throw new InvalidDataException($"{context} must be a relative game-file path");
		}
		string normalized = value.Replace('\\', '/');
		if (normalized.StartsWith("/", StringComparison.Ordinal) ||
			normalized.Split('/').Length == 0)
		{
			throw new InvalidDataException($"{context} must be a relative game-file path");
		}
		foreach (string segment in normalized.Split('/'))
		{
			if (segment.Length == 0 || segment == "." || segment == "..")
			{
				throw new InvalidDataException($"{context} contains an empty or traversal segment");
			}
		}
		return normalized;
	}

	private static bool TryResolveRelativePath(string root, string relativePath, out string fullPath, out string error)
	{
		fullPath = null;
		error = null;
		try
		{
			string normalized = NormalizeGameRelativePath(relativePath, "path");
			string candidate = Path.GetFullPath(Path.Combine(
				root,
				normalized.Replace('/', Path.DirectorySeparatorChar)));
			StringComparison comparison = OperatingSystem.IsWindows()
				? StringComparison.OrdinalIgnoreCase
				: StringComparison.Ordinal;
			string rootWithSeparator = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
			if (!candidate.StartsWith(rootWithSeparator, comparison))
			{
				error = "path escapes the configured Gamefiles directory";
				return false;
			}
			fullPath = candidate;
			return true;
		}
		catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException || ex is InvalidDataException)
		{
			error = ex.Message;
			return false;
		}
	}

	private static bool HasNoSymbolicLinks(string root, string fullPath, out string error)
	{
		error = null;
		string relative = Path.GetRelativePath(root, fullPath);
		string current = root;
		foreach (string segment in relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
		{
			current = Path.Combine(current, segment);
			FileSystemInfo info = Directory.Exists(current)
				? new DirectoryInfo(current)
				: new FileInfo(current);
			try
			{
				if (info.LinkTarget != null || (info.Attributes & FileAttributes.ReparsePoint) != 0)
				{
					error = $"symbolic links are not allowed beneath Gamefiles: {Path.GetRelativePath(root, current)}";
					return false;
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				error = "cannot inspect path component: " + ex.Message;
				return false;
			}
		}
		return true;
	}

	private static string Sha256(byte[] bytes)
	{
		return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
	}

	private static void RejectCandidate(string rejectionKey, string reason)
	{
		if (!string.Equals(_rejectedRegistryHash, rejectionKey, StringComparison.Ordinal))
		{
			_rejectedRegistryHash = rejectionKey;
			Logger.WriteError($"[PublishedMap] Rejected registry update; retaining revision {_acceptedRevision}: {reason}");
		}
	}
}
