namespace UCS.Database;

// Compatibility facade: all legacy persistence calls use MongoDB only.
internal sealed class PlayerSaveRepository
{
    public PlayerSaveRepository() { }
    public PlayerSaveRepository(string connectionString) { }
    public bool Upsert(long id, string avatarJson, string homeJson)
    {
        GameStateStore.WritePlayer(id, avatarJson, homeJson);
        return true;
    }
    public bool Ensure(long id, string avatarJson, string homeJson)
    {
        GameStateStore.EnsurePlayer(id, avatarJson, homeJson);
        return true;
    }
    public bool UserExists(long id) => GameStateStore.Exists("Saves/pp/" + id + ".json");
    public bool UpsertAvatarRows(long id, string json)
    {
        GameStateStore.SaveAvatar(id, json);
        return true;
    }
    public bool UpsertHomeRows(long id, string json)
    {
        GameStateStore.SaveHome(id, json);
        return true;
    }
    public bool UpsertJsonFile(string stateKey, string json)
    {
        GameStateStore.WriteAllText(stateKey, json);
        return true;
    }
}
