using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using EventManagementSystem.Data;
using EventManagementSystem.Models;

namespace EventManagementSystem.Pages.Events;

[Authorize(Roles = "Admin")]
public class EditModel : PageModel
{
    private readonly EventService _eventService;
    private readonly RegistrationService _registrationService;
    private readonly NotificationService _notificationService;

    public EditModel(EventService eventService, RegistrationService registrationService, NotificationService notificationService)
    {
        _eventService = eventService;
        _registrationService = registrationService;
        _notificationService = notificationService;
    }

    [BindProperty]
    public Event Event { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var ev = await _eventService.GetByIdAsync(id);
        if (ev is null) return NotFound();
        Event = ev;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var original = await _eventService.GetByIdAsync(Event.EventId);
        if (original is null) return NotFound();

        var titleChanged = !string.Equals(original.Title, Event.Title.Trim(), StringComparison.Ordinal);
        var dateChanged = original.EventDate != Event.EventDate;
        var venueChanged = !string.Equals(original.Venue?.Trim(), Event.Venue?.Trim(), StringComparison.OrdinalIgnoreCase);
        var justCancelled = original.Status != "Cancelled" && Event.Status == "Cancelled";

        List<Registration> promoted;
        try
        {
            // UpdateAsync locks the event row, validates capacity against current
            // registrations, updates the event and promotes waitlisted attendees atomically.
            promoted = await _eventService.UpdateAsync(Event);
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return Page();
        }

        if (justCancelled)
        {
            var attendees = await _registrationService.GetActiveAndWaitlistedByEventAsync(Event.EventId);
            foreach (var reg in attendees)
                await _notificationService.CreateAsync(reg.UserId, $"'{Event.Title}' has been cancelled. Your registration and attendance history has been retained.");
        }
        else if (titleChanged || dateChanged || venueChanged)
        {
            var attendees = await _registrationService.GetActiveAndWaitlistedByEventAsync(Event.EventId);
            var changes = new List<string>();
            if (titleChanged) changes.Add($"new title: '{Event.Title}'");
            if (dateChanged) changes.Add($"new date/time: {Event.EventDate:MMM d, yyyy h:mm tt}");
            if (venueChanged) changes.Add($"new venue: {Event.Venue}");
            var message = $"'{original.Title}' has been updated — {string.Join("; ", changes)}.";
            foreach (var reg in attendees)
                await _notificationService.CreateAsync(reg.UserId, message);
        }

        foreach (var reg in promoted)
            await _notificationService.CreateAsync(reg.UserId, $"You're off the waitlist for '{Event.Title}' — you're now confirmed!");

        return RedirectToPage("Details", new { id = Event.EventId });
    }
}
