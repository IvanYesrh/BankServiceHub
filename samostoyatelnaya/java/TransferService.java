package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Сервис выполнения переводов. */
public class TransferService {
    private Repository repository;

    public TransferService(Repository repository) {
        this.repository = repository;
    }

    /** Проверка суммы, остатка и суточного лимита. */
    public boolean validate(Transfer transfer) {
        return false;
    }

    /** Исполнение перевода одной транзакцией. */
    public void execute(Transfer transfer) {
        // структурная заглушка: реализация не входит в учебную модель
    }
}
