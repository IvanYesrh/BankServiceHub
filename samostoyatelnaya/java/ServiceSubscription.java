package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Подключение клиента к онлайн-сервису. */
public class ServiceSubscription {
    public enum Status { ПОДКЛЮЧЕНА, ПРИОСТАНОВЛЕНА, РАЗОРВАНА }

    private Status status;
    private LocalDate paidUntil;
    private LocalDate nextChargeAt;

    public ServiceSubscription() {
        this.status = Status.ПОДКЛЮЧЕНА;
    }

    /** Подключение: списание платы за первый месяц. */
    public void connect() {
        // структурная заглушка: реализация не входит в учебную модель
    }

    public void suspend() { this.status = Status.ПРИОСТАНОВЛЕНА; }
    public void resume() { this.status = Status.ПОДКЛЮЧЕНА; }

    /** Ежемесячное списание абонентской платы. */
    public BigDecimal charge() {
        // структурная заглушка: реализация не входит в учебную модель
        return BigDecimal.ZERO;
    }

    public Status getStatus() { return status; }
}
