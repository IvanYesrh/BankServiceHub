using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Logging;
using BankHub.Server.Net;
using BankHub.Server.Services;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>Аутентификация: auth.login, auth.register, auth.logout, auth.changePassword.</summary>
public sealed class AuthHandlers : IHandlerGroup
{
    /// <summary>Бесплатные сервисы, которые подключаются каждому новому клиенту автоматически.</summary>
    private static readonly string[] BaseServiceNames = [ServiceNames.InternetBanking, ServiceNames.Push];

    private const string BaseCurrency = "BYN";
    private const string ReplacedReason = "Выполнен вход с другого устройства";

    private static readonly Role[] AllRoles = [Role.Customer, Role.Operator, Role.Administrator];

    private readonly ServerServices _s;

    /// <summary>Создаёт группу обработчиков.</summary>
    public AuthHandlers(ServerServices s)
    {
        _s = s;
    }

    /// <summary>Регистрирует действия группы; вход и регистрация доступны анониму.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.AuthLogin, null, LoginAsync);
        d.Register(ActionNames.AuthRegister, null, RegisterAsync);
        d.Register(ActionNames.AuthLogout, AllRoles, LogoutAsync);
        d.Register(ActionNames.AuthChangePassword, AllRoles, ChangePasswordAsync);
    }

    /// <summary>Преобразует пользователя в DTO (для auth.login, auth.register и последующих групп).</summary>
    internal static UserDto ToUserDto(User user, int? clientId)
    {
        return new UserDto
        {
            Id = user.Id,
            Login = user.Login,
            Role = user.Role,
            FullName = user.FullName,
            Status = user.Status,
            CreatedAt = user.CreatedAt,
            LastLoginAt = user.LastLoginAt,
            ClientId = clientId
        };
    }

    private async Task<object?> LoginAsync(RequestContext ctx)
    {
        var request = ctx.Payload<LoginRequest>();
        ThrowFirst(
            Validators.Login(request.Login),
            string.IsNullOrEmpty(request.Password) ? "Введите пароль" : null);

        await using var db = _s.NewDb();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Login == request.Login);
        if (user is null)
        {
            await WriteFailureAsync(ctx, null, request.Login, "Пользователь не найден");
            throw new ApiException(ErrorCodes.InvalidCredentials, "Неверный логин или пароль");
        }

        var now = DateTime.UtcNow;
        if (user.Status == UserStatus.Blocked)
        {
            await WriteFailureAsync(ctx, user.Id, user.Login, "Учётная запись заблокирована");
            throw new ApiException(ErrorCodes.AccountBlocked, "Учётная запись заблокирована. Обратитесь в банк");
        }

        if (user.LockedUntil is { } lockedUntil && lockedUntil > now)
        {
            var minutes = Math.Max(1, (int)Math.Ceiling((lockedUntil - now).TotalMinutes));
            await WriteFailureAsync(ctx, user.Id, user.Login, "Вход временно заблокирован");
            throw new ApiException(ErrorCodes.AccountLocked, $"Вход временно заблокирован. Повторите через {minutes} мин.");
        }

        if (!PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw await OnWrongPasswordAsync(ctx, db, user);
        }

        var previousLoginAt = user.LastLoginAt;
        user.FailedAttempts = 0;
        user.LockedUntil = null;
        user.LastLoginAt = now;
        await db.SaveChangesAsync();

        int? clientId = null;
        if (user.Role == Role.Customer)
        {
            clientId = await db.Clients.Where(c => c.UserId == user.Id).Select(c => (int?)c.Id).FirstOrDefaultAsync();

            // «Интернет-банкинг» — базовый сервис: без него вход в клиентское приложение невозможен (S17)
            var internetBanking = clientId is { } id
                                  && await db.ClientServices.AsNoTracking().AnyAsync(cs => cs.ClientId == id
                                      && cs.Status == ClientServiceStatus.Active
                                      && cs.Service.Name == ServiceNames.InternetBanking);
            if (!internetBanking)
            {
                await WriteFailureAsync(ctx, user.Id, user.Login, "Не подключён сервис «Интернет-банкинг»");
                throw new ApiException(ErrorCodes.ServiceNotActive,
                    "Доступ к интернет-банкингу закрыт: услуга «Интернет-банкинг» не подключена или приостановлена. "
                    + "Обратитесь в банк.");
            }
        }

        // Сессия на этом же соединении заменяется без push, сессия на другом устройстве получает session.terminated
        var existing = _s.Sessions.GetByUserId(user.Id);
        if (existing is not null && !ReferenceEquals(existing.Connection, ctx.Connection))
        {
            await _s.Sessions.TerminateAsync(existing, ReplacedReason, AuditActions.SessionReplaced);
        }

        var session = _s.Sessions.Create(user.Id, user.Login, user.Role, user.FullName, clientId, ctx.Connection);
        await _s.Audit.WriteAsync(user.Id, user.Login, AuditActions.LoginSuccess, "User", user.Id.ToString(),
            $"Роль {user.Role}", AuditResult.Success, ctx.Ip);

        return new LoginResult
        {
            Token = session.Token,
            User = ToUserDto(user, clientId),
            PreviousLoginAt = previousLoginAt
        };
    }

    // Возвращает исключение, которое вызывающий код должен выбросить (после сохранения счётчика попыток)
    private async Task<ApiException> OnWrongPasswordAsync(RequestContext ctx, BankDbContext db, User user)
    {
        var security = _s.Settings.Security;
        user.FailedAttempts++;

        if (user.FailedAttempts >= security.MaxFailedAttempts)
        {
            user.LockedUntil = DateTime.UtcNow.AddMinutes(security.LockMinutes);
            user.FailedAttempts = 0;
            await db.SaveChangesAsync();
            await _s.Audit.WriteAsync(user.Id, user.Login, AuditActions.LoginLocked, "User", user.Id.ToString(),
                $"Вход заблокирован на {security.LockMinutes} мин.", AuditResult.Failure, ctx.Ip);
            return new ApiException(ErrorCodes.AccountLocked,
                $"Вход временно заблокирован. Повторите через {security.LockMinutes} мин.");
        }

        var attemptsLeft = security.MaxFailedAttempts - user.FailedAttempts;
        await db.SaveChangesAsync();
        await WriteFailureAsync(ctx, user.Id, user.Login, "Неверный пароль");
        return new ApiException(ErrorCodes.InvalidCredentials,
            $"Неверный логин или пароль. Осталось попыток: {attemptsLeft}");
    }

    private Task WriteFailureAsync(RequestContext ctx, int? userId, string login, string details)
    {
        return _s.Audit.WriteAsync(userId, login, AuditActions.LoginFailed, "User", userId?.ToString(),
            details, AuditResult.Failure, ctx.Ip);
    }

    private async Task<object?> RegisterAsync(RequestContext ctx)
    {
        var request = ctx.Payload<RegisterRequest>();
        ThrowFirst(
            Validators.Login(request.Login),
            Validators.Password(request.Password),
            Validators.FullName(request.FullName),
            Validators.BirthDate(request.BirthDate),
            Validators.Passport(request.Passport),
            Validators.Phone(request.Phone),
            Validators.Email(request.Email),
            Validators.Address(request.Address));

        await using var db = _s.NewDb();
        await EnsureUniqueAsync(db, request.Login, request.Passport, request.Phone);

        var now = DateTime.UtcNow;
        var user = new User
        {
            Login = request.Login,
            PasswordHash = PasswordHasher.Hash(request.Password),
            Role = Role.Customer,
            Status = UserStatus.Active,
            FullName = request.FullName.Trim(),
            CreatedAt = now
        };
        var client = new Client
        {
            Passport = request.Passport,
            BirthDate = request.BirthDate.Date,
            Phone = request.Phone,
            Email = request.Email,
            Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim(),
            CreatedAt = now,
            // Новый клиент непроверенный: денежные операции откроются после clients.verify (S16g)
            Verification = ClientStatus.Pending
        };
        user.Client = client;

        client.Accounts.Add(new Account
        {
            Number = await AccountNumberGenerator.GenerateAsync(db),
            Currency = BaseCurrency,
            Balance = 0m,
            DailyLimit = _s.Settings.Limits.DefaultDailyLimitByn,
            OpenedAt = now
        });

        var baseServices = await db.Services.Where(s => BaseServiceNames.Contains(s.Name)).ToListAsync();
        foreach (var service in baseServices)
        {
            client.ClientServices.Add(new ClientService
            {
                ServiceId = service.Id,
                Status = ClientServiceStatus.Active,
                ConnectedAt = now
            });
        }

        if (baseServices.Count < BaseServiceNames.Length)
        {
            Log.Warn($"Базовые сервисы найдены не полностью ({baseServices.Count} из {BaseServiceNames.Length}): "
                     + $"новому клиенту {user.Login} подключены не все");
        }

        user.Notifications.Add(new Notification
        {
            Type = NotificationType.System,
            Title = "Добро пожаловать в BankServiceHub!",
            Message = "Профиль создан: открыт счёт в BYN, подключены «Интернет-банкинг» и «Push-уведомления». "
                      + "Переводы станут доступны после проверки данных сотрудником банка.",
            IsRead = false,
            CreatedAt = now
        });

        db.Users.Add(user);
        try
        {
            // Один SaveChanges — одна транзакция БД
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Параллельная регистрация с теми же данными: определяем, какое именно поле занято
            await using var check = _s.NewDb();
            await EnsureUniqueAsync(check, request.Login, request.Passport, request.Phone);
            throw;
        }

        await _s.Audit.WriteAsync(user.Id, user.Login, AuditActions.Register, "User", user.Id.ToString(),
            "Регистрация клиента", AuditResult.Success, ctx.Ip);
        return ToUserDto(user, client.Id);
    }

    private static async Task EnsureUniqueAsync(BankDbContext db, string login, string passport, string phone)
    {
        if (await db.Users.AnyAsync(u => u.Login == login))
        {
            throw new ApiException(ErrorCodes.Conflict, "Логин уже занят");
        }

        if (await db.Clients.AnyAsync(c => c.Passport == passport))
        {
            throw new ApiException(ErrorCodes.Conflict, "Клиент с таким паспортом уже зарегистрирован");
        }

        if (await db.Clients.AnyAsync(c => c.Phone == phone))
        {
            throw new ApiException(ErrorCodes.Conflict, "Телефон уже используется");
        }
    }

    private async Task<object?> LogoutAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        // После Remove соединение не имеет сессии, поэтому DISCONNECT при закрытии не пишется
        _s.Sessions.Remove(session);
        await _s.Audit.WriteAsync(ctx, AuditActions.Logout, "User", session.UserId.ToString());
        return null;
    }

    private async Task<object?> ChangePasswordAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var request = ctx.Payload<ChangePasswordRequest>();

        await using var db = _s.NewDb();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == session.UserId)
                   ?? throw new ApiException(ErrorCodes.NotFound, "Пользователь не найден");

        if (string.IsNullOrEmpty(request.OldPassword) || !PasswordHasher.Verify(request.OldPassword, user.PasswordHash))
        {
            await _s.Audit.WriteAsync(ctx, AuditActions.PasswordChange, "User", user.Id.ToString(),
                "Неверный текущий пароль", AuditResult.Failure);
            throw new ApiException(ErrorCodes.InvalidCredentials, "Неверный текущий пароль");
        }

        ThrowFirst(
            Validators.Password(request.NewPassword),
            request.NewPassword == request.OldPassword ? "Новый пароль должен отличаться от текущего" : null);

        user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
        await db.SaveChangesAsync();
        await _s.Audit.WriteAsync(ctx, AuditActions.PasswordChange, "User", user.Id.ToString());
        return null;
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
