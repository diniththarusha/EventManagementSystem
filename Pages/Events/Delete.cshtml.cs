using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using EventManagementSystem.Data;
using EventManagementSystem.Models;

namespace EventManagementSystem.Pages.Events;

[Authorize(Roles = "Admin")]
public class DeleteModel : PageModel
{
    private readonly EventService _eventService;
    private readonly RegistrationService _registrationService;
    private readonly NotificationService _notificationService;

    public DeleteModel(EventService eventService, RegistrationService registrationService, NotificationService notificationService)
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
        var existing = await _eventService.GetByIdAsync(Event.EventId);
        if (existing is null) return NotFound();

        if (existing.Status == "Completed")
        {
            TempData["EventMessage"] = "Completed events are retained as historical records and cannot be cancelled.";
            return RedirectToPage("Details", new { id = existing.EventId });
        }

        if (existing.Status != "Cancelled")
        {
            existing.Status = "Cancelled";
            await _eventService.UpdateAsync(existing);

            var attendees = await _registrationService.GetActiveAndWaitlistedByEventAsync(existing.EventId);
            foreach (var reg in attendees)
                await _notificationService.CreateAsync(reg.UserId, $"'{existing.Title}' has been cancelled. Your registration and attendance history has been retained.");
        }

        return RedirectToPage("Details", new { id = existing.EventId });
    }
}
