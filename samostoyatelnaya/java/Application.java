package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Заявка на подключение сервиса (или другого изменения). */
public class Application {
    public enum Status { НОВАЯ, НА_РАССМОТРЕНИИ, ОДОБРЕНА, ОТКЛОНЕНА, ОТОЗВАНА, ОБРАБОТАНА }

    private String type;
    private Status status;
    private String comment;
    private String decidedBy;

    public Application(String type) {
        this.type = type;
        this.status = Status.НОВАЯ;
    }

    /** Взятие заявки в работу оператором. */
    public void takeInReview(String operator) {
        this.status = Status.НА_РАССМОТРЕНИИ;
        // структурная заглушка: реализация не входит в учебную модель
    }

    public void approve(String operator) {
        this.status = Status.ОДОБРЕНА;
        this.decidedBy = operator;
    }

    public void reject(String operator, String reason) {
        this.status = Status.ОТКЛОНЕНА;
        this.decidedBy = operator;
        this.comment = reason;
    }

    public void cancel() { this.status = Status.ОТОЗВАНА; }

    public Status getStatus() { return status; }
    public String getType() { return type; }
}
