namespace SIMS.Domain.Entities;

public class Parent : BaseEntity
{
    public string UserId { get; set; } = string.Empty; // FK to AppUser
    public Guid StudentId { get; set; } // FK to Student
    public string Relationship { get; set; } = "Parent"; // Father, Mother, Guardian
    public string PhoneNumber { get; set; } = string.Empty;

    // Navigation properties
    public virtual AppUser? User { get; set; }
    public virtual Student? Student { get; set; }
}
