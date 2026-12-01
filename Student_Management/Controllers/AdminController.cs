using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private static readonly string[] AvailableRoles = ["Admin", "Lecturer", "Student"];
    private readonly UserManager<IdentityUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ApplicationDbContext _context;

    public AdminController(UserManager<IdentityUser> userManager, RoleManager<IdentityRole> roleManager, ApplicationDbContext context)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.UserCount = await _userManager.Users.CountAsync();
        ViewBag.StudentCount = await _context.Students.CountAsync();
        ViewBag.LecturerCount = await _context.Lecturers.CountAsync();
        ViewBag.CourseCount = await _context.Courses.CountAsync();
        return View();
    }

    public async Task<IActionResult> Users()
    {
        var users = await _userManager.Users.OrderBy(user => user.Email).ToListAsync();
        var items = new List<AdminUserListItemViewModel>();
        foreach (var user in users)
        {
            var claims = await _userManager.GetClaimsAsync(user);
            var roles = await _userManager.GetRolesAsync(user);
            items.Add(new AdminUserListItemViewModel
            {
                Id = user.Id,
                Email = user.Email ?? user.UserName ?? string.Empty,
                DisplayName = claims.FirstOrDefault(claim => claim.Type == "DisplayName")?.Value
                    ?? user.UserName ?? string.Empty,
                Role = roles.FirstOrDefault() ?? "-",
                IsLocked = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow
            });
        }

        return View(items);
    }

    [HttpGet]
    public IActionResult CreateUser() => View(new CreateUserViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(CreateUserViewModel model)
    {
        if (!AvailableRoles.Contains(model.Role))
        {
            ModelState.AddModelError(nameof(model.Role), "Invalid role.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim();
        var displayName = model.DisplayName.Trim();
        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            AddErrors(result);
            return View(model);
        }

        await _userManager.AddClaimAsync(user, new Claim("DisplayName", displayName));
        await _userManager.AddToRoleAsync(user, model.Role);

        await EnsureRoleProfileAsync(user, model.Role, email, displayName);

        TempData["StatusMessage"] = "User created successfully.";
        return RedirectToAction(nameof(Users));
    }

    [HttpGet]
    public async Task<IActionResult> EditUserRole(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();
        var roles = await _userManager.GetRolesAsync(user);
        return View(new EditUserRoleViewModel { Id = user.Id, Email = user.Email ?? string.Empty, Role = roles.FirstOrDefault() ?? "Student" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditUserRole(EditUserRoleViewModel model)
    {
        if (!AvailableRoles.Contains(model.Role)) ModelState.AddModelError(nameof(model.Role), "Invalid role.");
        var user = await _userManager.FindByIdAsync(model.Id);
        if (user == null) return NotFound();
        if (!ModelState.IsValid) return View(model);

        var currentRoles = await _userManager.GetRolesAsync(user);
        var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
        if (!removeResult.Succeeded) { AddErrors(removeResult); return View(model); }
        var addResult = await _userManager.AddToRoleAsync(user, model.Role);
        if (!addResult.Succeeded) { AddErrors(addResult); return View(model); }

        var email = (user.Email ?? user.UserName ?? string.Empty).Trim();
        var claims = await _userManager.GetClaimsAsync(user);
        var displayName = claims.FirstOrDefault(c => c.Type == "DisplayName")?.Value
            ?? (!string.IsNullOrEmpty(email) ? email.Split('@')[0] : model.Role);

        await EnsureRoleProfileAsync(user, model.Role, email, displayName);

        TempData["StatusMessage"] = "User role updated successfully.";
        return RedirectToAction(nameof(Users));
    }

    private async Task EnsureRoleProfileAsync(IdentityUser user, string role, string email, string displayName)
    {
        if (string.Equals(role, "Student", StringComparison.OrdinalIgnoreCase))
        {
            var existingStudent = await _context.Students.FirstOrDefaultAsync(s =>
                s.UserId == user.Id ||
                (!string.IsNullOrEmpty(email) && s.Email.ToLower() == email.ToLower()));

            if (existingStudent == null)
            {
                _context.Students.Add(new Student
                {
                    UserId = user.Id,
                    FullName = displayName,
                    Email = email,
                    StudentCode = $"SV{DateTime.Now:yyMMddHHmmss}"
                });
                await _context.SaveChangesAsync();
            }
            else if (string.IsNullOrWhiteSpace(existingStudent.UserId))
            {
                existingStudent.UserId = user.Id;
                await _context.SaveChangesAsync();
            }
        }
        else if (string.Equals(role, "Lecturer", StringComparison.OrdinalIgnoreCase))
        {
            var existingLecturer = await _context.Lecturers.FirstOrDefaultAsync(l =>
                l.UserId == user.Id ||
                (!string.IsNullOrEmpty(email) && l.Email.ToLower() == email.ToLower()));

            if (existingLecturer == null)
            {
                _context.Lecturers.Add(new Lecturer
                {
                    UserId = user.Id,
                    FullName = displayName,
                    Email = email,
                    LecturerCode = $"GV{DateTime.Now:yyMMddHHmmss}"
                });
                await _context.SaveChangesAsync();
            }
            else if (string.IsNullOrWhiteSpace(existingLecturer.UserId))
            {
                existingLecturer.UserId = user.Id;
                await _context.SaveChangesAsync();
            }
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLockUser(string id)
    {
        if (id == _userManager.GetUserId(User))
        {
            TempData["ErrorMessage"] = "You cannot lock your own account.";
            return RedirectToAction(nameof(Users));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();
        user.LockoutEnabled = true;
        user.LockoutEnd = user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.UtcNow
            ? null
            : DateTimeOffset.UtcNow.AddYears(100);
        await _userManager.UpdateAsync(user);
        TempData["StatusMessage"] = user.LockoutEnd.HasValue ? "User locked." : "User unlocked.";
        return RedirectToAction(nameof(Users));
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();
        return View(new ResetPasswordViewModel { Id = user.Id, Email = user.Email ?? string.Empty });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        var user = await _userManager.FindByIdAsync(model.Id);
        if (user == null) return NotFound();
        if (!ModelState.IsValid) return View(model);

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
        if (!result.Succeeded) { AddErrors(result); return View(model); }
        TempData["StatusMessage"] = "Password reset successfully.";
        return RedirectToAction(nameof(Users));
    }

    private void AddErrors(IdentityResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
    }
}