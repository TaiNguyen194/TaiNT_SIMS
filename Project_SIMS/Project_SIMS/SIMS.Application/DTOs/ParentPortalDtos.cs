namespace SIMS.Application.DTOs;

public class ParentDashboardDto
{
    public string ParentName { get; set; } = string.Empty;
    public string ParentEmail { get; set; } = string.Empty;
    public string Relationship { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;

    public string StudentCode { get; set; } = string.Empty;
    public string StudentFullName { get; set; } = string.Empty;
    public string StudentEmail { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public string Address { get; set; } = string.Empty;
    public DateTime EnrollmentDate { get; set; }

    public int TotalEnrolledCourses { get; set; }
    public int CompletedCredits { get; set; }
    public double? GPA { get; set; }
    public List<MyGradeDto> Grades { get; set; } = new();
}
