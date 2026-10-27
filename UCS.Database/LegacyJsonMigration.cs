using System;
using System.Collections.Generic;
using System.IO;
using MongoDB.Bson;
using MongoDB.Driver;
using Newtonsoft.Json.Linq;

namespace UCS.Database;

// Explicit one-way, read-only import. Normal server requests never call this
// class and never consult a legacy save file when MongoDB is missing a record.
internal static class LegacyJsonMigration
{
    public sealed class Report
    {
        public int Players;
        public int States;
        public int Skipped;
        public readonly List<string> Errors = new List<string>();
        public string ToJson() => new JObject
        {
            ["playersImported"] = Players, ["stateDocumentsImported"] = States,
            ["existingRecordsSkipped"] = Skipped, ["failed"] = Errors.Count,
            ["errors"] = new JArray(Errors)
        }.ToString();
    }

    public static Report Import(string rootDirectory)
    {
        GameStateStore.Initialize();
        string root = Path.GetFullPath(rootDirectory);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
        var report = new Report();
        string avatars = Path.Combine(root, "Saves", "pp");
        if (Directory.Exists(avatars))
        foreach (string path in Directory.EnumerateFiles(avatars, "*.json"))
        {
            try
            {
                if (!long.TryParse(Path.GetFileNameWithoutExtension(path), out long id) || id <= 0)
                { report.Skipped++; continue; }
                if (GameStateStore.Exists("Saves/pp/" + id + ".json"))
                { report.Skipped++; continue; }
                JObject avatar = JObject.Parse(File.ReadAllText(path));
                if (avatar["PlayerID"] == null) avatar["PlayerID"] = id;
                string homePath = Path.Combine(root, "Saves", "level", id + ".json");
                string defaultHome = Path.Combine(root, "Gamefiles", "level", "starting_home.json");
                string home = File.Exists(homePath) ? File.ReadAllText(homePath)
                    : File.Exists(defaultHome) ? File.ReadAllText(defaultHome)
                    : GameStateStore.ReadAssetOrState("Gamefiles/level/starting_home.json");
                GameStateStore.EnsurePlayer(id, avatar.ToString(), home);
                report.Players++;
            }
            catch (Exception error) { report.Errors.Add(path + ": " + error.Message); }
        }

        string saves = Path.Combine(root, "Saves");
        if (Directory.Exists(saves))
        foreach (string path in Directory.EnumerateFiles(saves, "*.json", SearchOption.AllDirectories))
        {
            string key = "Saves/" + path.Substring(saves.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Replace(Path.DirectorySeparatorChar, '/');
            string parent = Path.GetFileName(Path.GetDirectoryName(path));
            if ((parent.Equals("pp", StringComparison.OrdinalIgnoreCase) || parent.Equals("level", StringComparison.OrdinalIgnoreCase))
                && long.TryParse(Path.GetFileNameWithoutExtension(path), out long playerId) && playerId > 0)
            {
                if (parent.Equals("level", StringComparison.OrdinalIgnoreCase)
                    && !File.Exists(Path.Combine(avatars, playerId + ".json")))
                    report.Errors.Add(path + ": home has no matching avatar; not importing a partial player");
                continue;
            }
            ImportState(key, path, report);
        }

        foreach (string name in new[]
        {
            "alliances.json", "member_stats.json", "missions_data.json", "active_missions.json",
            "npc_base_generation.json", "combat_state.json", "war_state.json", "alliance_stream.json"
        })
        {
            string path = Path.Combine(root, "Config", name);
            if (File.Exists(path)) ImportState("Config/" + name, path, report);
        }
        string starting = Path.Combine(root, "Gamefiles", "starting_home.json");
        if (File.Exists(starting)) ImportState("Gamefiles/starting_home.json", starting, report);
        for (int slot = 1; slot <= 5; slot++)
        {
            string key = "Gamefiles/level/save/base" + slot + ".json";
            string path = Path.Combine(root, key.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(path)) ImportState(key, path, report);
        }
        return report;
    }

    private static void ImportState(string key, string path, Report report)
    {
        try
        {
            if (GameStateStore.Exists(key)) { report.Skipped++; return; }
            string json = File.ReadAllText(path);
            JToken.Parse(json); // Reject malformed data before any write.
            try { GameStateStore.CreateAllText(key, json); }
            catch (IOException) when (GameStateStore.Exists(key)) { report.Skipped++; return; }
            report.States++;
        }
        catch (Exception error) { report.Errors.Add(path + ": " + error.Message); }
    }

    // Older experimental Mongo mirrors used PlayerSaves rather than Players.
    // Import explicitly; never silently choose between two authorities at login.
    public static Report ImportMongoMirrors()
    {
        GameStateStore.Initialize();
        var report = new Report();
        using (var cursor = Mongo.PlayerSaves.Find(Builders<BsonDocument>.Filter.Empty).ToCursor())
        while (cursor.MoveNext())
        foreach (BsonDocument old in cursor.Current)
        {
            try
            {
                long id = old["PlayerId"].ToInt64();
                if (GameStateStore.Exists("Saves/pp/" + id + ".json")) { report.Skipped++; continue; }
                string avatar = old["AvatarJson"].AsString;
                string home = old["HomeJson"].AsString;
                GameStateStore.EnsurePlayer(id, avatar, home);
                report.Players++;
            }
            catch (Exception error) { report.Errors.Add("legacy Mongo PlayerSaves: " + error.Message); }
        }
        return report;
    }
}
