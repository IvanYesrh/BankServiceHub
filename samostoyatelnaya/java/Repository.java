package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Слой доступа к данным: единственная точка обращения к хранилищу. */
public class Repository {
    public Account findAccount(String accountNo) {
        // структурная заглушка: реализация не входит в учебную модель
        return null;
    }

    public void saveOperation(Operation operation) {
        // структурная заглушка: реализация не входит в учебную модель
    }

    public void saveApplication(Application application) {
        // структурная заглушка: реализация не входит в учебную модель
    }

    public void saveTransfer(Transfer transfer) {
        // структурная заглушка: реализация не входит в учебную модель
    }

    public List<Application> findQueue() {
        return new ArrayList<>();
    }
}
