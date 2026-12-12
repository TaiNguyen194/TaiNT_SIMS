using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Web.Helpers;
using System.Globalization;
using System.Security.Claims;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Parent,Administrator")]
public class ParentController : Controller
{
    private readonly IParentService _parentService;
    private readonly UserManager<AppUser> _userManager;

    public ParentController(IParentService parentService, UserManager<AppUser> userManager)
    {
        _parentService = parentService;
        _userManager = userManager;
    }

    private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    private async Task<SIMS.Application.DTOs.ParentDashboardDto?> BuildDashboardAsync()
    {
        var userId = GetUserId();
        var dto = await _parentService.GetParentDashboardAsync(userId);
        if (dto == null) return null;

        var parentUser = await _userManager.FindByIdAsync(userId);
        if (parentUser != null)
        {
            dto.ParentName = $"{parentUser.FirstName} {parentUser.LastName}".Trim();
            dto.ParentEmail = parentUser.Email ?? "";
        }

        var studentUser = _userManager.Users.FirstOrDefault(u => u.Email == dto.StudentCode.ToLower() + "@edu.vn")
                          ?? _userManager.Users.FirstOrDefault(u => u.Email == "student@edu.vn" && dto.StudentCode == "SE12345");
        if (studentUser != null)
        {
            dto.StudentFullName = $"{studentUser.FirstName} {studentUser.LastName}".Trim();
            dto.StudentEmail = studentUser.Email ?? "";
        }
        else
        {
            dto.StudentFullName = dto.StudentCode;
        }

        return dto;
    }

    public async Task<IActionResult> Index()
    {
        var dto = await BuildDashboardAsync();
        if (dto == null)
        {
            ViewBag.Message = "No linked student record was found for this account.";
            return View("NoStudent");
        }
        return View(dto);
    }

    public async Task<IActionResult> AcademicProgress()
    {
        var dto = await BuildDashboardAsync();
        if (dto == null)
        {
            ViewBag.Message = "No linked student record was found for this account.";
            return View("NoStudent");
        }
        return View(dto);
    }

    public async Task<IActionResult> StudentProfile()
    {
        var dto = await BuildDashboardAsync();
        if (dto == null)
        {
            ViewBag.Message = "No linked student record was found for this account.";
            return View("NoStudent");
        }
        return View(dto);
    }

    [HttpGet]
    public async Task<IActionResult> ExportGradesCsv()
    {
        var dto = await BuildDashboardAsync();
        if (dto == null) return NotFound("No linked student record found.");

        var headers = new[] { "Student ID", "Student Name", "Semester", "Course Code", "Course Title", "Credits", "Final Grade", "Status" };
        var rows = dto.Grades.Select(g => new[]
        {
            dto.StudentCode,
            dto.StudentFullName,
            g.SemesterName,
            g.CourseCode,
            g.CourseTitle,
            g.Credits.ToString(),
            g.Grade?.ToString("0.0", CultureInfo.InvariantCulture) ?? "",
            !g.Grade.HasValue ? "In Progress" : (g.Grade >= 5.0 ? "Passed" : "Not Passed")
        });

        var bytes = CsvHelper.BuildCsvBytes(headers, rows);
        return File(bytes, "text/csv; charset=utf-8", $"{dto.StudentCode}_progress_{DateTime.UtcNow:yyyyMMdd}.csv");
    }
}
