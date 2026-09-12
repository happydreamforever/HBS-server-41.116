#nullable enable
using System;
using MySql.Data.MySqlClient;
using UCS.Core;
using UCS.Helpers;

namespace UCS.Database;

internal sealed class AuthRepository
{
    private readonly string _connectionString;

    public AuthRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public sealed class User
    {
        public User(long id, string username, string passToken)
        {
            Id = id;
            Username = username;
            PassToken = passToken;
        }

        public long Id { get; }

        public string Username { get; }

        public string PassToken { get; }
    }

    public enum RegisterResult { Ok, UsernameTaken, Failure }

    public RegisterResult Register(string username, string password, out User? user)
    {
        user = null;
        string hash = PasswordHasher.Hash(password);
        string token = PasswordHasher.GenerateToken();

        try
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();
            using var cmd = new MySqlCommand(
                "INSERT INTO users (username, password_hash, pass_token) VALUES (@u, @h, @t)", conn);
            cmd.Parameters.AddWithValue("@u", username);
            cmd.Parameters.AddWithValue("@h", hash);
            cmd.Parameters.AddWithValue("@t", token);
            cmd.ExecuteNonQuery();
            user = new User(cmd.LastInsertedId, username, token);
            return RegisterResult.Ok;
        }
        catch (MySqlException ex) when (ex.Number == 1062) // duplicate key
        {
            return RegisterResult.UsernameTaken;
        }
        catch (Exception ex)
        {
            Logger.WriteError("AuthRepository.Register failed: " + ex.Message);
            return RegisterResult.Failure;
        }
    }

    public User? Login(string username, string password)
    {
        try
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();
            using var cmd = new MySqlCommand(
                "SELECT id, password_hash, pass_token FROM users WHERE username = @u LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@u", username);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;

            long id = r.GetInt64(0);
            string hash = r.GetString(1);
            string token = r.GetString(2);
            r.Close();

            if (!PasswordHasher.Verify(password, hash)) return null;

            using var touch = new MySqlCommand(
                "UPDATE users SET last_login_at = NOW() WHERE id = @id", conn);
            touch.Parameters.AddWithValue("@id", id);
            touch.ExecuteNonQuery();

            return new User(id, username, token);
        }
        catch (Exception ex)
        {
            Logger.WriteError("AuthRepository.Login failed: " + ex.Message);
            return null;
        }
    }

    public bool VerifyToken(long playerId, string passToken)
    {
        try
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();
            using var cmd = new MySqlCommand(
                "SELECT 1 FROM users WHERE id = @id AND pass_token = @t LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@id", playerId);
            cmd.Parameters.AddWithValue("@t", passToken);
            return cmd.ExecuteScalar() != null;
        }
        catch (Exception ex)
        {
            Logger.WriteError("AuthRepository.VerifyToken failed: " + ex.Message);
            return false;
        }
    }

    public DateTime? GetLastLoginById(long playerId)
    {
        try
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();
            using var cmd = new MySqlCommand(
                "SELECT last_login_at FROM users WHERE id = @id LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@id", playerId);
            object result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(result);
        }
        catch (Exception ex)
        {
            Logger.WriteError("AuthRepository.GetLastLoginById failed: " + ex.Message);
            return null;
        }
    }
}
