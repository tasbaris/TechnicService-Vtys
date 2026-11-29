using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TechnicalService.Constants;
using TechnicalService.Data;
using TechnicalService.Models.Identity;
using TechnicalService.Services.Common;
using TechnicalService.ViewModels.Users;

namespace TechnicalService.Services.Users;

public sealed class UserManagementService : IUserManagementService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public UserManagementService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IReadOnlyList<UserListItemViewModel>> GetAllUsersAsync(CancellationToken ct = default)
    {
        var rows = await (
            from user in _context.Users.AsNoTracking()
            join userRole in _context.UserRoles.AsNoTracking() on user.Id equals userRole.UserId into urGroup
            from ur in urGroup.DefaultIfEmpty()
            join role in _context.Roles.AsNoTracking() on ur.RoleId equals role.Id into rGroup
            from r in rGroup.DefaultIfEmpty()
            orderby user.CreatedAt, user.FirstName, user.LastName
            select new
            {
                user.Id,
                user.FirstName,
                user.LastName,
                Email = user.Email ?? string.Empty,
                RoleName = r != null ? r.Name : null,
                user.IsActive,
                user.CreatedAt
            }).ToListAsync(ct);

        var users = new List<UserListItemViewModel>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            if (!seenIds.Add(row.Id))
            {
                continue;
            }

            var role = row.RoleName ?? string.Empty;
            users.Add(new UserListItemViewModel
            {
                Id = row.Id,
                FirstName = row.FirstName,
                LastName = row.LastName,
                FullName = $"{row.FirstName} {row.LastName}".Trim(),
                Email = row.Email,
                Role = role,
                RoleDisplayName = RoleNames.GetDisplayName(role),
                IsActive = row.IsActive,
                CreatedAt = row.CreatedAt
            });
        }

        return users;
    }

    public async Task<ServiceResult> CreateUserAsync(CreateUserViewModel model, CancellationToken ct = default)
    {
        var firstName = (model.FirstName ?? string.Empty).Trim();
        var lastName = (model.LastName ?? string.Empty).Trim();
        var email = (model.Email ?? string.Empty).Trim();
        var role = (model.Role ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(firstName))
        {
            return ServiceResult.Fail("Ad alanı boş bırakılamaz.", nameof(CreateUserViewModel.FirstName));
        }

        if (string.IsNullOrWhiteSpace(lastName))
        {
            return ServiceResult.Fail("Soyad alanı boş bırakılamaz.", nameof(CreateUserViewModel.LastName));
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            return ServiceResult.Fail("E-posta adresi zorunludur.", nameof(CreateUserViewModel.Email));
        }

        if (!RoleNames.IsValid(role))
        {
            return ServiceResult.Fail("Geçersiz rol seçildi.", nameof(CreateUserViewModel.Role));
        }

        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            return ServiceResult.Fail(
                "Bu e-posta adresiyle kayıtlı bir kullanıcı zaten mevcut.",
                nameof(CreateUserViewModel.Email));
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = firstName,
            LastName = lastName,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync(ct);
            var (message, fieldName) = TranslateIdentityErrors(createResult.Errors);
            return ServiceResult.Fail(message, fieldName);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, role);
        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync(ct);
            var (message, fieldName) = TranslateIdentityErrors(roleResult.Errors);
            return ServiceResult.Fail(message, fieldName);
        }

        await transaction.CommitAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> AssignRoleAsync(
        string targetUserId,
        string newRole,
        string actingAdminUserId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(targetUserId))
        {
            return ServiceResult.Fail("Geçersiz kullanıcı bilgisi.");
        }

        var trimmedRole = (newRole ?? string.Empty).Trim();
        if (!RoleNames.IsValid(trimmedRole))
        {
            return ServiceResult.Fail("Geçersiz rol seçildi.");
        }

        if (string.Equals(targetUserId, actingAdminUserId, StringComparison.Ordinal)
            && !string.Equals(trimmedRole, RoleNames.Admin, StringComparison.Ordinal))
        {
            return ServiceResult.Fail("Kendi yönetici rolünüzü kaldıramazsınız.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);
        await _context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(7391003);", ct);

        var user = await _userManager.FindByIdAsync(targetUserId);
        if (user is null)
        {
            await transaction.RollbackAsync(ct);
            return ServiceResult.Fail("Kullanıcı bulunamadı.");
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (currentRoles.Count == 1 && string.Equals(currentRoles[0], trimmedRole, StringComparison.Ordinal))
        {
            await transaction.RollbackAsync(ct);
            return ServiceResult.Success();
        }

        var isCurrentlyAdmin = currentRoles.Contains(RoleNames.Admin, StringComparer.Ordinal);
        if (isCurrentlyAdmin
            && !string.Equals(trimmedRole, RoleNames.Admin, StringComparison.Ordinal)
            && user.IsActive)
        {
            var otherActiveAdmins = await CountActiveAdminsExcludingAsync(targetUserId, ct);
            if (otherActiveAdmins == 0)
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult.Fail("Sistemde en az bir aktif yönetici bulunmalıdır.");
            }
        }

        if (currentRoles.Count > 0)
        {
            var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!removeResult.Succeeded)
            {
                await transaction.RollbackAsync(ct);
                var (message, _) = TranslateIdentityErrors(removeResult.Errors);
                return ServiceResult.Fail(message);
            }
        }

        var addResult = await _userManager.AddToRoleAsync(user, trimmedRole);
        if (!addResult.Succeeded)
        {
            await transaction.RollbackAsync(ct);
            var (message, _) = TranslateIdentityErrors(addResult.Errors);
            return ServiceResult.Fail(message);
        }

        var stampResult = await _userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
        {
            await transaction.RollbackAsync(ct);
            var (message, _) = TranslateIdentityErrors(stampResult.Errors);
            return ServiceResult.Fail(message);
        }

        await transaction.CommitAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> SetUserActiveStatusAsync(
        string targetUserId,
        bool isActive,
        string actingAdminUserId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(targetUserId))
        {
            return ServiceResult.Fail("Geçersiz kullanıcı bilgisi.");
        }

        if (string.Equals(targetUserId, actingAdminUserId, StringComparison.Ordinal) && !isActive)
        {
            return ServiceResult.Fail("Kendi hesabınızı pasifleştiremezsiniz.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);
        await _context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(7391003);", ct);

        var user = await _userManager.FindByIdAsync(targetUserId);
        if (user is null)
        {
            await transaction.RollbackAsync(ct);
            return ServiceResult.Fail("Kullanıcı bulunamadı.");
        }

        if (!isActive && await _userManager.IsInRoleAsync(user, RoleNames.Admin))
        {
            var otherActiveAdmins = await CountActiveAdminsExcludingAsync(targetUserId, ct);
            if (otherActiveAdmins == 0)
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult.Fail("Sistemde en az bir aktif yönetici bulunmalıdır.");
            }
        }

        if (user.IsActive == isActive)
        {
            await transaction.RollbackAsync(ct);
            return ServiceResult.Success();
        }

        user.IsActive = isActive;
        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            await transaction.RollbackAsync(ct);
            var (message, _) = TranslateIdentityErrors(updateResult.Errors);
            return ServiceResult.Fail(message);
        }

        var stampResult = await _userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
        {
            await transaction.RollbackAsync(ct);
            var (message, _) = TranslateIdentityErrors(stampResult.Errors);
            return ServiceResult.Fail(message);
        }

        await transaction.CommitAsync(ct);
        return ServiceResult.Success();
    }

    private async Task<int> CountActiveAdminsExcludingAsync(string excludedUserId, CancellationToken ct)
    {
        return await (
            from user in _context.Users.AsNoTracking()
            join userRole in _context.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
            join role in _context.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            where user.IsActive
                  && user.Id != excludedUserId
                  && role.Name == RoleNames.Admin
            select user.Id
        ).Distinct().CountAsync(ct);
    }

    private static (string Message, string? FieldName) TranslateIdentityErrors(IEnumerable<IdentityError> errors)
    {
        var errorList = errors.ToList();
        if (errorList.Count == 0)
        {
            return ("İşlem sırasında beklenmeyen bir hata oluştu.", null);
        }

        var messages = new List<string>();
        string? fieldName = null;

        foreach (var error in errorList)
        {
            var (translated, field) = error.Code switch
            {
                "PasswordTooShort" => ("Parola en az 8 karakter olmalıdır.", nameof(CreateUserViewModel.Password)),
                "PasswordRequiresDigit" => ("Parola en az bir rakam içermelidir.", nameof(CreateUserViewModel.Password)),
                "PasswordRequiresUpper" => ("Parola en az bir büyük harf içermelidir.", nameof(CreateUserViewModel.Password)),
                "PasswordRequiresLower" => ("Parola en az bir küçük harf içermelidir.", nameof(CreateUserViewModel.Password)),
                "PasswordRequiresNonAlphanumeric" => ("Parola en az bir özel karakter içermelidir.", nameof(CreateUserViewModel.Password)),
                "PasswordRequiresUniqueChars" => ("Parola daha fazla benzersiz karakter içermelidir.", nameof(CreateUserViewModel.Password)),
                "DuplicateEmail" or "DuplicateUserName" => ("Bu e-posta adresiyle kayıtlı bir kullanıcı zaten mevcut.", nameof(CreateUserViewModel.Email)),
                "InvalidEmail" or "InvalidUserName" => ("Geçerli bir e-posta adresi giriniz.", nameof(CreateUserViewModel.Email)),
                _ => (string.IsNullOrWhiteSpace(error.Description) ? "İşlem tamamlanamadı." : error.Description, null)
            };

            if (!messages.Contains(translated, StringComparer.Ordinal))
            {
                messages.Add(translated);
            }

            fieldName ??= field;
        }

        return (string.Join(" ", messages), fieldName);
    }
}
