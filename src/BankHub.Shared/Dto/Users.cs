namespace BankHub.Shared.Dto;

/// <summary>Запрос списка пользователей (администратор).</summary>
public class UsersQuery : PageRequest
{
    public string? Search { get; set; }
    public Role? Role { get; set; }
    public UserStatus? Status { get; set; }
}

/// <summary>Запрос создания сотрудника (роль Operator или Administrator).</summary>
public class CreateUserRequest
{
    public string Login { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public Role Role { get; set; }
}

/// <summary>Запрос изменения сотрудника.</summary>
public class UpdateUserRequest
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public Role Role { get; set; }
}

/// <summary>Запрос сброса пароля пользователя.</summary>
public class ResetPasswordRequest
{
    public int Id { get; set; }
    public string NewPassword { get; set; } = string.Empty;
}
