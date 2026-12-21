using Oracle.ManagedDataAccess.Client;
using EventManagementSystem.Models;

namespace EventManagementSystem.Data;

public class EventService
{
    private readonly string _connectionString;

    public EventService(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("OracleTest")
            ?? throw new InvalidOperationException("OracleTest connection string is missing.");
    }

    private static Event MapEvent(OracleDataReader reader) => new()
    {
        EventId = reader.GetInt32(0),
        Title = reader.GetString(1),
        Description = reader.IsDBNull(2) ? null : reader.GetString(2),
        Venue = reader.IsDBNull(3) ? null : reader.GetString(3),
        EventDate = reader.GetDateTime(4),
        Capacity = reader.GetInt32(5),
        Status = reader.GetString(6),
        CreatedBy = reader.IsDBNull(7) ? null : reader.GetInt32(7),
        RegisteredCount = reader.GetInt32(8)
    };

    private const string BaseSelect = @"
        SELECT e.event_id, e.title, e.description, e.venue, e.event_date, e.capacity, e.status, e.created_by,
               (SELECT COUNT(*) FROM registrations r WHERE r.event_id = e.event_id AND r.status = 'Registered') AS registered_count
        FROM events e";

    public async Task<List<Event>> GetAllAsync()
    {
        var events = new List<Event>();
        using var conn = new OracleConnection(_connectionString);
        await conn.OpenAsync();
        using var cmd = new OracleCommand(BaseSelect + " ORDER BY e.event_date", conn);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) events.Add(MapEvent(reader));
        return events;
    }

    public async Task<Event?> GetByIdAsync(int id)
    {
        using var conn = new OracleConnection(_connectionString);
        await conn.OpenAsync();
        using var cmd = new OracleCommand(BaseSelect + " WHERE e.event_id = :id", conn);
        cmd.Parameters.Add(new OracleParameter("id", id));
        using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapEvent(reader) : null;
    }

    public async Task<int> CreateAsync(Event ev, int createdByUserId)
    {
        using var conn = new OracleConnection(_connectionString);
        await conn.OpenAsync();
        using var cmd = new OracleCommand(
            @"INSERT INTO events (event_id, title, description, venue, event_date, capacity, status, created_by)
              VALUES (events_seq.NEXTVAL, :title, :descr, :venue, :eventDate, :capacity, 'Scheduled', :createdBy)
              RETURNING event_id INTO :newId", conn);
        cmd.Parameters.Add(new OracleParameter("title", ev.Title.Trim()));
        cmd.Parameters.Add(new OracleParameter("descr", (object?)ev.Description?.Trim() ?? DBNull.Value));
        cmd.Parameters.Add(new OracleParameter("venue", (object?)ev.Venue?.Trim() ?? DBNull.Value));
        cmd.Parameters.Add(new OracleParameter("eventDate", ev.EventDate));
        cmd.Parameters.Add(new OracleParameter("capacity", ev.Capacity));
        cmd.Parameters.Add(new OracleParameter("createdBy", createdByUserId));
        var idParam = new OracleParameter("newId", OracleDbType.Int32) { Direction = System.Data.ParameterDirection.Output };
        cmd.Parameters.Add(idParam);
        await cmd.ExecuteNonQueryAsync();
        return Convert.ToInt32(((Oracle.ManagedDataAccess.Types.OracleDecimal)idParam.Value).Value);
    }

    /// <summary>
    /// Updates event details and promotes the oldest waitlisted attendees in the same
    /// transaction while holding the event row lock. Registration uses the same lock.
    /// </summary>
    public async Task<List<Registration>> UpdateAsync(Event ev)
    {
        var promoted = new List<Registration>();
        using var conn = new OracleConnection(_connectionString);
        await conn.OpenAsync();
        using var transaction = conn.BeginTransaction();

        using var lockCmd = new OracleCommand(
            "SELECT capacity FROM events WHERE event_id = :id FOR UPDATE", conn);
        lockCmd.Transaction = transaction;
        lockCmd.Parameters.Add(new OracleParameter("id", ev.EventId));
        var currentCapacityValue = await lockCmd.ExecuteScalarAsync();
        if (currentCapacityValue is null || currentCapacityValue == DBNull.Value)
            throw new InvalidOperationException("The event no longer exists.");

        using var countCmd = new OracleCommand(
            "SELECT COUNT(*) FROM registrations WHERE event_id = :id AND status = 'Registered'", conn);
        countCmd.Transaction = transaction;
        countCmd.Parameters.Add(new OracleParameter("id", ev.EventId));
        var activeCount = Convert.ToInt32(await countCmd.ExecuteScalarAsync());

        if (ev.Capacity < activeCount)
            throw new InvalidOperationException($"Capacity cannot be lower than the {activeCount} confirmed registrations.");

        using var updateCmd = new OracleCommand(
            @"UPDATE events SET title = :title, description = :descr, venue = :venue,
                  event_date = :eventDate, capacity = :capacity, status = :status
              WHERE event_id = :id", conn);
        updateCmd.Transaction = transaction;
        updateCmd.Parameters.Add(new OracleParameter("title", ev.Title.Trim()));
        updateCmd.Parameters.Add(new OracleParameter("descr", (object?)ev.Description?.Trim() ?? DBNull.Value));
        updateCmd.Parameters.Add(new OracleParameter("venue", (object?)ev.Venue?.Trim() ?? DBNull.Value));
        updateCmd.Parameters.Add(new OracleParameter("eventDate", ev.EventDate));
        updateCmd.Parameters.Add(new OracleParameter("capacity", ev.Capacity));
        updateCmd.Parameters.Add(new OracleParameter("status", ev.Status));
        updateCmd.Parameters.Add(new OracleParameter("id", ev.EventId));
        await updateCmd.ExecuteNonQueryAsync();

        if (ev.Status == "Scheduled" && ev.Capacity > activeCount)
        {
            var freeSlots = ev.Capacity - activeCount;
            using var waitlistCmd = new OracleCommand(
                @"SELECT registration_id, user_id FROM registrations
                  WHERE event_id = :id AND status = 'Waitlisted'
                  ORDER BY registered_at, registration_id
                  FETCH FIRST :slots ROWS ONLY", conn);
            waitlistCmd.Transaction = transaction;
            waitlistCmd.Parameters.Add(new OracleParameter("id", ev.EventId));
            waitlistCmd.Parameters.Add(new OracleParameter("slots", freeSlots));

            var candidates = new List<(int RegistrationId, int UserId)>();
            using (var reader = await waitlistCmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                    candidates.Add((reader.GetInt32(0), reader.GetInt32(1)));
            }

            foreach (var candidate in candidates)
            {
                using var promoteCmd = new OracleCommand(
                    "UPDATE registrations SET status = 'Registered' WHERE registration_id = :id AND status = 'Waitlisted'", conn);
                promoteCmd.Transaction = transaction;
                promoteCmd.Parameters.Add(new OracleParameter("id", candidate.RegistrationId));
                if (await promoteCmd.ExecuteNonQueryAsync() == 1)
                    promoted.Add(new Registration { RegistrationId = candidate.RegistrationId, EventId = ev.EventId, UserId = candidate.UserId, Status = "Registered" });
            }
        }

        transaction.Commit();
        return promoted;
    }

    /// <summary>Legacy destructive delete is intentionally disabled to preserve event history.</summary>
    public Task DeleteAsync(int id)
        => throw new NotSupportedException("Events are archived by cancellation; deleting event history is disabled.");
}
