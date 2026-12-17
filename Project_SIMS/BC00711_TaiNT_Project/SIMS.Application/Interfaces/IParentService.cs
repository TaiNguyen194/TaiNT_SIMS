using SIMS.Application.DTOs;

namespace SIMS.Application.Interfaces;

public interface IParentService
{
    Task<ParentDashboardDto?> GetParentDashboardAsync(string parentUserId);
}
