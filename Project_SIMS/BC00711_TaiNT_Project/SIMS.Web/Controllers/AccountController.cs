using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<AppUser> _signInManager;
    private readonly UserManager<AppUser> _userManager;
    private readonly ApplicationDbContext _context;

    public AccountController(
        SignInManager<AppUser> signInManager,
        UserManager<AppUser> userManager,
        ApplicationDbContext context)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _context = context;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null, string? role = null)
    {
        if (_signInManager.IsSignedIn(User))
        {
            return RedirectToAction("Index", "Home");
        }

        var model = new LoginViewModel
        {
            ReturnUrl = returnUrl,
            SelectedRole = string.IsNullOrEmpty(role) ? "Student" : role
        };
        return View(model);
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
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

        if (!string.IsNullOrEmpty(model.SelectedRole) && model.SelectedRole != "All")
        {
            var isInRole = await _userManager.IsInRoleAsync(user, model.SelectedRole);
            if (!isInRole)
            {
                var roleLabel = model.SelectedRole == "Faculty" ? "Lecturer" : model.SelectedRole;
                ModelState.AddModelError(string.Empty, $"This account is not registered as {roleLabel}. Please select the matching portal tab.");
                return View(model);
            }
        }

        var result = await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: false);
        if (result.Succeeded)
        {
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return Redirect(model.ReturnUrl);
            }

            if (await _userManager.IsInRoleAsync(user, "Faculty"))
                return RedirectToAction("Index", "Faculty");
            if (await _userManager.IsInRoleAsync(user, "Parent"))
                return RedirectToAction("Index", "Parent");
            if (await _userManager.IsInRoleAsync(user, "Student"))
                return RedirectToAction("Profile", "StudentPortal");

            return RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError(string.Empty, "Invalid email or password.");
        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Register(string? role = null)
    {
        ViewBag.Departments = new SelectList(await _context.Departments.ToListAsync(), "Id", "Name");
        var model = new RegisterViewModel
        {
            Role = string.IsNullOrEmpty(role) ? "Student" : role
        };
        return View(model);
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        ViewBag.Departments = new SelectList(await _context.Departments.ToListAsync(), "Id", "Name", model.DepartmentId);

        if (model.Role is not ("Student" or "Faculty" or "Parent"))
        {
            ModelState.AddModelError(nameof(model.Role), "Please select Student, Lecturer, or Parent.");
        }

        Student? linkedStudent = null;
        if (model.Role == "Parent")
        {
            if (string.IsNullOrWhiteSpace(model.StudentCode))
            {
                ModelState.AddModelError(nameof(model.StudentCode), "Please enter your child's Student ID (e.g., SE12345).");
            }
            else
            {
                linkedStudent = await _context.Students.FirstOrDefaultAsync(s => s.StudentId.ToLower() == model.StudentCode.Trim().ToLower());
                if (linkedStudent == null)
                {
                    ModelState.AddModelError(nameof(model.StudentCode), "Student ID not found. Please check the Student ID and try again.");
                }
            }
        }
        else if (model.Role == "Student" && string.IsNullOrWhiteSpace(model.StudentCode))
        {
            ModelState.AddModelError(nameof(model.StudentCode), "Student ID is required for student accounts.");
        }

        if ((model.Role == "Student" || model.Role == "Faculty") && !model.DepartmentId.HasValue)
        {
            var firstDept = await _context.Departments.FirstOrDefaultAsync();
            if (firstDept != null) model.DepartmentId = firstDept.Id;
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new AppUser
        {
            UserName = model.Email,
            Email = model.Email,
            EmailConfirmed = true,
            FirstName = model.FirstName,
            LastName = model.LastName
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        await _userManager.AddToRoleAsync(user, model.Role);

        if (model.Role == "Student")
        {
            _context.Students.Add(new Student
            {
                UserId = user.Id,
                StudentId = model.StudentCode!.Trim().ToUpper(),
                DateOfBirth = new DateTime(2004, 1, 1),
                Address = "Vietnam",
                EnrollmentDate = DateTime.UtcNow,
                DepartmentId = model.DepartmentId!.Value
            });
        }
        else if (model.Role == "Faculty")
        {
            _context.Faculties.Add(new Faculty
            {
                UserId = user.Id,
                FacultyId = "F" + Random.Shared.Next(100, 999),
                Title = "Lecturer",
                HireDate = DateTime.UtcNow,
                DepartmentId = model.DepartmentId!.Value
            });
        }
        else if (model.Role == "Parent" && linkedStudent != null)
        {
            _context.Parents.Add(new Parent
            {
                UserId = user.Id,
                StudentId = linkedStudent.Id,
                Relationship = string.IsNullOrWhiteSpace(model.Relationship) ? "Parent" : model.Relationship,
                PhoneNumber = model.PhoneNumber ?? ""
            });
        }

        await _context.SaveChangesAsync();
        await _signInManager.SignInAsync(user, isPersistent: false);

        if (model.Role == "Faculty") return RedirectToAction("Index", "Faculty");
        if (model.Role == "Parent") return RedirectToAction("Index", "Parent");
        return RedirectToAction("Profile", "StudentPortal");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Login", "Account");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }
}
