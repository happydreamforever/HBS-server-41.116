using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Logic.Manager;
using UCS.Packets;

namespace UCS.Logic;

internal class Level
{
	internal GameObjectManager GameObjectManager;

	internal WorkerManager WorkerManager;

	internal Device Client;

	internal ClientAvatar Avatar;

	internal HomeBaseManager homeBaseManager;

	public string SaveToJSON => JsonConvert.SerializeObject(GameObjectManager.Save(), Formatting.Indented);

	public Level()
	{
		WorkerManager = new WorkerManager();
		GameObjectManager = new GameObjectManager(this);
		Avatar = new ClientAvatar();
	}

	public Level(long id, string token)
		: this(id, token, null, null)
	{
	}

	internal Level(long id, string token, string avatarJson, string homeJson)
	{
		WorkerManager = new WorkerManager();
		GameObjectManager = new GameObjectManager(this);
		homeBaseManager = new HomeBaseManager(id, token, avatarJson, homeJson);
		Avatar = new ClientAvatar(id, token, homeBaseManager);
		homeBaseManager.Avatar = Avatar;
		Avatar.LoadFromJSONHBSimple(id, token);
		Logger.WriteDebug("player Level Created");
	}

	public ComponentManager GetComponentManager()
	{
		return GameObjectManager.GetComponentManager();
	}

	public void LoadFromJSON(string jsonString)
	{
		JObject jsonObject = JObject.Parse(jsonString);
		GameObjectManager.Load(jsonObject);
	}

	public void SetHome(string jsonHome)
	{
		GameObjectManager.Load(JObject.Parse(jsonHome));
	}

	public static int calculateMegabaseScore(int level, int destroyedBuildings, int totalBuildings)
	{
		if (level >= 1000)
		{
			Logger.WriteError("level outside range 0-999.");
		}
		if (destroyedBuildings >= 1000)
		{
			Logger.WriteError("destroyedBuildings outside range 0-999.");
		}
		if (totalBuildings >= 1000)
		{
			Logger.WriteError("totalBuildings outside range 0-999.");
		}
		return 1000 * destroyedBuildings + 1000000 * level + totalBuildings;
	}

	public void Tick()
	{
		Avatar.LastTickSaved = DateTime.UtcNow;
		GameObjectManager.Tick();
	}
}
