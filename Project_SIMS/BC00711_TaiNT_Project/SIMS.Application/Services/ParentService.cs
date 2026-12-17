using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;

namespace SIMS.Application.Services;

public class ParentService : IParentService
{
    private readonly IUnitOfWork _unitOfWork;

    public ParentService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ParentDashboardDto?> GetParentDashboardAsync(string parentUserId)
    {
        var parents = await _unitOfWork.Repository<Parent>().FindAsync(p => p.UserId == parentUserId);
        var parent = parents.FirstOrDefault();
        if (parent == null) return null;

        var student = await _unitOfWork.Repository<Student>().GetByIdAsync(parent.StudentId);
        if (student == null) return null;

        var department = await _unitOfWork.Repository<Department>().GetByIdAsync(student.DepartmentId);
        var enrollments = await _unitOfWork.Repository<Enrollment>().FindAsync(e => e.StudentId == student.Id);
        var courses = await _unitOfWork.Repository<Course>().GetAllAsync();
        var semesters = await _unitOfWork.Repository<Semester>().GetAllAsync();

        var grades = enrollments.Select(e =>
        {
            var course = courses.FirstOrDefault(c => c.Id == e.CourseId);
            var sem = semesters.FirstOrDefault(s => s.Id == e.SemesterId);
            return new MyGradeDto
            {
                CourseCode = course?.Code ?? "N/A",
                CourseTitle = course?.Title ?? "N/A",
                Credits = course?.Credits ?? 0,
                SemesterName = sem?.Name ?? "N/A",
                Grade = e.Grade
            };
        }).ToList();

        var graded = grades.Where(g => g.Grade.HasValue).ToList();
        double? gpa = graded.Any() ? Math.Round(graded.Average(g => g.Grade!.Value), 2) : null;
        int completedCredits = grades.Where(g => g.Grade >= 5.0).Sum(g => g.Credits);

        return new ParentDashboardDto
        {
            Relationship = parent.Relationship,
            PhoneNumber = parent.PhoneNumber,
            StudentCode = student.StudentId,
            DepartmentName = department?.Name ?? "N/A",
            DateOfBirth = student.DateOfBirth,
            Address = student.Address,
            EnrollmentDate = student.EnrollmentDate,
            TotalEnrolledCourses = grades.Count,
            CompletedCredits = completedCredits,
            GPA = gpa,
            Grades = grades
        };
    }
}
