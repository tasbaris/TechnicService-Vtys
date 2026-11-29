using TechnicalService.Services.Common;
using TechnicalService.ViewModels.Users;

namespace TechnicalService.Services.Users;

public interface IUserManagementService
{
    Task<IReadOnlyList<UserListItemViewModel>> GetAllUsersAsync(CancellationToken ct = default);

    Task<ServiceResult> CreateUserAsync(CreateUserViewModel model, CancellationToken ct = default);

    Task<ServiceResult> AssignRoleAsync(
        string targetUserId,
        string newRole,
        string actingAdminUserId,
        CancellationToken ct = default);

    Task<ServiceResult> SetUserActiveStatusAsync(
        string targetUserId,
        bool isActive,
        string actingAdminUserId,
        CancellationToken ct = default);
}
