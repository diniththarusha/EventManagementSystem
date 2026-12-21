namespace EventManagementSystem.Models;

public class DashboardAnalytics
{
    public List<MonthlyRegistrationPoint> MonthlyRegistrations { get; set; } = new();
    public List<EventPerformance> EventPerformance { get; set; } = new();
    public int TotalConfirmed { get; set; }
    public int TotalWaitlisted { get; set; }
    public int TotalCheckedIn { get; set; }
    public decimal OverallAttendanceRate => TotalConfirmed == 0 ? 0 : Math.Round((decimal)TotalCheckedIn / TotalConfirmed * 100, 1);
}
