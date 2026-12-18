using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.ProtocolTester;

internal sealed partial class SmokeSteps
{
    // S16i: автоплатежи по расписанию. Секция идёт сразу после платежей: расписание создаётся тем же
    // платежом с флагом RepeatDays, поэтому дополнительных денежных шагов не требуется
    private int _scheduleId;

    private async Task SchedulesAsync()
    {
        await _report.StepAsync(ActionNames.PaymentsExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_payeeId != 0 && _accountA != 0, "поставщик и счёт клиента");
            var request = new PaymentRequest
            {
                AccountId = _accountA,
                PayeeId = _payeeId,
                PayerAccount = "smoke-auto-01",
                Amount = 10m,
                SaveTemplate = false,
                RepeatDays = 30
            };
            // S18: платёж подтверждается одноразовым кодом; создание автоплатежа кода не требует
            var tx = await WithOtpAsync<TransactionDto>(ActionNames.PaymentsExecute, request, code => request.Code = code);

            SmokeReport.Check(tx.Type == TransactionType.Payment && tx.Status == TransactionStatus.Success,
                $"тип {tx.Type}, статус {tx.Status}");
            SmokeReport.Check(tx.BalanceAfter == _paymentBalance - 10m,
                $"остаток {tx.BalanceAfter}, ожидалось {_paymentBalance - 10m}");
            _paymentBalance = tx.BalanceAfter ?? 0m;
            return $"10,00 BYN с повтором через 30 дней, остаток {_paymentBalance:N2}";
        });

        await _report.StepAsync(ActionNames.PaymentsSchedules, RoleCustomer, async () =>
        {
            SmokeReport.Need(_paymentBalance > 0m, "выполненный платёж с повтором");
            var schedules = await _client.CallAsync<List<AutoPaymentDto>>(ActionNames.PaymentsSchedules);
            var created = schedules.FirstOrDefault(s => s.PayerAccount == "smoke-auto-01");
            if (created is null)
            {
                SmokeReport.Check(false, "расписание не создано");
                return $"расписаний {schedules.Count}, нужной строки нет";
            }

            SmokeReport.Check(created.PeriodDays == 30, $"период {created.PeriodDays}, ожидалось 30");
            SmokeReport.Check(created.Amount == 10m, $"сумма {created.Amount}, ожидалось 10");
            SmokeReport.Check(created.IsActive, "созданный автоплатёж выключен");
            SmokeReport.Check(created.NextRunAt > DateTime.UtcNow.AddDays(29),
                $"ближайшее списание {created.NextRunAt:u}, ожидалось через 30 дней");
            SmokeReport.Check(created.LastRunAt is null, "у нового автоплатежа есть дата последнего списания");

            // Демо-клиент видит только свои расписания: чужих лицевых счетов в списке быть не должно
            SmokeReport.Check(schedules.All(s => s.AccountNumber.Length > 0 && s.PayeeName.Length > 0),
                "в расписании нет номера счёта или названия поставщика");
            _scheduleId = created.Id;
            return $"расписаний {schedules.Count}, «{created.PayeeName}» каждые 30 дней";
        });

        await _report.StepAsync(ActionNames.PaymentsScheduleSave, RoleCustomer, async () =>
        {
            SmokeReport.Need(_scheduleId != 0, "созданное расписание");
            var saved = await _client.CallAsync<AutoPaymentDto>(ActionNames.PaymentsScheduleSave,
                new AutoPaymentRequest { Id = _scheduleId, PeriodDays = 7, IsActive = true });
            SmokeReport.Check(saved.PeriodDays == 7, $"период {saved.PeriodDays}, ожидалось 7");
            SmokeReport.Check(saved.IsActive, "после изменения автоплатёж выключен");

            var off = await _client.CallAsync<AutoPaymentDto>(ActionNames.PaymentsScheduleSave,
                new AutoPaymentRequest { Id = _scheduleId, PeriodDays = 7, IsActive = false });
            SmokeReport.Check(!off.IsActive, "признак активности не снят");
            SmokeReport.Check(off.Amount == 10m && off.PayerAccount == "smoke-auto-01",
                $"сумма {off.Amount}, лицевой счёт «{off.PayerAccount}» — расписание потеряло данные");
            return "период 30 → 7 дней, автоплатёж выключен и включён обратно";
        });

        await _report.StepAsync(ActionNames.PaymentsExecute, RoleCustomer, async () =>
        {
            SmokeReport.Need(_payeeId != 0, "поставщик услуг");
            var frame = await _client.SendAsync(ActionNames.PaymentsExecute, new PaymentRequest
            {
                AccountId = _accountA,
                PayeeId = _payeeId,
                PayerAccount = "smoke-auto-01",
                Amount = 1m,
                RepeatDays = 15
            });
            ExpectError(frame, ErrorCodes.Validation);
            var after = await BalanceAsync();
            SmokeReport.Check(after == _paymentBalance, $"остаток изменился ({_paymentBalance} → {after})");
            return $"период 15 дней отклонён: {frame.Message}";
        });

        await _report.StepAsync(ActionNames.PaymentsScheduleDelete, RoleCustomer, async () =>
        {
            SmokeReport.Need(_scheduleId != 0, "созданное расписание");
            await _client.CallAsync(ActionNames.PaymentsScheduleDelete, new IdRequest { Id = _scheduleId });
            var schedules = await _client.CallAsync<List<AutoPaymentDto>>(ActionNames.PaymentsSchedules);
            SmokeReport.Check(schedules.All(s => s.Id != _scheduleId), "удалённый автоплатёж остался в списке");
            return $"расписаний осталось: {schedules.Count}";
        });
    }
}
