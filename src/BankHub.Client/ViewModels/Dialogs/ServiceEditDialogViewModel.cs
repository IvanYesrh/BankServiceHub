using System.Globalization;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Диалог сервиса каталога (п. 10.6 и 10.7 ТЗ): создание нового сервиса или изменение
/// существующего — название, категория, плата, описание, требования и флажок «Активен».
/// </summary>
public sealed class ServiceEditDialogViewModel : DialogViewModel
{
    private const int MaxRequirementsLength = 300;

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ServiceDto? _service;
    private string _name = string.Empty;
    private string _description = string.Empty;
    private int _categoryIndex;
    private string _feeText = "0";
    private string _requirements = string.Empty;
    private bool _isActive = true;
    private string? _nameError;
    private string? _descriptionError;
    private string? _feeError;
    private string? _requirementsError;

    /// <summary>Создаёт диалог; null — новый сервис, иначе изменение переданного сервиса.</summary>
    public ServiceEditDialogViewModel(ServiceDto? service = null)
    {
        _service = service;
        if (service is null)
        {
            return;
        }

        _name = service.Name;
        _description = service.Description;
        _categoryIndex = Math.Max(0, Array.IndexOf(Constants.ServiceCategories, service.Category));
        _feeText = service.MonthlyFee.ToString("0.##", Ru);
        _requirements = service.Requirements ?? string.Empty;
        _isActive = service.IsActive;
    }

    /// <inheritdoc />
    public override string Title => _service is null ? "Новый сервис" : "Изменение сервиса";

    /// <inheritdoc />
    public override string ConfirmText => _service is null ? "Создать" : "Сохранить";

    /// <summary>Создаётся новый сервис (иначе изменение существующего).</summary>
    public bool IsCreate => _service is null;

    /// <summary>Категории каталога (п. 8.6 ТЗ).</summary>
    public IReadOnlyList<string> Categories { get; } = Constants.ServiceCategories;

    /// <summary>Созданный или изменённый сервис — заполняется после успешного вызова.</summary>
    public ServiceDto? Result { get; private set; }

    /// <summary>Название сервиса.</summary>
    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value ?? string.Empty);
    }

    /// <summary>Описание сервиса.</summary>
    public string Description
    {
        get => _description;
        set => SetProperty(ref _description, value ?? string.Empty);
    }

    /// <summary>Индекс категории в <see cref="Categories"/>.</summary>
    public int CategoryIndex
    {
        get => _categoryIndex;
        set => SetProperty(ref _categoryIndex, value);
    }

    /// <summary>Плата в BYN за месяц строкой: разбор и проверка при сохранении.</summary>
    public string FeeText
    {
        get => _feeText;
        set => SetProperty(ref _feeText, value ?? string.Empty);
    }

    /// <summary>Требования к подключению (необязательно, до 300 символов).</summary>
    public string Requirements
    {
        get => _requirements;
        set => SetProperty(ref _requirements, value ?? string.Empty);
    }

    /// <summary>Сервис показывается в каталоге клиента.</summary>
    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
    }

    /// <summary>Ошибка под полем названия.</summary>
    public string? NameError
    {
        get => _nameError;
        private set
        {
            if (SetProperty(ref _nameError, value))
            {
                OnPropertyChanged(nameof(HasNameError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем названия.</summary>
    public bool HasNameError => !string.IsNullOrEmpty(_nameError);

    /// <summary>Ошибка под полем описания.</summary>
    public string? DescriptionError
    {
        get => _descriptionError;
        private set
        {
            if (SetProperty(ref _descriptionError, value))
            {
                OnPropertyChanged(nameof(HasDescriptionError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем описания.</summary>
    public bool HasDescriptionError => !string.IsNullOrEmpty(_descriptionError);

    /// <summary>Ошибка под полем платы.</summary>
    public string? FeeError
    {
        get => _feeError;
        private set
        {
            if (SetProperty(ref _feeError, value))
            {
                OnPropertyChanged(nameof(HasFeeError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем платы.</summary>
    public bool HasFeeError => !string.IsNullOrEmpty(_feeError);

    /// <summary>Ошибка под полем требований.</summary>
    public string? RequirementsError
    {
        get => _requirementsError;
        private set
        {
            if (SetProperty(ref _requirementsError, value))
            {
                OnPropertyChanged(nameof(HasRequirementsError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем требований.</summary>
    public bool HasRequirementsError => !string.IsNullOrEmpty(_requirementsError);

    /// <summary>
    /// Проверяет поля теми же Validators, что сервер, и вызывает services.save
    /// (Id = 0 — создание). Ошибку сервера (CONFLICT «Сервис с таким названием уже существует»)
    /// в плашку окна переводит DialogHostViewModel.
    /// </summary>
    public override async Task<bool> ConfirmAsync()
    {
        var parsed = MoneyConverter.Instance.ConvertBack(_feeText, typeof(decimal), null, CultureInfo.InvariantCulture);
        var fee = parsed is decimal value ? value : 0m;

        var nameError = Validators.ServiceName(_name);
        var descriptionError = Validators.ServiceDescription(_description);
        var feeError = parsed is decimal ? Validators.MonthlyFee(fee) : "Введите плату (0 — бесплатно)";
        var requirementsError = _requirements.Trim().Length > MaxRequirementsLength
            ? $"Требования не длиннее {MaxRequirementsLength} символов"
            : null;

        NameError = nameError;
        DescriptionError = descriptionError;
        FeeError = feeError;
        RequirementsError = requirementsError;
        if (nameError is not null || descriptionError is not null || feeError is not null || requirementsError is not null)
        {
            return false;
        }

        Result = await AppState.Api.ServicesSaveAsync(new ServiceEditRequest
        {
            Id = _service?.Id ?? 0,
            Name = _name.Trim(),
            Description = _description.Trim(),
            Category = Constants.ServiceCategories[Math.Clamp(_categoryIndex, 0, Constants.ServiceCategories.Length - 1)],
            MonthlyFee = fee,
            Requirements = _requirements.Trim().Length == 0 ? null : _requirements.Trim(),
            IsActive = _isActive
        });
        return true;
    }
}
