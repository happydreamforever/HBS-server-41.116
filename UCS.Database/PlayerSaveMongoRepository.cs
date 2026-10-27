namespace UCS.Database;

// Old integration calls share the configured MongoDB and player documents.
internal sealed class PlayerSaveMongoRepository
{
    private readonly PlayerSaveRepository _store = new PlayerSaveRepository();
    public PlayerSaveMongoRepository(string databaseName) { }
    public bool Upsert(long id, string avatarJson, string homeJson) => _store.Upsert(id, avatarJson, homeJson);
    public bool Ensure(long id, string avatarJson, string homeJson) => _store.Ensure(id, avatarJson, homeJson);
    public bool UserExists(long id) => _store.UserExists(id);
    public bool SaveHome(long id, string json) => _store.UpsertHomeRows(id, json);
    public bool SaveJsonFile(string key, string json) => _store.UpsertJsonFile(key, json);
}
