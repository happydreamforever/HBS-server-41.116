#nullable enable
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Database;
using UCS.Helpers;

namespace UCS.WebAPI;

internal sealed class AuthService
{
    private readonly AuthRepository _repo;
    private readonly PlayerSaveRepository _saveRepo;
    private readonly RateLimiter _limiter = new(maxRequests: 10, window: TimeSpan.FromMinutes(1));
    private static readonly Regex UsernameRegex = new(@"^[A-Za-z0-9_.-]{3,32}$", RegexOptions.Compiled);

    public AuthService(string connectionString)
    {
        _repo = new AuthRepository(connectionString);
        _saveRepo = new PlayerSaveRepository(connectionString);
    }

    public void HandleRegister(HttpListenerContext ctx) => Handle(ctx, register: true);
    public void HandleLogin(HttpListenerContext ctx) => Handle(ctx, register: false);
    public JObject HandleRegister(string body, string clientKey, out int statusCode) => Handle(body, clientKey, register: true, out statusCode);
    public JObject HandleLogin(string body, string clientKey, out int statusCode) => Handle(body, clientKey, register: false, out statusCode);
    public DateTime? GetLastLoginById(long playerId) => _repo.GetLastLoginById(playerId);

    private void Handle(HttpListenerContext ctx, bool register)
    {
        string clientKey = ctx.Request.RemoteEndPoint?.Address?.ToString() ?? "unknown";
        if (!_limiter.Allow(clientKey))
        {
            Write(ctx, 429, new JObject { ["error"] = "rate_limited" });
            return;
        }

        string body;
        try
        {
            using var sr = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding ?? Encoding.UTF8);
            body = sr.ReadToEnd();
        }
        catch (Exception ex)
        {
            Logger.WriteError("auth: read body failed: " + ex.Message);
            Write(ctx, 400, new JObject { ["error"] = "bad_request" });
            return;
        }

        string username, password;
        try
        {
            JObject j = JObject.Parse(body);
            username = j.Value<string>("username") ?? "";
            password = j.Value<string>("password") ?? "";
        }
        catch (JsonException)
        {
            Write(ctx, 400, new JObject { ["error"] = "malformed_json" });
            return;
        }

        if (!UsernameRegex.IsMatch(username))
        {
            Write(ctx, 400, new JObject { ["error"] = "invalid_username" });
            return;
        }
        if (password.Length < 6 || password.Length > 128)
        {
            Write(ctx, 400, new JObject { ["error"] = "invalid_password" });
            return;
        }

        if (register) DoRegister(ctx, username, password);
        else DoLogin(ctx, username, password);
    }

    private JObject Handle(string body, string clientKey, bool register, out int statusCode)
    {
        if (!_limiter.Allow(string.IsNullOrEmpty(clientKey) ? "unknown" : clientKey))
        {
            statusCode = 429;
            return new JObject { ["error"] = "rate_limited" };
        }

        string username, password;
        try
        {
            JObject j = JObject.Parse(body);
            username = j.Value<string>("username") ?? "";
            password = j.Value<string>("password") ?? "";
        }
        catch (JsonException)
        {
            statusCode = 400;
            return new JObject { ["error"] = "malformed_json" };
        }

        if (!UsernameRegex.IsMatch(username))
        {
            statusCode = 400;
            return new JObject { ["error"] = "invalid_username" };
        }
        if (password.Length < 6 || password.Length > 128)
        {
            statusCode = 400;
            return new JObject { ["error"] = "invalid_password" };
        }

        return register
            ? DoRegister(username, password, clientKey, out statusCode)
            : DoLogin(username, password, clientKey, out statusCode);
    }

    private void DoRegister(HttpListenerContext ctx, string username, string password)
    {
        var result = _repo.Register(username, password, out var user);
        switch (result)
        {
            case AuthRepository.RegisterResult.UsernameTaken:
                Write(ctx, 409, new JObject { ["error"] = "username_taken" });
                return;
            case AuthRepository.RegisterResult.Failure:
                Write(ctx, 500, new JObject { ["error"] = "server_error" });
                return;
        }
        if (user is null)
        {
            Write(ctx, 500, new JObject { ["error"] = "server_error" });
            return;
        }

        try
        {
            CreatePlayerSave(user.Id, user.PassToken, username);
        }
        catch (Exception ex)
        {
            Logger.WriteError($"auth: failed to create save for player {user.Id}: {ex.Message}");
            Write(ctx, 500, new JObject { ["error"] = "save_create_failed" });
            return;
        }

        string ip = ctx.Request.RemoteEndPoint?.Address?.ToString() ?? "";
        PendingLoginCache.Record(ip, user.Id, user.PassToken);
        Logger.Write($"auth: registered user '{username}' as PlayerID {user.Id} (paired IP {ip})");
        Write(ctx, 200, new JObject
        {
            ["playerId"] = user.Id,
            ["passToken"] = user.PassToken,
            ["username"] = username,
        });
    }

    private JObject DoRegister(string username, string password, string clientIp, out int statusCode)
    {
        var result = _repo.Register(username, password, out var user);
        switch (result)
        {
            case AuthRepository.RegisterResult.UsernameTaken:
                statusCode = 409;
                return new JObject { ["error"] = "username_taken" };
            case AuthRepository.RegisterResult.Failure:
                statusCode = 500;
                return new JObject { ["error"] = "server_error" };
        }
        if (user is null)
        {
            statusCode = 500;
            return new JObject { ["error"] = "server_error" };
        }

        try
        {
            CreatePlayerSave(user.Id, user.PassToken, username);
        }
        catch (Exception ex)
        {
            Logger.WriteError($"auth: failed to create save for player {user.Id}: {ex.Message}");
            statusCode = 500;
            return new JObject { ["error"] = "save_create_failed" };
        }

        PendingLoginCache.Record(clientIp ?? "", user.Id, user.PassToken);
        Logger.Write($"auth: registered user '{username}' as PlayerID {user.Id} (paired IP {clientIp})");
        statusCode = 200;
        return new JObject
        {
            ["playerId"] = user.Id,
            ["passToken"] = user.PassToken,
            ["username"] = username,
        };
    }

    private void DoLogin(HttpListenerContext ctx, string username, string password)
    {
        var user = _repo.Login(username, password);
        if (user is null)
        {
            Write(ctx, 401, new JObject { ["error"] = "invalid_credentials" });
            return;
        }
        EnsurePlayerSave(user.Id, user.PassToken, username);
        EnsureMysqlPlayerSave(user.Id);
        string ip = ctx.Request.RemoteEndPoint?.Address?.ToString() ?? "";
        PendingLoginCache.Record(ip, user.Id, user.PassToken);
        Logger.Write($"auth: login user '{username}' PlayerID {user.Id} (paired IP {ip})");
        Write(ctx, 200, new JObject
        {
            ["playerId"] = user.Id,
            ["passToken"] = user.PassToken,
            ["username"] = username,
        });
    }

    private JObject DoLogin(string username, string password, string clientIp, out int statusCode)
    {
        var user = _repo.Login(username, password);
        if (user is null)
        {
            statusCode = 401;
            return new JObject { ["error"] = "invalid_credentials" };
        }
        EnsurePlayerSave(user.Id, user.PassToken, username);
        EnsureMysqlPlayerSave(user.Id);
        PendingLoginCache.Record(clientIp ?? "", user.Id, user.PassToken);
        Logger.Write($"auth: login user '{username}' PlayerID {user.Id} (paired IP {clientIp})");
        statusCode = 200;
        return new JObject
        {
            ["playerId"] = user.Id,
            ["passToken"] = user.PassToken,
            ["username"] = username,
        };
    }

    private void CreatePlayerSave(long playerId, string passToken, string username)
    {
        Directory.CreateDirectory("Saves/pp");
        string path = $"Saves/pp/{playerId}.json";
        if (File.Exists(path)) return;

        string template = File.ReadAllText("Gamefiles/starting_pp.json");
        JObject j = JObject.Parse(template);
        j["PlayerID"] = playerId;
        j["PlayerName"] = username;
        j["UserToken"] = passToken;
        j["RegistrationTime"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string avatarJson = j.ToString(Formatting.Indented);
        File.WriteAllText(path, avatarJson);
        _saveRepo.UpsertJsonFile(path, avatarJson);
        string homeJson = ReadHomeSaveOrDefault(playerId);
        _saveRepo.Ensure(playerId, avatarJson, homeJson);
        _saveRepo.UpsertAvatarRows(playerId, avatarJson);
        _saveRepo.UpsertHomeRows(playerId, homeJson);
    }

    private void EnsurePlayerSave(long playerId, string passToken, string username)
    {
        // If a user was created before starting_pp.json was readable, the file
        // can be missing. Re-create on demand from the template so login still
        // succeeds and the game has a save to load.
        string path = $"Saves/pp/{playerId}.json";
        if (!File.Exists(path)) CreatePlayerSave(playerId, passToken, username);
    }

    private void EnsureMysqlPlayerSave(long playerId)
    {
        string avatarPath = $"Saves/pp/{playerId}.json";
        if (!File.Exists(avatarPath))
        {
            return;
        }
        string avatarJson = File.ReadAllText(avatarPath);
        string homeJson = ReadHomeSaveOrDefault(playerId);
        _saveRepo.UpsertJsonFile(avatarPath, avatarJson);
        _saveRepo.Ensure(playerId, avatarJson, homeJson);
        _saveRepo.UpsertAvatarRows(playerId, avatarJson);
        _saveRepo.UpsertHomeRows(playerId, homeJson);
    }

    private static string ReadHomeSaveOrDefault(long playerId)
    {
        string homePath = $"Saves/level/{playerId}.json";
        if (File.Exists(homePath))
        {
            return File.ReadAllText(homePath);
        }
        return File.ReadAllText("Gamefiles/level/starting_home.json");
    }

    private static void Write(HttpListenerContext ctx, int status, JObject body)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(body.ToString(Formatting.None));
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/json; charset=utf-8";
        ctx.Response.ContentLength64 = bytes.Length;
        ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
        ctx.Response.OutputStream.Close();
    }
}
