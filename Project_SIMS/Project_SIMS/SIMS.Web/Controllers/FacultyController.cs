using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Web.Helpers;
using System.Globalization;
using System.Security.Claims;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Faculty,Administrator")]
public class FacultyController : Controller
{
    private readonly IFacultyService _facultyService;

    public FacultyController(IFacultyService facultyService)
    {
        _facultyService = facultyService;
    }

    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null) return Unauthorized();

        var courses = await _facultyService.GetAssignedCoursesAsync(userId);
        return View(courses);
    }

    public async Task<IActionResult> CourseGrades(Guid id)
    {
        var course = await _facultyService.GetCourseByIdAsync(id);
        if (course == null) return NotFound();

        var grades = await _facultyService.GetCourseGradesAsync(id);
        
        ViewBag.CourseTitle = course.Title;
        ViewBag.CourseCode = course.Code;
        ViewBag.CourseId = course.Id;

        return View(grades);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveGrades(Guid courseId, List<CourseGradeUpdateDto> updates)
    {
        if (ModelState.IsValid)
        {
            await _facultyService.UpdateGradesAsync(updates);
            TempData["SuccessMessage"] = "Grades saved successfully!";
        }
        else
        {
            TempData["ErrorMessage"] = "Failed to save grades. Please check your inputs.";
        }

        return RedirectToAction(nameof(CourseGrades), new { id = courseId });
    }

    [HttpGet]
    public async Task<IActionResult> ExportGradesCsv(Guid id)
    {
        var course = await _facultyService.GetCourseByIdAsync(id);
        if (course == null) return NotFound();

        var grades = await _facultyService.GetCourseGradesAsync(id);
        var headers = new[] { "Student ID", "Student Name", "Grade", "Status" };
        var rows = grades.Select(g => new[]
        {
            g.StudentCode,
            g.StudentName,
            g.Grade?.ToString("0.0", CultureInfo.InvariantCulture) ?? "",
            !g.Grade.HasValue ? "In Progress" : (g.Grade >= 5.0 ? "Passed" : "Not Passed")
        });

        var bytes = CsvHelper.BuildCsvBytes(headers, rows);
        return File(bytes, "text/csv; charset=utf-8", $"{course.Code}_grades_{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportGradesCsv(Guid courseId, IFormFile? csvFile)
    {
        if (csvFile == null || csvFile.Length == 0)
        {
            TempData["ErrorMessage"] = "Please select a valid CSV file.";
            return RedirectToAction(nameof(CourseGrades), new { id = courseId });
        }

        var existingGrades = (await _facultyService.GetCourseGradesAsync(courseId)).ToList();
        var updates = new List<CourseGradeUpdateDto>();
        int skipped = 0;

        using var reader = new StreamReader(csvFile.OpenReadStream());
        string? line;
        bool isHeader = true;

        while ((line = await reader.ReadLineAsync()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cols = CsvHelper.ParseLine(line);
            if (isHeader)
            {
                isHeader = false;
                if (cols.Count > 0 && (cols[0].Contains("Student", StringComparison.OrdinalIgnoreCase) || cols[0].Equals("Code", StringComparison.OrdinalIgnoreCase)))
                    continue;
            }

            if (cols.Count < 2 || string.IsNullOrWhiteSpace(cols[0]))
            {
                skipped++;
                continue;
            }

            var studentCode = cols[0].Trim();
            var match = existingGrades.FirstOrDefault(g => g.StudentCode.Equals(studentCode, StringComparison.OrdinalIgnoreCase));
            if (match == null)
            {
                skipped++;
                continue;
            }

            // Support either 2 columns (StudentId, Grade) or 3+ columns (StudentId, StudentName, Grade)
            var gradeRaw = cols.Count >= 3 && !double.TryParse(cols[1], NumberStyles.Any, CultureInfo.InvariantCulture, out _)
                ? cols[2]
                : cols[1];

            if (double.TryParse(gradeRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedGrade) && parsedGrade >= 0 && parsedGrade <= 10)
            {
                updates.Add(new CourseGradeUpdateDto
                {
                    EnrollmentId = match.EnrollmentId,
                    Grade = Math.Round(parsedGrade, 2)
                });
            }
            else
            {
                skipped++;
            }
        }

        if (updates.Any())
        {
            await _facultyService.UpdateGradesAsync(updates);
            TempData["SuccessMessage"] = $"CSV grades imported: {updates.Count} updated, {skipped} skipped.";
        }
        else
        {
            TempData["ErrorMessage"] = $"No valid grade rows were imported ({skipped} skipped).";
        }

        return RedirectToAction(nameof(CourseGrades), new { id = courseId });
    }
}
