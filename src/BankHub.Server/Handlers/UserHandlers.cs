using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>
/// Управление пользователями (только Administrator): users.list, users.create, users.update,
/// users.setBlocked, users.resetPassword. Первая часть partial: список, создание, изменение.
/// </summary>
public sealed partial class UserHandlers : IHandlerGroup
{
    private const string RoleChangedReason = "Ваша роль изменена. Войдите заново";

    private static readonly Role[] AdminOnly = [Role.Administrator];

    private readonly ServerServices _s;

    /// <summary>Создаёт группу обработчиков.</summary>
    public UserHandlers(ServerServices s)
    {
        _s = s;
    }

    /// <summary>Регистрирует действия группы (все — только для роли Administrator).</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.UsersList, AdminOnly, ListAsync);
        d.Register(ActionNames.UsersCreate, AdminOnly, CreateAsync);
        d.Register(ActionNames.UsersUpdate, AdminOnly, UpdateAsync);
        d.Register(ActionNames.UsersSetBlocked, AdminOnly, SetBlockedAsync);
        d.Register(ActionNames.UsersResetPassword, AdminOnly, ResetPasswordAsync);
    }

    private async Task<object?> ListAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        var query = ctx.Payload<UsersQuery>();
        query.Normalize();

        await using var db = _s.NewDb();
        var users = db.Users.AsNoTracking();

        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            users = users.Where(u => u.Login.Contains(search) || u.FullName.Contains(search));
        }

        if (query.Role is { } role)
        {
            users = users.Where(u => u.Role == role);
        }

        if (query.Status is { } status)
        {
            users = users.Where(u => u.Status == status);
        }

        var total = await users.CountAsync();
        var skip = (int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue);
        var items = await users
            .OrderBy(u => u.Login)
            .ThenBy(u => u.Id)
            .Skip(skip)
            .Take(query.PageSize)
            .Select(u => new UserDto
            {
                Id = u.Id,
                Login = u.Login,
                Role = u.Role,
                FullName = u.FullName,
                Status = u.Status,
                CreatedAt = u.CreatedAt,
                LastLoginAt = u.LastLoginAt,
                ClientId = u.Client != null ? (int?)u.Client.Id : null
            })
            .ToListAsync();

        return new PagedResult<UserDto>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    private async Task<object?> CreateAsync(RequestContext ctx)
    {
        ctx.RequireSession();
        var request = ctx.Payload<CreateUserRequest>();
        ThrowFirst(
            Validators.Login(request.Login),
            Validators.Password(request.Password),
            Validators.FullName(request.FullName),
            StaffRoleError(request.Role));

        await using var db = _s.NewDb();
        await EnsureLoginFreeAsync(db, request.Login);

        var user = new User
        {
            Login = request.Login,
            PasswordHash = PasswordHasher.Hash(request.Password),
            Role = request.Role,
            Status = UserStatus.Active,
            FullName = request.FullName.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Параллельное создание с тем же логином: отдаём точное CONFLICT-сообщение
            await using var check = _s.NewDb();
            await EnsureLoginFreeAsync(check, request.Login);
            throw;
        }

        await _s.Audit.WriteAsync(ctx, AuditActions.UserCreate, "User", user.Id.ToString(),
            $"Сотрудник {user.Login} ({user.FullName}), роль {user.Role}");
        return AuthHandlers.ToUserDto(user, null);
    }

    private async Task<object?> UpdateAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var request = ctx.Payload<UpdateUserRequest>();
        ThrowFirst(
            Validators.FullName(request.FullName),
            StaffRoleError(request.Role));

        await using var db = _s.NewDb();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == request.Id)
                   ?? throw new ApiException(ErrorCodes.NotFound, "Пользователь не найден");

        if (user.Role == Role.Customer)
        {
            throw new ApiException(ErrorCodes.Forbidden, "Изменять можно только сотрудников");
        }

        if (user.Id == session.UserId && user.Role != request.Role)
        {
            throw new ApiException(ErrorCodes.Forbidden, "Нельзя менять свою роль");
        }

        var changes = new List<string>();
        var fullName = request.FullName.Trim();
        if (user.FullName != fullName)
        {
            changes.Add($"ФИО «{user.FullName}» → «{fullName}»");
            user.FullName = fullName;
        }

        var roleChanged = user.Role != request.Role;
        if (roleChanged)
        {
            changes.Add($"роль {user.Role} → {request.Role}");
            user.Role = request.Role;
        }

        if (changes.Count == 0)
        {
            return AuthHandlers.ToUserDto(user, null);
        }

        await db.SaveChangesAsync();

        // Роль в сессии не меняется на лету, поэтому при смене роли сессия завершается (аудит USER_UPDATE один)
        if (roleChanged)
        {
            await _s.Sessions.TerminateUserAsync(user.Id, RoleChangedReason, null);
        }

        await _s.Audit.WriteAsync(ctx, AuditActions.UserUpdate, "User", user.Id.ToString(),
            $"{user.Login}: {string.Join("; ", changes)}");
        return AuthHandlers.ToUserDto(user, null);
    }

    // Создавать и назначать можно только роли сотрудников
    private static string? StaffRoleError(Role role)
    {
        return role is Role.Operator or Role.Administrator
            ? null
            : "Роль: Оператор или Администратор";
    }

    private static async Task EnsureLoginFreeAsync(BankDbContext db, string login)
    {
        if (await db.Users.AnyAsync(u => u.Login == login))
        {
            throw new ApiException(ErrorCodes.Conflict, "Логин уже занят");
        }
    }

    // Первая ошибка валидации превращается в VALIDATION
    private static void ThrowFirst(params string?[] errors)
    {
        var error = errors.FirstOrDefault(e => e is not null);
        if (error is not null)
        {
            throw new ApiException(ErrorCodes.Validation, error);
        }
    }
}
