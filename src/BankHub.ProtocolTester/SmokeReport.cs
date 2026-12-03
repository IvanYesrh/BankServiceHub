using System.Reflection;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

/// <summary>Результаты smoke-сценария: печатает строки таблиц по мере выполнения и итог по всем действиям протокола.</summary>
internal sealed class SmokeReport
{
    private const string ResultOk = "OK";
    private const string ResultFail = "FAIL";
    private const string ResultSkip = "SKIP";
    private const int ActionWidth = 38;
    private const int RoleWidth = 11;
    private const int ResultWidth = 9;

    // Полный список действий берётся из ActionNames, чтобы не дублировать имена
    private static readonly string[] AllActions = typeof(ActionNames)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.IsLiteral && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!)
        .ToArray();

    private readonly List<Row> _rows = [];
    private int _section;

    /// <summary>true — сеть оборвалась, дальнейшие шаги не выполняются.</summary>
    public bool IsAborted { get; private set; }

    /// <summary>Причина прерывания сценария.</summary>
    public string AbortReason { get; private set; } = string.Empty;

    /// <summary>Создаёт исключение «проверка не прошла» (строка FAIL).</summary>
    public static StepException Fail(string message)
    {
        return new StepException(message, false);
    }

    /// <summary>Создаёт исключение «шаг пропущен» (строка SKIP).</summary>
    public static StepException Skip(string message)
    {
        return new StepException(message, true);
    }

    /// <summary>Если условие ложно — шаг получает FAIL с сообщением.</summary>
    public static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw Fail(message);
        }
    }

    /// <summary>Если данных от предыдущих шагов нет — шаг пропускается (SKIP), а не падает ложно.</summary>
    public static void Need(bool condition, string what)
    {
        if (!condition)
        {
            throw Skip($"нет данных: {what}");
        }
    }

    /// <summary>Начинает новую таблицу и печатает её заголовок.</summary>
    public void BeginSection(string title, string c1, string c2, string c3, string c4)
    {
        _section++;
        Console.WriteLine();
        Console.WriteLine(title);
        Console.WriteLine($"{c1.PadRight(ActionWidth)}{c2.PadRight(RoleWidth)}{c3.PadRight(ResultWidth)}{c4}");
        Console.WriteLine(new string('-', ActionWidth + RoleWidth + ResultWidth + 30));
    }

    /// <summary>Выполняет шаг, фиксирует результат и сразу печатает строку таблицы.</summary>
    public async Task StepAsync(string action, string role, Func<Task<string?>> body)
    {
        if (IsAborted)
        {
            return;
        }

        string result;
        string note;
        try
        {
            note = await body() ?? string.Empty;
            result = ResultOk;
        }
        catch (StepException ex)
        {
            result = ex.IsSkip ? ResultSkip : ResultFail;
            note = ex.Message;
        }
        catch (ApiException ex) when (ex.Code is ErrorCodes.NetworkError or ErrorCodes.NetworkTimeout)
        {
            result = ResultFail;
            note = ex.Message;
            IsAborted = true;
            AbortReason = ex.Message;
        }
        catch (ApiException ex)
        {
            result = ResultFail;
            note = $"получено {ex.Code}: {ex.Message}";
        }
        catch (Exception ex)
        {
            result = ResultFail;
            note = $"{ex.GetType().Name}: {ex.Message}";
        }

        _rows.Add(new Row(_section, action, result));
        PrintRow(action, role, result, note);
    }

    /// <summary>Печатает итог и возвращает true, если все действия и все проверки доступа прошли.</summary>
    public bool PrintSummary()
    {
        var actionRows = _rows.Where(r => r.Section == 1).ToList();
        var accessRows = _rows.Where(r => r.Section == 2).ToList();
        var ok = 0;
        List<string> failed = [];
        List<string> skipped = [];
        List<string> notRun = [];
        foreach (var action in AllActions)
        {
            var rows = actionRows.Where(r => r.Action == action).ToList();
            if (rows.Count == 0)
            {
                notRun.Add(action);
            }
            else if (rows.Any(r => r.Result == ResultFail))
            {
                failed.Add(action);
            }
            else if (rows.Any(r => r.Result == ResultSkip))
            {
                skipped.Add(action);
            }
            else
            {
                ok++;
            }
        }

        var accessOk = accessRows.Count(r => r.Result == ResultOk);
        Console.WriteLine();
        if (IsAborted)
        {
            Console.WriteLine($"Сценарий прерван: {AbortReason}");
        }

        Console.WriteLine($"Итого: действий OK {ok} из {AllActions.Length}, FAIL {failed.Count}, пропущено {skipped.Count}, "
            + $"не выполнено {notRun.Count}; проверок доступа OK {accessOk} из {accessRows.Count}");
        PrintList("FAIL", failed);
        PrintList("Пропущено", skipped);
        PrintList("Не выполнено", notRun);

        var success = !IsAborted && ok == AllActions.Length && accessRows.Count > 0 && accessOk == accessRows.Count;
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = success ? ConsoleColor.Green : ConsoleColor.Red;
        Console.WriteLine(success ? "SMOKE: OK" : "SMOKE: FAIL");
        Console.ForegroundColor = previous;
        return success;
    }

    private static void PrintList(string title, List<string> items)
    {
        if (items.Count > 0)
        {
            Console.WriteLine($"  {title}: {string.Join(", ", items)}");
        }
    }

    private static void PrintRow(string action, string role, string result, string note)
    {
        Console.Write(action.PadRight(ActionWidth));
        Console.Write(role.PadRight(RoleWidth));
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = result switch
        {
            ResultOk => ConsoleColor.Green,
            ResultFail => ConsoleColor.Red,
            _ => ConsoleColor.Yellow
        };
        Console.Write(result.PadRight(ResultWidth));
        Console.ForegroundColor = previous;
        Console.WriteLine(note);
    }

    private sealed record Row(int Section, string Action, string Result);

    /// <summary>Исключение шага: проверка не прошла (FAIL) или шаг пропущен (SKIP).</summary>
    internal sealed class StepException : Exception
    {
        /// <summary>Создаёт исключение с текстом для столбца «Примечание».</summary>
        public StepException(string message, bool isSkip) : base(message)
        {
            IsSkip = isSkip;
        }

        /// <summary>true — пропуск, false — ошибка проверки.</summary>
        public bool IsSkip { get; }
    }
}
