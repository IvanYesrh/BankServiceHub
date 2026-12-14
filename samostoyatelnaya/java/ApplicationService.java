package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Сервис обработки заявок. */
public class ApplicationService {
    private Repository repository;

    public ApplicationService(Repository repository) {
        this.repository = repository;
    }

    public Application create(String clientLogin, String serviceType) {
        // структурная заглушка: реализация не входит в учебную модель
        return null;
    }

    public void decide(long applicationId, boolean approve, String operator) {
        // структурная заглушка: реализация не входит в учебную модель
    }

    public void cancel(long applicationId) {
        // структурная заглушка: реализация не входит в учебную модель
    }

    public List<Application> queue() {
        return repository.findQueue();
    }
}
