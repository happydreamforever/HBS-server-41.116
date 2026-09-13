using System.Buffers.Binary;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files;
using UCS.Helpers;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.DataSlots;
using UCS.Logic.Enums;
using UCS.Logic.Manager;
using UCS.Packets;
using UCS.Packets.Messages.Server;
using Xunit;

namespace HBS.IntegrationTests;

public sealed class PublishedMapConsumerTests
{
    private const int LevelId = 1024;
    private const int PublishedNpcGlobalId = 17000005;
    private const string SlotId = "community-small-a";
    private const string BuildId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string PublishedLevelFile =
        "level/editor/community-small-a/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.json";
    private const string UpdatedBuildId =
        "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string UpdatedPublishedLevelFile =
        "level/editor/community-small-a/bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.json";

    [Fact]
    public void Published_map_flows_through_scout_and_attack_and_invalid_update_keeps_last_known_good()
    {
        string originalWorkingDirectory = Environment.CurrentDirectory;
        string testRoot = Path.Combine(
            Path.GetTempPath(),
            "hbs-published-map-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testRoot);

        try
        {
            StagedEnvironment staged = StageEnvironment(testRoot);
            Environment.CurrentDirectory = testRoot;

            // Logger reads this setting in its static initializer. Set it before
            // any HBS type can emit a log and keep the isolated test silent.
            ConfigurationManager.AppSettings = new Dictionary<string, string>
            {
                ["LogLevel"] = "0",
                ["MapEditorPublishedMapsFile"] = "map-editor-published-maps.json"
            };

            LoadRequiredCsvTables(testRoot);
            PublishedMapManager.Initialize();

            AssertClientAvatarListFraming(CreatePlayerLevel().Avatar);

            PublishedMapAssignment? assignment = PublishedMapManager.Resolve(LevelId);
            Assert.NotNull(assignment);
            Assert.Equal(SlotId, assignment.SlotId);
            Assert.Equal(1, assignment.SlotRevision);
            Assert.Equal(BuildId, assignment.BuildId);
            Assert.Equal(PublishedLevelFile, assignment.LevelFile);
            Assert.Equal(staged.PublishedLevelJson, assignment.LevelJson);
            Assert.Null(PublishedMapManager.Resolve(LevelId + 1));

            EncodedNpcData scout = EncodeNpcData(scoutMode: true);
            AssertPublishedPacket(scout, staged.PublishedLevelJson, scoutMode: true);
            Assert.Equal(State.LOGGED, scout.Device.PlayerState);
            Assert.Equal(LevelId, scout.Device.PendingBattleTargetId);
            Assert.True(scout.Device.PendingBattleIsNpc);

            EncodedNpcData attack = EncodeNpcData(scoutMode: false);
            AssertPublishedPacket(attack, staged.PublishedLevelJson, scoutMode: false);
            Assert.Equal(State.IN_BATTLE, attack.Device.PlayerState);
            Assert.Equal(LevelId, attack.Device.PendingBattleTargetId);
            Assert.True(attack.Device.PendingBattleIsNpc);

            // Explicit content sources are deliberately ineligible for the
            // published-map registry, even when their numeric tile ID matches.
            EncodedNpcData explicitOverride = EncodeNpcData(
                scoutMode: true,
                levelFileOverride: staged.LegacyLevelFile,
                npcGlobalIdOverride: 17000000);
            AssertPacket(
                explicitOverride.Payload,
                staged.LegacyLevelJson,
                expectedNpcGlobalId: 17000000,
                scoutMode: true);

            // A corrupt publisher update must not partially replace the active
            // assignment. Wait for the production poll interval, then prove
            // both Resolve and the real packet consumer retain revision 1.
            WriteRegistry(
                staged.RegistryPath,
                revision: 2,
                artifactHash: "sha256:" + new string('0', 64));
            Thread.Sleep(TimeSpan.FromMilliseconds(1100));

            PublishedMapAssignment? retained = PublishedMapManager.Resolve(LevelId);
            Assert.NotNull(retained);
            Assert.Equal(1, retained.SlotRevision);
            Assert.Equal(BuildId, retained.BuildId);
            Assert.Equal(staged.PublishedLevelJson, retained.LevelJson);

            EncodedNpcData afterRejectedUpdate = EncodeNpcData(scoutMode: true);
            AssertPublishedPacket(afterRejectedUpdate, staged.PublishedLevelJson, scoutMode: true);

            // A hot publish between Scout and Attack must not change the base
            // that this connection attacks. The snapshot is consumed once, so
            // a subsequent direct Attack sees the current registry revision.
            Device hotPublishDevice = CreateDevice();
            EncodedNpcData pinnedScout = EncodeNpcData(hotPublishDevice, scoutMode: true);
            AssertPublishedPacket(pinnedScout, staged.PublishedLevelJson, scoutMode: true);

            PublishedArtifact updatedArtifact = StagePublishedArtifact(
                testRoot,
                UpdatedBuildId,
                UpdatedPublishedLevelFile,
                x: 31,
                y: 29);
            WriteRegistry(
                staged.RegistryPath,
                revision: 3,
                updatedArtifact.ArtifactHash,
                UpdatedBuildId,
                UpdatedPublishedLevelFile);
            Thread.Sleep(TimeSpan.FromMilliseconds(1100));

            EncodedNpcData pinnedAttack = EncodeNpcData(hotPublishDevice, scoutMode: false);
            AssertPublishedPacket(pinnedAttack, staged.PublishedLevelJson, scoutMode: false);

            EncodedNpcData afterSnapshotConsumed = EncodeNpcData(hotPublishDevice, scoutMode: false);
            AssertPublishedPacket(afterSnapshotConsumed, updatedArtifact.LevelJson, scoutMode: false);
            Assert.Equal(3, PublishedMapManager.Resolve(LevelId)!.SlotRevision);

            // A pinned null is meaningful too. If Scout used legacy content,
            // publishing an assignment before Attack must not switch that
            // already-scouted battle to the newly published base.
            WriteEmptyRegistry(staged.RegistryPath, revision: 4);
            Thread.Sleep(TimeSpan.FromMilliseconds(1100));

            Device noAssignmentDevice = CreateDevice();
            EncodedNpcData legacyScout = EncodeNpcData(noAssignmentDevice, scoutMode: true);
            AssertPublishedPacket(legacyScout, staged.RegistryFallbackLevelJson, scoutMode: true);

            WriteRegistry(
                staged.RegistryPath,
                revision: 5,
                updatedArtifact.ArtifactHash,
                UpdatedBuildId,
                UpdatedPublishedLevelFile);
            Thread.Sleep(TimeSpan.FromMilliseconds(1100));

            EncodedNpcData legacyAttack = EncodeNpcData(noAssignmentDevice, scoutMode: false);
            AssertPublishedPacket(legacyAttack, staged.RegistryFallbackLevelJson, scoutMode: false);

            EncodedNpcData afterNullSnapshotConsumed = EncodeNpcData(noAssignmentDevice, scoutMode: false);
            AssertPublishedPacket(afterNullSnapshotConsumed, updatedArtifact.LevelJson, scoutMode: false);

            // Mismatches clear rather than retain a snapshot, and consumption
            // is one-shot even when the pinned resolution is null.
            PublishedMapAssignment currentAssignment = PublishedMapManager.Resolve(LevelId)!;
            Device snapshotSemanticsDevice = CreateDevice();
            snapshotSemanticsDevice.PinPublishedMapScoutResolution(LevelId, currentAssignment);
            Assert.False(snapshotSemanticsDevice.TryGetPublishedMapScoutResolution(
                LevelId + 1,
                out PublishedMapAssignment? mismatchedAssignment));
            Assert.Null(mismatchedAssignment);
            Assert.False(snapshotSemanticsDevice.TryGetPublishedMapScoutResolution(
                LevelId,
                out PublishedMapAssignment? clearedAssignment));
            Assert.Null(clearedAssignment);

            snapshotSemanticsDevice.PinPublishedMapScoutResolution(LevelId, assignment: null!);
            Assert.True(snapshotSemanticsDevice.TryGetPublishedMapScoutResolution(
                LevelId,
                out PublishedMapAssignment? pinnedNull));
            Assert.Null(pinnedNull);

            // Selection alone must preserve the snapshot in case Attack Encode
            // later throws. NpcDataMessage clears it only at successful completion.
            Assert.True(snapshotSemanticsDevice.TryGetPublishedMapScoutResolution(
                LevelId,
                out PublishedMapAssignment? retainedNull));
            Assert.Null(retainedNull);
            snapshotSemanticsDevice.ClearPublishedMapScoutResolution();
            Assert.False(snapshotSemanticsDevice.TryGetPublishedMapScoutResolution(
                LevelId,
                out PublishedMapAssignment? clearedNull));
            Assert.Null(clearedNull);

            Device ineligibleFlowDevice = CreateDevice();
            EncodeNpcData(ineligibleFlowDevice, scoutMode: true);
            EncodedNpcData ineligibleOverride = EncodeNpcData(
                ineligibleFlowDevice,
                scoutMode: true,
                levelFileOverride: staged.LegacyLevelFile,
                npcGlobalIdOverride: 17000000);
            AssertPacket(
                ineligibleOverride.Payload,
                staged.LegacyLevelJson,
                expectedNpcGlobalId: 17000000,
                scoutMode: true);
            Assert.False(ineligibleFlowDevice.TryGetPublishedMapScoutResolution(
                LevelId,
                out PublishedMapAssignment? clearedByIneligibleFlow));
            Assert.Null(clearedByIneligibleFlow);
        }
        finally
        {
            Environment.CurrentDirectory = originalWorkingDirectory;
            TryDeleteDirectory(testRoot);
        }
    }

    [StagedRuntimeFact]
    public void Staged_editor_build_flows_through_scout_and_attack()
    {
        string originalWorkingDirectory = Environment.CurrentDirectory;
        string stagedRuntimeRoot = Path.GetFullPath(
            Environment.GetEnvironmentVariable("HBS_STAGED_RUNTIME_ROOT") ??
            throw new InvalidOperationException("HBS_STAGED_RUNTIME_ROOT is required."));
        string stagedBuildId =
            Environment.GetEnvironmentVariable("HBS_STAGED_BUILD_ID") ??
            throw new InvalidOperationException("HBS_STAGED_BUILD_ID is required.");
        string registryFile =
            Environment.GetEnvironmentVariable("HBS_STAGED_REGISTRY_FILE") ??
            "map-editor/staging-published-maps.json";

        Assert.Matches("^[a-f0-9]{64}$", stagedBuildId);
        Assert.Equal("map-editor/staging-published-maps.json", registryFile);
        Assert.True(Directory.Exists(stagedRuntimeRoot));

        try
        {
            Environment.CurrentDirectory = stagedRuntimeRoot;
            ConfigurationManager.AppSettings = new Dictionary<string, string>
            {
                ["LogLevel"] = "0",
                ["MapEditorPublishedMapsFile"] = registryFile
            };

            LoadRequiredCsvTables(stagedRuntimeRoot);
            PublishedMapManager.Initialize();

            PublishedMapAssignment? assignment = PublishedMapManager.Resolve(LevelId);
            Assert.NotNull(assignment);
            Assert.Equal(SlotId, assignment.SlotId);
            Assert.Equal(1, assignment.SlotRevision);
            Assert.Equal(4, assignment.RegionRowIndex);
            Assert.Equal(0, assignment.NodeIndex);
            Assert.Equal(LevelId, assignment.LevelId);
            Assert.Equal("small_a", assignment.LandId);
            Assert.Equal("layout/small_a.level", assignment.ClientBaseLevelFile);
            Assert.Equal(PublishedNpcGlobalId, assignment.NpcGlobalId);
            Assert.Equal(stagedBuildId, assignment.BuildId);

            string expectedLevelFile = $"level/editor/{SlotId}/{stagedBuildId}.json";
            Assert.Equal(expectedLevelFile, assignment.LevelFile);
            string artifactPath = Path.Combine(
                stagedRuntimeRoot,
                "Gamefiles",
                expectedLevelFile.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(artifactPath), $"Missing staged artifact: {artifactPath}");

            byte[] artifactBytes = File.ReadAllBytes(artifactPath);
            Assert.Equal(
                "sha256:" + Convert.ToHexString(SHA256.HashData(artifactBytes)).ToLowerInvariant(),
                assignment.ArtifactHash);
            JObject level = JObject.Parse(Encoding.UTF8.GetString(artifactBytes));
            Assert.Equal(level.ToString(Formatting.None), assignment.LevelJson);
            Assert.Equal(0, (int?)level["blocking_mask"]);

            JArray buildings = Assert.IsType<JArray>(level["buildings"]);
            JObject headquarters = Assert.IsType<JObject>(Assert.Single(buildings));
            Assert.Equal(1000000, (int?)headquarters["data"]);
            Assert.Equal(0, (int?)headquarters["lvl"]);
            Assert.True((int?)headquarters["x"] >= 0);
            Assert.True((int?)headquarters["y"] >= 0);
            Assert.Empty(Assert.IsType<JArray>(level["traps"]));
            Assert.Empty(Assert.IsType<JArray>(level["obstacles"]));
            Assert.Empty(Assert.IsType<JArray>(level["decos"]));

            JObject testValues = JObject.Parse(
                File.ReadAllText(Path.Combine(stagedRuntimeRoot, "Config", "test_values.json")));
            byte[] diagnosticSuffix = TestValueManager
                .ReadJToken(testValues["NpcDataMessage_end"]!)
                .ToArray();

            string registryPath = Path.Combine(stagedRuntimeRoot, "Gamefiles", registryFile);
            JObject registry = JObject.Parse(File.ReadAllText(registryPath));
            Assert.Equal(1, (int?)registry["formatVersion"]);
            Assert.Equal(1, (long?)registry["revision"]);
            Assert.Single(Assert.IsType<JArray>(registry["assignments"]));
            JArray history = Assert.IsType<JArray>(registry["history"]);
            JObject publishHistory = Assert.IsType<JObject>(Assert.Single(history));
            Assert.Equal("publish", (string?)publishHistory["action"]);
            Assert.Equal(stagedBuildId, (string?)publishHistory["buildId"]);

            EncodedNpcData scout = EncodeNpcData(scoutMode: true);
            AssertPublishedPacket(
                scout,
                assignment.LevelJson,
                scoutMode: true,
                trailingByteCount: diagnosticSuffix.Length);
            Assert.True(scout.Payload.AsSpan(^diagnosticSuffix.Length).SequenceEqual(diagnosticSuffix));
            Assert.Equal(State.LOGGED, scout.Device.PlayerState);
            Assert.Equal(LevelId, scout.Device.PendingBattleTargetId);
            Assert.True(scout.Device.PendingBattleIsNpc);

            EncodedNpcData attack = EncodeNpcData(scoutMode: false);
            AssertPublishedPacket(
                attack,
                assignment.LevelJson,
                scoutMode: false,
                trailingByteCount: diagnosticSuffix.Length);
            Assert.True(attack.Payload.AsSpan(^diagnosticSuffix.Length).SequenceEqual(diagnosticSuffix));
            Assert.Equal(State.IN_BATTLE, attack.Device.PlayerState);
            Assert.Equal(LevelId, attack.Device.PendingBattleTargetId);
            Assert.True(attack.Device.PendingBattleIsNpc);
        }
        finally
        {
            Environment.CurrentDirectory = originalWorkingDirectory;
        }
    }

    private static StagedEnvironment StageEnvironment(string testRoot)
    {
        string fixtureDirectory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "csv");
        string stagedCsvDirectory = Path.Combine(testRoot, "Gamefiles", "csv");
        Directory.CreateDirectory(stagedCsvDirectory);
        CopyFixture(fixtureDirectory, stagedCsvDirectory, "experience_levels.csv");
        CopyFixture(fixtureDirectory, stagedCsvDirectory, "npcs.csv");
        CopyFixture(fixtureDirectory, stagedCsvDirectory, "regions.csv");

        string configDirectory = Path.Combine(testRoot, "Config");
        Directory.CreateDirectory(configDirectory);
        JObject testValues = new()
        {
            ["NpcDataMessage_end"] = new JArray(),
            ["ClientAvatar_end"] = new JArray()
        };
        WriteUtf8Json(Path.Combine(configDirectory, "test_values.json"), testValues);

        JObject publishedLevel = CreateLevel(x: 23, y: 17);
        string publishedLevelJson = publishedLevel.ToString(Formatting.None);
        byte[] publishedLevelBytes = Encoding.UTF8.GetBytes(publishedLevelJson);
        string publishedLevelPath = Path.Combine(
            testRoot,
            "Gamefiles",
            PublishedLevelFile.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(publishedLevelPath)!);
        File.WriteAllBytes(publishedLevelPath, publishedLevelBytes);

        string legacyLevelFile = "level/legacy-small-a.json";
        JObject legacyLevel = CreateLevel(x: 3, y: 5);
        string legacyLevelJson = legacyLevel.ToString(Formatting.None);
        string legacyLevelPath = Path.Combine(
            testRoot,
            "Gamefiles",
            legacyLevelFile.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(legacyLevelPath)!);
        File.WriteAllText(legacyLevelPath, legacyLevelJson, new UTF8Encoding(false));

        JObject registryFallbackLevel = CreateLevel(x: 7, y: 9);
        string registryFallbackLevelJson = registryFallbackLevel.ToString(Formatting.None);
        File.WriteAllText(
            Path.Combine(testRoot, "Gamefiles", "small_a.json"),
            registryFallbackLevelJson,
            new UTF8Encoding(false));

        string registryPath = Path.Combine(testRoot, "Gamefiles", "map-editor-published-maps.json");
        string artifactHash = "sha256:" + Convert.ToHexString(SHA256.HashData(publishedLevelBytes)).ToLowerInvariant();
        WriteRegistry(registryPath, revision: 1, artifactHash);

        return new StagedEnvironment(
            registryPath,
            publishedLevelJson,
            legacyLevelFile,
            legacyLevelJson,
            registryFallbackLevelJson);
    }

    private static JObject CreateLevel(int x, int y)
    {
        return new JObject
        {
            ["buildings"] = new JArray
            {
                new JObject
                {
                    ["data"] = 1000000,
                    ["lvl"] = 0,
                    ["x"] = x,
                    ["y"] = y
                }
            },
            ["traps"] = new JArray(),
            ["obstacles"] = new JArray(),
            ["decos"] = new JArray()
        };
    }

    private static PublishedArtifact StagePublishedArtifact(
        string testRoot,
        string buildId,
        string levelFile,
        int x,
        int y)
    {
        JObject level = CreateLevel(x, y);
        string levelJson = level.ToString(Formatting.None);
        byte[] levelBytes = Encoding.UTF8.GetBytes(levelJson);
        string artifactPath = Path.Combine(
            testRoot,
            "Gamefiles",
            levelFile.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(artifactPath)!);
        File.WriteAllBytes(artifactPath, levelBytes);
        string artifactHash =
            "sha256:" + Convert.ToHexString(SHA256.HashData(levelBytes)).ToLowerInvariant();
        Assert.Equal(buildId + ".json", Path.GetFileName(artifactPath));
        return new PublishedArtifact(levelJson, artifactHash);
    }

    private static void WriteRegistry(
        string registryPath,
        long revision,
        string artifactHash,
        string buildId = BuildId,
        string levelFile = PublishedLevelFile)
    {
        JObject assignment = new()
        {
            ["slotId"] = SlotId,
            ["slotRevision"] = revision,
            ["regionRowIndex"] = 4,
            ["nodeIndex"] = 0,
            ["levelId"] = LevelId,
            ["landId"] = "small_a",
            ["clientBaseLevelFile"] = "layout/small_a.level",
            ["npcGlobalId"] = PublishedNpcGlobalId,
            ["buildId"] = buildId,
            ["artifactHash"] = artifactHash,
            ["levelFile"] = levelFile,
            ["activatedAtUtc"] = "2026-09-04T12:00:00Z"
        };
        JObject registry = new()
        {
            ["formatVersion"] = 1,
            ["revision"] = revision,
            ["updatedAtUtc"] = "2026-09-04T12:00:00Z",
            ["assignments"] = new JArray(assignment),
            ["history"] = new JArray()
        };
        WriteUtf8Json(registryPath, registry);
    }

    private static void WriteEmptyRegistry(string registryPath, long revision)
    {
        JObject registry = new()
        {
            ["formatVersion"] = 1,
            ["revision"] = revision,
            ["updatedAtUtc"] = "2026-09-04T12:00:00Z",
            ["assignments"] = new JArray(),
            ["history"] = new JArray()
        };
        WriteUtf8Json(registryPath, registry);
    }

    private static void LoadRequiredCsvTables(string testRoot)
    {
        string csvRoot = Path.Combine(testRoot, "Gamefiles", "csv");
        CSVManager.Gamefiles.Clear();
        CSVManager.Gamefiles.Add(11, Path.Combine(csvRoot, "experience_levels.csv"));
        CSVManager.Gamefiles.Add(17, Path.Combine(csvRoot, "npcs.csv"));
        CSVManager.Gamefiles.Add(38, Path.Combine(csvRoot, "regions.csv"));

        Gamefiles tables = new();
        tables.Initialize(new Table(CSVManager.Gamefiles[11]), 11);
        tables.Initialize(new Table(CSVManager.Gamefiles[17]), 17);
        tables.Initialize(new Table(CSVManager.Gamefiles[38]), 38);
        CSVManager.Tables = tables;
    }

    private static EncodedNpcData EncodeNpcData(
        bool scoutMode,
        string levelFileOverride = "",
        int npcGlobalIdOverride = 0)
    {
        Device device = CreateDevice();
        EncodedNpcData encoded = EncodeNpcData(
            device,
            scoutMode,
            levelFileOverride,
            npcGlobalIdOverride);
        device.Socket.Dispose();
        return encoded;
    }

    private static EncodedNpcData EncodeNpcData(
        Device device,
        bool scoutMode,
        string levelFileOverride = "",
        int npcGlobalIdOverride = 0)
    {
        NpcDataMessage message = new(device)
        {
            LevelID = LevelId,
            ScoutMode = scoutMode,
            LevelFileOverride = levelFileOverride,
            NpcGlobalIdOverride = npcGlobalIdOverride
        };

        message.Encode();
        return new EncodedNpcData(device, message.Data.ToArray());
    }

    private static Device CreateDevice()
    {
        Socket socket = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        return new Device(socket)
        {
            Player = CreatePlayerLevel(),
            PlayerState = State.LOGGED
        };
    }

    private static Level CreatePlayerLevel()
    {
        HomeBaseManager homeBaseManager =
            (HomeBaseManager)RuntimeHelpers.GetUninitializedObject(typeof(HomeBaseManager));
        homeBaseManager.jsonObject = new JObject
        {
            ["buildings"] = new JArray
            {
                new JObject
                {
                    ["data"] = 1000000,
                    ["lvl"] = 0
                }
            },
            ["traps"] = new JArray(),
            ["obstacles"] = new JArray(),
            ["decos"] = new JArray()
        };

        Level level = new();
        level.homeBaseManager = homeBaseManager;
        homeBaseManager.Avatar = level.Avatar;

        ClientAvatar avatar = level.Avatar;
        avatar.homeBaseManager = homeBaseManager;
        avatar.UserID = 424242;
        avatar.AvatarName = "Published map integration test";
        avatar.AvatarLevel = 1;
        avatar.AvatarExp = 0;
        avatar.BoatsInfo = new List<DataSlot>();
        avatar.CharacterLevel = new List<DataSlot>();
        avatar.SpellLevel = new List<DataSlot>();
        avatar.HeroAbilityLevel = new List<DataSlot>();
        avatar.TrapLevel = new List<DataSlot>();
        avatar.BoatLevel = new List<DataSlot>();
        avatar.ArtifactBoosts = new List<DataSlot>();
        avatar.HeroSelectedAbilities = new List<DataSlot>();
        avatar.MissionCompleted = new List<DataSlot>();
        avatar.AchievementClaimed = new List<DataSlot>();
        avatar.AchievementProgresses = new List<DataSlot>();
        avatar.PlayerMap = PlayerMapState.LoadOrCreate(new JObject(), homeBaseManager);
        return level;
    }

    private static void AssertPublishedPacket(
        EncodedNpcData encoded,
        string expectedLevelJson,
        bool scoutMode,
        int trailingByteCount = 0)
    {
        AssertPacket(
            encoded.Payload,
            expectedLevelJson,
            PublishedNpcGlobalId,
            scoutMode,
            trailingByteCount);
    }

    private static void AssertPacket(
        byte[] payload,
        string expectedLevelJson,
        int expectedNpcGlobalId,
        bool scoutMode,
        int trailingByteCount = 0)
    {
        ReadOnlySpan<byte> bytes = payload;
        Assert.True(bytes.Length >= 21);
        Assert.Equal(0, BinaryPrimitives.ReadInt32BigEndian(bytes[..4]));

        int levelJsonLength = BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(4, 4));
        Assert.True(levelJsonLength >= 0);
        Assert.True(trailingByteCount >= 0);
        Assert.True(bytes.Length >= 8 + levelJsonLength + 13 + trailingByteCount);
        string actualLevelJson = Encoding.UTF8.GetString(bytes.Slice(8, levelJsonLength));
        Assert.Equal(expectedLevelJson, actualLevelJson);

        ReadOnlySpan<byte> packetTail = bytes.Slice(bytes.Length - trailingByteCount - 13, 13);
        Assert.Equal(expectedNpcGlobalId, BinaryPrimitives.ReadInt32BigEndian(packetTail[..4]));
        Assert.Equal(LevelId, BinaryPrimitives.ReadInt32BigEndian(packetTail.Slice(4, 4)));
        Assert.Equal(-1, BinaryPrimitives.ReadInt32BigEndian(packetTail.Slice(8, 4)));
        Assert.Equal(scoutMode ? (byte)1 : (byte)0, packetTail[12]);
    }

    private static void AssertClientAvatarListFraming(ClientAvatar avatar)
    {
        byte[] encoded = avatar.Encode;
        using Reader reader = new(encoded);

        reader.ReadInt64();
        reader.ReadInt64();
        Assert.False(reader.ReadBoolean());
        reader.ReadInt32();
        reader.ReadString();
        reader.ReadString();
        for (int i = 0; i < 7; i++)
        {
            reader.ReadInt32();
        }
        reader.ReadBoolean();
        reader.ReadInt32();
        reader.ReadInt32();

        int[] expectedCounts =
        {
            4, 23,
            0, 0, 0, 0, 0, 0, 5, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0,
            31
        };
        for (int listIndex = 0; listIndex < expectedCounts.Length; listIndex++)
        {
            int count = reader.ReadInt32();
            Assert.Equal(expectedCounts[listIndex], count);
            bool keyOnly = listIndex is 12 or 13;
            reader.ReadBytes(checked(count * (keyOnly ? sizeof(int) : 2 * sizeof(int))));
        }

        byte[] expectedMap = avatar.EnsurePlayerMapState().Encode(avatar);
        Assert.Equal(expectedMap, reader.ReadBytes(expectedMap.Length));
        Assert.True(reader.EndOfStream);
    }

    private static void CopyFixture(string fixtureDirectory, string destinationDirectory, string fileName)
    {
        string sourcePath = Path.Combine(fixtureDirectory, fileName);
        Assert.True(File.Exists(sourcePath), $"Missing copied test fixture: {sourcePath}");
        File.Copy(sourcePath, Path.Combine(destinationDirectory, fileName));
    }

    private static void WriteUtf8Json(string path, JObject value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, value.ToString(Formatting.None), new UTF8Encoding(false));
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
            // Test cleanup must not hide the protocol assertion that failed.
        }
        catch (UnauthorizedAccessException)
        {
            // Test cleanup must not hide the protocol assertion that failed.
        }
    }

    private sealed record StagedEnvironment(
        string RegistryPath,
        string PublishedLevelJson,
        string LegacyLevelFile,
        string LegacyLevelJson,
        string RegistryFallbackLevelJson);

    private sealed record PublishedArtifact(string LevelJson, string ArtifactHash);

    private sealed record EncodedNpcData(Device Device, byte[] Payload);

    private sealed class StagedRuntimeFactAttribute : FactAttribute
    {
        public StagedRuntimeFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(
                    Environment.GetEnvironmentVariable("HBS_STAGED_RUNTIME_ROOT")) ||
                string.IsNullOrWhiteSpace(
                    Environment.GetEnvironmentVariable("HBS_STAGED_BUILD_ID")))
            {
                Skip = "Requires a disposable editor-published HBS runtime.";
            }
        }
    }
}
