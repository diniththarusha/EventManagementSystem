using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using EventManagementSystem.Data;

namespace EventManagementSystem.Pages.Account;

public class LoginModel : PageModel
{
    private readonly UserService _userService;
    private readonly ILogger<LoginModel> _logger;

    public LoginModel(UserService userService, ILogger<LoginModel> logger)
    {
        _userService = userService;
        _logger = logger;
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

        // Existing SHA-256 users keep their current password. Upgrade only after
        // successful verification; if an old password exceeds BCrypt's input limit,
        // authentication still works and the hash can be migrated through a reset flow.
        if (PasswordHasher.NeedsRehash(user.PasswordHash)
            && Encoding.UTF8.GetByteCount(Password) <= 72)
        {
            try
            {
                var upgradedHash = PasswordHasher.Hash(Password);
                await _userService.TryUpgradePasswordHashAsync(user.UserId, user.PasswordHash, upgradedHash);
            }
            catch (Exception ex)
            {
                // A failed opportunistic upgrade must not lock out a valid existing user.
                _logger.LogWarning(ex, "Could not upgrade the legacy password hash for user {UserId}.", user.UserId);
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
