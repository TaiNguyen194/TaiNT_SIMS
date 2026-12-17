using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Web.Helpers;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Administrator")]
public class StudentsController : Controller
{
    private readonly IStudentService _studentService;
    private readonly UserManager<AppUser> _userManager;

    public StudentsController(IStudentService studentService, UserManager<AppUser> userManager)
    {
        _studentService = studentService;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var students = await _studentService.GetAllStudentsAsync();
        // Since Generic Repo doesn't include AppUser, let's map the names here for UI
        foreach(var student in students)
        {
            var appUser = _userManager.Users.FirstOrDefault(u => u.Email == student.StudentId.ToLower() + "@edu.vn")
                          ?? _userManager.Users.FirstOrDefault(u => u.Email == "student@edu.vn" && student.StudentId == "SE12345");
            if (appUser != null)
            {
                student.FirstName = appUser.FirstName;
                student.LastName = appUser.LastName;
                student.Email = appUser.Email ?? "";
            }
        }
        return View(students);
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv()
    {
        var students = (await _studentService.GetAllStudentsAsync()).ToList();
        var users = _userManager.Users.ToList();

        var headers = new[] { "Student ID", "First Name", "Last Name", "Email", "Department", "Date of Birth", "Address" };
        var rows = students.Select(s =>
        {
            var appUser = users.FirstOrDefault(u => u.Email == s.StudentId.ToLower() + "@edu.vn")
                          ?? users.FirstOrDefault(u => u.Email == "student@edu.vn" && s.StudentId == "SE12345");
            return new[]
            {
                s.StudentId,
                appUser?.FirstName ?? s.FirstName,
                appUser?.LastName ?? s.LastName,
                appUser?.Email ?? s.Email,
                s.DepartmentName,
                s.DateOfBirth.ToString("yyyy-MM-dd"),
                s.Address
            };
        });

        var bytes = CsvHelper.BuildCsvBytes(headers, rows);
        return File(bytes, "text/csv; charset=utf-8", $"students_{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet]
    public IActionResult DownloadCsvTemplate()
    {
        var headers = new[] { "StudentId", "FirstName", "LastName", "DepartmentCode", "DateOfBirth", "Address" };
        var rows = new[]
        {
            new[] { "SE10001", "Le", "Minh", "SE", "2004-05-15", "Hanoi, Vietnam" }
        };
        var bytes = CsvHelper.BuildCsvBytes(headers, rows);
        return File(bytes, "text/csv; charset=utf-8", "students_template.csv");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportCsv(IFormFile? csvFile)
    {
        if (csvFile == null || csvFile.Length == 0)
        {
            TempData["ErrorMessage"] = "Please select a valid CSV file to import.";
            return RedirectToAction(nameof(Index));
        }

        var departments = (await _studentService.GetDepartmentsAsync()).ToList();
        var existingStudents = (await _studentService.GetAllStudentsAsync())
            .Select(s => s.StudentId.ToUpperInvariant())
            .ToHashSet();

        int imported = 0;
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
                if (cols.Count > 0 && cols[0].Equals("StudentId", StringComparison.OrdinalIgnoreCase))
                    continue;
            }

            if (cols.Count < 3 || string.IsNullOrWhiteSpace(cols[0]))
            {
                skipped++;
                continue;
            }

            var studentCode = cols[0].Trim().ToUpperInvariant();
            if (existingStudents.Contains(studentCode))
            {
                skipped++;
                continue;
            }

            var firstName = cols[1];
            var lastName = cols[2];
            var deptCode = cols.Count > 3 ? cols[3] : "";
            var dob = cols.Count > 4 && DateTime.TryParse(cols[4], out var parsedDob) ? parsedDob : new DateTime(2004, 1, 1);
            var address = cols.Count > 5 ? cols[5] : "Vietnam";

            var dept = departments.FirstOrDefault(d => d.Code.Equals(deptCode, StringComparison.OrdinalIgnoreCase))
                       ?? departments.FirstOrDefault();
            if (dept == null)
            {
                skipped++;
                continue;
            }

            var email = $"{studentCode.ToLowerInvariant()}@edu.vn";
            if (await _userManager.FindByEmailAsync(email) != null)
            {
                skipped++;
                continue;
            }

            var newUser = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FirstName = firstName,
                LastName = lastName
            };

            var result = await _userManager.CreateAsync(newUser, $"{studentCode}@123");
            if (!result.Succeeded)
            {
                skipped++;
                continue;
            }

            await _userManager.AddToRoleAsync(newUser, "Student");
            await _studentService.CreateStudentAsync(new CreateStudentDto
            {
                StudentId = studentCode,
                FirstName = firstName,
                LastName = lastName,
                DepartmentId = dept.Id,
                DateOfBirth = dob,
                Address = address,
                UserId = newUser.Id
            });

            existingStudents.Add(studentCode);
            imported++;
        }

        TempData["SuccessMessage"] = $"CSV Import completed: {imported} student(s) imported, {skipped} skipped.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Create()
    {
        ViewBag.Departments = new SelectList(await _studentService.GetDepartmentsAsync(), "Id", "Name");
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateStudentDto model)
    {
        if (ModelState.IsValid)
        {
            // 1. Create Identity User
            var email = $"{model.StudentId.ToLower()}@edu.vn";
            var newUser = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FirstName = model.FirstName,
                LastName = model.LastName
            };

            var result = await _userManager.CreateAsync(newUser, $"{model.StudentId}@123");
            if (result.Succeeded)
            {
                await _userManager.AddToRoleAsync(newUser, "Student");

                // 2. Create Student Entity
                model.UserId = newUser.Id;
                await _studentService.CreateStudentAsync(model);

                TempData["SuccessMessage"] = "Student created successfully!";
                return RedirectToAction(nameof(Index));
            }
            
            foreach(var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }
        }
        
        ViewBag.Departments = new SelectList(await _studentService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
        return View(model);
    }

    public async Task<IActionResult> Edit(Guid id)
    {
        var student = await _studentService.GetStudentByIdAsync(id);
        if (student == null) return NotFound();

        // Get AppUser for name
        var appUser = _userManager.Users.FirstOrDefault(u => u.Email == student.StudentId + "@edu.vn");
        
        var model = new UpdateStudentDto
        {
            Id = student.Id,
            FirstName = appUser?.FirstName ?? "",
            LastName = appUser?.LastName ?? "",
            DateOfBirth = student.DateOfBirth,
            Address = student.Address,
            DepartmentId = student.DepartmentId
        };

        ViewBag.Departments = new SelectList(await _studentService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, UpdateStudentDto model)
    {
        if (id != model.Id) return NotFound();

        if (ModelState.IsValid)
        {
            await _studentService.UpdateStudentAsync(model);

            // Update AppUser names
            var student = await _studentService.GetStudentByIdAsync(id);
            if (student != null)
            {
                var appUser = _userManager.Users.FirstOrDefault(u => u.Email == student.StudentId + "@edu.vn");
                if (appUser != null)
                {
                    appUser.FirstName = model.FirstName;
                    appUser.LastName = model.LastName;
                    await _userManager.UpdateAsync(appUser);
                }
            }

            TempData["SuccessMessage"] = "Student updated successfully!";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.Departments = new SelectList(await _studentService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var student = await _studentService.GetStudentByIdAsync(id);
        if (student != null)
        {
            // Delete Identity user
            var appUser = _userManager.Users.FirstOrDefault(u => u.Email == student.StudentId + "@edu.vn");
            if (appUser != null)
            {
                await _userManager.DeleteAsync(appUser);
            }

            // Delete Student
            await _studentService.DeleteStudentAsync(id);
            TempData["SuccessMessage"] = "Student deleted successfully!";
        }
        return RedirectToAction(nameof(Index));
    }
}
