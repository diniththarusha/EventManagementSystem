namespace EventManagementSystem.Models;

public class EventPerformance
{
    public int EventId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime EventDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public int Confirmed { get; set; }
    public int Waitlisted { get; set; }
    public int CheckedIn { get; set; }
    public decimal AttendanceRate => Confirmed == 0 ? 0 : Math.Round((decimal)CheckedIn / Confirmed * 100, 1);
    public decimal CapacityRate => Capacity == 0 ? 0 : Math.Min(100, Math.Round((decimal)Confirmed / Capacity * 100, 1));
}
