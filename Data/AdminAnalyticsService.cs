using Oracle.ManagedDataAccess.Client;
using EventManagementSystem.Models;

namespace EventManagementSystem.Data;

/// <summary>
/// Read-only admin reporting queries. Uses existing tables only; no schema changes.
/// </summary>
public class AdminAnalyticsService
{
    private readonly string _connectionString;

    public AdminAnalyticsService(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("OracleTest")
            ?? throw new InvalidOperationException("OracleTest connection string is missing.");
    }

    public async Task<DashboardAnalytics> GetDashboardAnalyticsAsync()
    {
        var result = new DashboardAnalytics();

        using var conn = new OracleConnection(_connectionString);
        await conn.OpenAsync();

        // Last six calendar months, including zero-activity months.
        using (var monthlyCmd = new OracleCommand(
            @"WITH months AS (
                SELECT ADD_MONTHS(TRUNC(SYSDATE, 'MM'), 1 - LEVEL) AS month_start
                FROM dual CONNECT BY LEVEL <= 6
              )
              SELECT TO_CHAR(m.month_start, 'Mon YYYY'),
                     COUNT(r.registration_id)
              FROM months m
              LEFT JOIN registrations r
                ON r.registered_at >= m.month_start
               AND r.registered_at < ADD_MONTHS(m.month_start, 1)
              GROUP BY m.month_start
              ORDER BY m.month_start", conn))
        using (var reader = await monthlyCmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                result.MonthlyRegistrations.Add(new MonthlyRegistrationPoint
                {
                    Label = reader.GetString(0),
                    Registrations = reader.GetInt32(1)
                });
            }
        }

        using (var eventsCmd = new OracleCommand(
            @"SELECT e.event_id, e.title, e.event_date, e.status, e.capacity,
                     (SELECT COUNT(*) FROM registrations r
                      WHERE r.event_id = e.event_id AND r.status = 'Registered') AS confirmed_count,
                     (SELECT COUNT(*) FROM registrations r
                      WHERE r.event_id = e.event_id AND r.status = 'Waitlisted') AS waitlisted_count,
                     (SELECT COUNT(*) FROM attendance a
                      JOIN registrations r ON r.registration_id = a.registration_id
                      WHERE r.event_id = e.event_id) AS checked_in_count
              FROM events e
              ORDER BY CASE WHEN e.status = 'Scheduled' THEN 0 ELSE 1 END,
                       e.event_date DESC
              FETCH FIRST 8 ROWS ONLY", conn))
        using (var reader = await eventsCmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                result.EventPerformance.Add(new EventPerformance
                {
                    EventId = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    EventDate = reader.GetDateTime(2),
                    Status = reader.GetString(3),
                    Capacity = reader.GetInt32(4),
                    Confirmed = reader.GetInt32(5),
                    Waitlisted = reader.GetInt32(6),
                    CheckedIn = reader.GetInt32(7)
                });
            }
        }

        using (var totalsCmd = new OracleCommand(
            @"SELECT
                (SELECT COUNT(*) FROM registrations WHERE status = 'Registered'),
                (SELECT COUNT(*) FROM registrations WHERE status = 'Waitlisted'),
                (SELECT COUNT(*) FROM attendance)", conn))
        using (var reader = await totalsCmd.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                result.TotalConfirmed = reader.GetInt32(0);
                result.TotalWaitlisted = reader.GetInt32(1);
                result.TotalCheckedIn = reader.GetInt32(2);
            }
        }

        return result;
    }
}
