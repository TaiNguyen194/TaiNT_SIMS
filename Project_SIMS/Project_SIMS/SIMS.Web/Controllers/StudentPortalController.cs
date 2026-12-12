using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Web.Helpers;
using System.Globalization;
using System.Security.Claims;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Student")]
public class StudentPortalController : Controller
{
    private readonly IStudentPortalService _studentPortalService;
    private readonly UserManager<AppUser> _userManager;

    public StudentPortalController(IStudentPortalService studentPortalService, UserManager<AppUser> userManager)
    {
        _studentPortalService = studentPortalService;
        _userManager = userManager;
    }

    private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    public async Task<IActionResult> Profile()
    {
        var profile = await _studentPortalService.GetMyProfileAsync(GetUserId());
        if (profile == null) return NotFound("Student profile not found.");

        var appUser = await _userManager.FindByIdAsync(GetUserId());
        if (appUser != null)
        {
            profile.FullName = $"{appUser.FirstName} {appUser.LastName}";
            profile.Email = appUser.Email ?? "";
        }

        return View(profile);
    }

    public async Task<IActionResult> Registration()
    {
        var courses = await _studentPortalService.GetAvailableCoursesAsync(GetUserId());
        return View(courses);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(Guid courseId)
    {
        var success = await _studentPortalService.EnrollInCourseAsync(GetUserId(), courseId);
        if (success) TempData["SuccessMessage"] = "Course enrolled successfully!";
        else TempData["ErrorMessage"] = "Enrollment failed. You may already be enrolled in this course.";
        
        return RedirectToAction(nameof(Registration));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Drop(Guid courseId)
    {
        var success = await _studentPortalService.DropCourseAsync(GetUserId(), courseId);
        if (success) TempData["SuccessMessage"] = "Course dropped successfully!";
        else TempData["ErrorMessage"] = "Drop failed. Enrollment record not found.";
        
        return RedirectToAction(nameof(Registration));
    }

    public async Task<IActionResult> MyGrades()
    {
        var grades = await _studentPortalService.GetMyGradesAsync(GetUserId());
        return View(grades);
    }

    [HttpGet]
    public async Task<IActionResult> ExportGradesCsv()
    {
        var grades = await _studentPortalService.GetMyGradesAsync(GetUserId());
        var headers = new[] { "Semester", "Course Code", "Course Title", "Credits", "Final Grade", "Status" };
        var rows = grades.Select(g => new[]
        {
            g.SemesterName,
            g.CourseCode,
            g.CourseTitle,
            g.Credits.ToString(),
            g.Grade?.ToString("0.0", CultureInfo.InvariantCulture) ?? "",
            !g.Grade.HasValue ? "In Progress" : (g.Grade >= 5.0 ? "Passed" : "Not Passed")
        });

        var bytes = CsvHelper.BuildCsvBytes(headers, rows);
        return File(bytes, "text/csv; charset=utf-8", $"my_transcript_{DateTime.UtcNow:yyyyMMdd}.csv");
    }
}
