using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Student_Management.ViewModels;

namespace Student_Management.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public AccountController(
            SignInManager<IdentityUser> signInManager,
            UserManager<IdentityUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View(model);
            }

            var userName = user.UserName ?? model.Email;

            var result = await _signInManager.PasswordSignInAsync(
                userName,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return Redirect(returnUrl);
                }

                var roles = await _userManager.GetRolesAsync(user);

                if (roles.Contains("Admin", StringComparer.OrdinalIgnoreCase))
                {
                    return RedirectToAction("Index", "Admin");
                }

                if (roles.Contains("Lecturer", StringComparer.OrdinalIgnoreCase))
                {
                    return RedirectToAction("MySchedule", "Schedule");
                }

                if (roles.Contains("Student", StringComparer.OrdinalIgnoreCase))
                {
                    return RedirectToAction("MySchedule", "Schedule");
                }

                await _signInManager.SignOutAsync();
                ModelState.AddModelError(string.Empty, "Your account has no valid role. Please contact an administrator.");
                return View(model);
            }

            if (result.IsLockedOut)
            {
                ModelState.AddModelError(string.Empty, "This account is locked. Please contact an administrator.");
            }
            else if (result.IsNotAllowed)
            {
                ModelState.AddModelError(string.Empty, "This account is not allowed to sign in.");
            }
            else
            {
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
            }

            return View(model);
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View(new RegisterViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            // Nếu DisplayName không có trên form hoặc để trống thì tự gán mặc định trước khi validate
            if (string.IsNullOrWhiteSpace(model.DisplayName))
            {
                var fallbackName = !string.IsNullOrWhiteSpace(model.Email)
                    ? model.Email.Split('@')[0]
                    : "User";
                model.DisplayName = fallbackName;
                ModelState.Remove(nameof(model.DisplayName));
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim();
            var existingUser = await _userManager.FindByEmailAsync(email);
            if (existingUser != null)
            {
                ModelState.AddModelError(string.Empty, "Email này đã được đăng ký.");
                return View(model);
            }

            var displayName = model.DisplayName.Trim();

            var user = new IdentityUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };

            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                AddErrors(result);
                return View(model);
            }

            var claimResult = await _userManager.AddClaimAsync(user, new Claim("DisplayName", displayName));
            if (!claimResult.Succeeded)
            {
                AddErrors(claimResult);
                await _userManager.DeleteAsync(user);
                return View(model);
            }

            if (!await _roleManager.RoleExistsAsync("Student"))
            {
                await _roleManager.CreateAsync(new IdentityRole("Student"));
            }

            var roleResult = await _userManager.AddToRoleAsync(user, "Student");
            if (!roleResult.Succeeded)
            {
                AddErrors(roleResult);
                await _userManager.DeleteAsync(user);
                return View(model);
            }

            await _signInManager.SignOutAsync();
            TempData["StatusMessage"] = "Bạn đã đăng ký thành công, vui lòng đăng nhập.";
            return RedirectToAction(nameof(Login));
        }

        private void AddErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            var claims = await _userManager.GetClaimsAsync(user);
            var displayName = claims.FirstOrDefault(c => c.Type == "DisplayName")?.Value
                              ?? user.UserName
                              ?? user.Email
                              ?? string.Empty;

            var model = new ProfileViewModel
            {
                DisplayName = displayName,
                Email = user.Email
            };

            return View(model);
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfileViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            model.Email = user.Email;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var newDisplayName = model.DisplayName.Trim();
            var claims = await _userManager.GetClaimsAsync(user);
            var existingDisplayNameClaim = claims.FirstOrDefault(c => c.Type == "DisplayName");

            if (existingDisplayNameClaim != null)
            {
                await _userManager.RemoveClaimAsync(user, existingDisplayNameClaim);
            }

            await _userManager.AddClaimAsync(user, new Claim("DisplayName", newDisplayName));
            await _signInManager.RefreshSignInAsync(user);

            TempData["StatusMessage"] = "Display name updated successfully.";
            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }
    }
}