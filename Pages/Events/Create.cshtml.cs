using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using EventManagementSystem.Data;
using EventManagementSystem.Models;

namespace EventManagementSystem.Pages.Events;

[Authorize(Roles = "Admin")]
public class CreateModel : PageModel
{
    private readonly EventService _eventService;

    public CreateModel(EventService eventService) => _eventService = eventService;

    [BindProperty]
    public Event Event { get; set; } = new() { EventDate = DateTime.Now.AddDays(7), Status = "Scheduled" };

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        // New events must be scheduled in the future. Existing past events remain editable.
        if (Event.EventDate <= DateTime.Now)
            ModelState.AddModelError("Event.EventDate", "Choose a date and time in the future.");

        if (!ModelState.IsValid)
            return Page();

        Event.Status = "Scheduled";
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await _eventService.CreateAsync(Event, userId);
        return RedirectToPage("Index");
    }
}
