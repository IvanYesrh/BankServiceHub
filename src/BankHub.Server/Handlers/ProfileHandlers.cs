using BankHub.Server.Data;
using BankHub.Server.Data.Entities;
using BankHub.Server.Net;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;
using Microsoft.EntityFrameworkCore;

namespace BankHub.Server.Handlers;

/// <summary>Профиль клиента: profile.get, profile.update (только роль Customer).</summary>
public sealed class ProfileHandlers : IHandlerGroup
{
    private readonly ServerServices _s;

    /// <summary>Создаёт группу обработчиков.</summary>
    public ProfileHandlers(ServerServices s)
    {
        _s = s;
    }

    /// <summary>Регистрирует действия группы.</summary>
    public void Register(Dispatcher d)
    {
        d.Register(ActionNames.ProfileGet, [Role.Customer], GetAsync);
        d.Register(ActionNames.ProfileUpdate, [Role.Customer], UpdateAsync);
    }

    /// <summary>Преобразует клиента (с загруженным User) в DTO; используется и в clients.get.</summary>
    internal static ClientDto ToClientDto(Client client)
    {
        return new ClientDto
        {
            Id = client.Id,
            UserId = client.UserId,
            FullName = client.User.FullName,
            Login = client.User.Login,
            Passport = client.Passport,
            BirthDate = client.BirthDate,
            Phone = client.Phone,
            Email = client.Email,
            Address = client.Address,
            CreatedAt = client.CreatedAt,
            Status = client.User.Status,
            Verification = client.Verification
        };
    }

    private async Task<object?> GetAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        await using var db = _s.NewDb();
        var client = await LoadClientAsync(db, session);
        return ToClientDto(client);
    }

    private async Task<object?> UpdateAsync(RequestContext ctx)
    {
        var session = ctx.RequireSession();
        var request = ctx.Payload<UpdateProfileRequest>();
        ThrowFirst(
            Validators.Phone(request.Phone),
            Validators.Email(request.Email),
            Validators.Address(request.Address));

        await using var db = _s.NewDb();
        var client = await LoadClientAsync(db, session);
        await EnsurePhoneFreeAsync(db, client.Id, request.Phone);

        client.Phone = request.Phone;
        client.Email = request.Email;
        client.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Телефон могли занять между проверкой и сохранением
            await using var check = _s.NewDb();
            await EnsurePhoneFreeAsync(check, client.Id, request.Phone);
            throw;
        }

        await _s.Audit.WriteAsync(ctx, AuditActions.ProfileUpdate, "Client", client.Id.ToString(), "Обновлены контактные данные");
        return ToClientDto(client);
    }

    private static async Task<Client> LoadClientAsync(BankDbContext db, Session session)
    {
        var clientId = session.ClientId
                       ?? throw new ApiException(ErrorCodes.Forbidden, "Профиль клиента недоступен");
        return await db.Clients.Include(c => c.User).FirstOrDefaultAsync(c => c.Id == clientId)
               ?? throw new ApiException(ErrorCodes.NotFound, "Профиль клиента не найден");
    }

    private static async Task EnsurePhoneFreeAsync(BankDbContext db, int clientId, string phone)
    {
        if (await db.Clients.AnyAsync(c => c.Phone == phone && c.Id != clientId))
        {
            throw new ApiException(ErrorCodes.Conflict, "Телефон уже используется");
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
