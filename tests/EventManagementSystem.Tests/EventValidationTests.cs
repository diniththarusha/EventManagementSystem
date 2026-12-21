using System.ComponentModel.DataAnnotations;
using EventManagementSystem.Models;
using Xunit;

namespace EventManagementSystem.Tests;

public class EventValidationTests
{
    [Theory]
    [InlineData("Scheduled")]
    [InlineData("Cancelled")]
    [InlineData("Completed")]
    public void Event_AcceptsSupportedLifecycleStatuses(string status)
    {
        var model = new Event
        {
            Title = "Annual Conference",
            EventDate = DateTime.Now.AddDays(10),
            Capacity = 100,
            Status = status
        };

        var results = Validate(model);

        Assert.DoesNotContain(results, result => result.MemberNames.Contains(nameof(Event.Status)));
    }

    [Theory]
    [InlineData("Deleted")]
    [InlineData("Open")]
    [InlineData("")]
    public void Event_RejectsUnsupportedLifecycleStatuses(string status)
    {
        var model = new Event
        {
            Title = "Annual Conference",
            EventDate = DateTime.Now.AddDays(10),
            Capacity = 100,
            Status = status
        };

        var results = Validate(model);

        Assert.Contains(results, result => result.MemberNames.Contains(nameof(Event.Status)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Event_RejectsNonPositiveCapacity(int capacity)
    {
        var model = new Event
        {
            Title = "Annual Conference",
            EventDate = DateTime.Now.AddDays(10),
            Capacity = capacity,
            Status = "Scheduled"
        };

        var results = Validate(model);

        Assert.Contains(results, result => result.MemberNames.Contains(nameof(Event.Capacity)));
    }

    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }
}
