using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using EventManagementSystem.Data;

namespace EventManagementSystem.Pages.Account;

public class LoginModel : PageModel
{
    private readonly UserService _userService;

    public LoginModel(UserService userService)
    {
        _userService = userService;
    }

    [BindProperty, Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [BindProperty, Required]
    public string Password { get; set; } = string.Empty;

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await _userService.GetByEmailAsync(Email);
        if (user is null || !PasswordHasher.Verify(Password, user.PasswordHash))
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return Page();
        }

        // Upgrade legacy SHA-256 hashes after successful authentication.
        // Existing users keep their current passwords; the update is conditional on
        // the old hash still matching, so a concurrent password change is not overwritten.
        if (PasswordHasher.NeedsRehash(user.PasswordHash))
        {
            try
            {
                var upgradedHash = PasswordHasher.Hash(Password);
                await _userService.TryUpgradePasswordHashAsync(user.UserId, user.PasswordHash, upgradedHash);
            }
            catch (ArgumentException)
            {
                // BCrypt accepts at most 72 UTF-8 bytes. A legacy password longer than
                // this remains usable and can be changed through a future password-reset flow.
            }
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

        return RedirectToPage("/Events/Index");
    }
}
