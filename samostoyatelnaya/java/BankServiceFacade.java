package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Фасад: единая точка доступа клиентов к сервисам системы (паттерн Facade). */
public class BankServiceFacade {
    private TransferService transferService;
    private ApplicationService applicationService;
    private NotificationService notificationService;

    public BankServiceFacade(TransferService transferService,
                             ApplicationService applicationService,
                             NotificationService notificationService) {
        this.transferService = transferService;
        this.applicationService = applicationService;
        this.notificationService = notificationService;
    }

    public User login(String login, String password) {
        // структурная заглушка: реализация не входит в учебную модель
        return null;
    }

    public String executeTransfer(String receiverAccount, BigDecimal amount, String comment) {
        // структурная заглушка: реализация не входит в учебную модель
        return null;
    }

    public Application createApplication(String clientLogin, String serviceType) {
        // структурная заглушка: реализация не входит в учебную модель
        return null;
    }

    public String decideApplication(long applicationId, boolean approve, String operator) {
        // структурная заглушка: реализация не входит в учебную модель
        return null;
    }

    public TransferService getTransferService() { return transferService; }
    public ApplicationService getApplicationService() { return applicationService; }
    public NotificationService getNotificationService() { return notificationService; }
}
