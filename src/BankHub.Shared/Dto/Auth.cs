namespace BankHub.Shared.Dto;

/// <summary>Запрос входа в систему.</summary>
public class LoginRequest
{
    public string Login { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

/// <summary>Результат успешного входа.</summary>
public class LoginResult
{
    public string Token { get; set; } = string.Empty;
    public UserDto User { get; set; } = new();
    public DateTime? PreviousLoginAt { get; set; }
}

/// <summary>Запрос регистрации клиента.</summary>
public class RegisterRequest
{
    public string Login { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public DateTime BirthDate { get; set; }
    public string Passport { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Address { get; set; }
}

/// <summary>Запрос смены пароля.</summary>
public class ChangePasswordRequest
{
    public string OldPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

/// <summary>Данные пользователя системы.</summary>
public class UserDto
{
    public int Id { get; set; }
    public string Login { get; set; } = string.Empty;
    public Role Role { get; set; }
    public string FullName { get; set; } = string.Empty;
    public UserStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public int? ClientId { get; set; }
}

/// <summary>Профиль клиента банка.</summary>
public class ClientDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Login { get; set; } = string.Empty;
    public string Passport { get; set; } = string.Empty;
    public DateTime BirthDate { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Address { get; set; }
    public DateTime CreatedAt { get; set; }
    public UserStatus Status { get; set; }

    /// <summary>Статус проверки клиента банком (расширение S16g).</summary>
    public ClientStatus Verification { get; set; }
}

/// <summary>Запрос изменения контактов клиента.</summary>
public class UpdateProfileRequest
{
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Address { get; set; }
}
