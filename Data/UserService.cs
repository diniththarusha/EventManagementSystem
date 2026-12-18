using Oracle.ManagedDataAccess.Client;
using EventManagementSystem.Models;

namespace EventManagementSystem.Data;

public class UserService
{
    private readonly string _connectionString;

    public UserService(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("OracleTest")
            ?? throw new InvalidOperationException("OracleTest connection string is missing.");
    }

    public async Task<User?> GetByEmailAsync(string email)
    {
        using var conn = new OracleConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = new OracleCommand(
            @"SELECT user_id, full_name, email, password_hash, role
              FROM users WHERE LOWER(email) = LOWER(:email)", conn);
        cmd.Parameters.Add(new OracleParameter("email", email.Trim()));

        using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        return new User
        {
            UserId = reader.GetInt32(0),
            FullName = reader.GetString(1),
            Email = reader.GetString(2),
            PasswordHash = reader.GetString(3),
            Role = reader.GetString(4)
        };
    }

    public async Task<User?> GetByIdAsync(int id)
    {
        using var conn = new OracleConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = new OracleCommand(
            "SELECT user_id, full_name, email, password_hash, role FROM users WHERE user_id = :id", conn);
        cmd.Parameters.Add(new OracleParameter("id", id));

        using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        return new User
        {
            UserId = reader.GetInt32(0),
            FullName = reader.GetString(1),
            Email = reader.GetString(2),
            PasswordHash = reader.GetString(3),
            Role = reader.GetString(4)
        };
    }

    public async Task<bool> EmailExistsAsync(string email)
    {
        using var conn = new OracleConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = new OracleCommand(
            "SELECT COUNT(*) FROM users WHERE LOWER(email) = LOWER(:email)", conn);
        cmd.Parameters.Add(new OracleParameter("email", email.Trim()));

        return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
    }

    /// <summary>
    /// Upgrade a legacy password hash only if it still matches the value verified by login.
    /// This avoids overwriting a concurrently changed password.
    /// </summary>
    public async Task<bool> TryUpgradePasswordHashAsync(int userId, string oldHash, string newHash)
    {
        using var conn = new OracleConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = new OracleCommand(
            @"UPDATE users SET password_hash = :newHash
              WHERE user_id = :id AND password_hash = :oldHash", conn);
        cmd.Parameters.Add(new OracleParameter("newHash", newHash));
        cmd.Parameters.Add(new OracleParameter("id", userId));
        cmd.Parameters.Add(new OracleParameter("oldHash", oldHash));

        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    public async Task<int> CreateAsync(User user)
    {
        using var conn = new OracleConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = new OracleCommand(
            @"INSERT INTO users (user_id, full_name, email, password_hash, role)
              VALUES (users_seq.NEXTVAL, :name, :email, :hash, :role)
              RETURNING user_id INTO :newId", conn);

        cmd.Parameters.Add(new OracleParameter("name", user.FullName.Trim()));
        cmd.Parameters.Add(new OracleParameter("email", user.Email.Trim()));
        cmd.Parameters.Add(new OracleParameter("hash", user.PasswordHash));
        cmd.Parameters.Add(new OracleParameter("role", user.Role));

        var idParam = new OracleParameter("newId", OracleDbType.Int32)
        {
            Direction = System.Data.ParameterDirection.Output
        };
        cmd.Parameters.Add(idParam);

        await cmd.ExecuteNonQueryAsync();
        return Convert.ToInt32(((Oracle.ManagedDataAccess.Types.OracleDecimal)idParam.Value).Value);
    }
}
