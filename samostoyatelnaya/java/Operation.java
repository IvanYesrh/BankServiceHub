package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Базовый класс банковской операции. */
public abstract class Operation {
    public enum Status { СОЗДАНА, ОЖИДАЕТ_ПОДТВЕРЖДЕНИЯ, ИСПОЛНЕНА, ОТКЛОНЕНА, ОТМЕНЕНА }

    protected BigDecimal amount;
    protected BigDecimal commission;
    protected Status status;
    protected Instant createdAt;

    protected Operation(BigDecimal amount) {
        this.amount = amount;
        this.commission = BigDecimal.ZERO;
        this.status = Status.СОЗДАНА;
        this.createdAt = Instant.now();
    }

    /** Исполнение операции; порядок задаётся подклассами. */
    public abstract void execute();

    public void confirm() { this.status = Status.ИСПОЛНЕНА; }

    public void cancel() { this.status = Status.ОТМЕНЕНА; }

    public Status getStatus() { return status; }
    public BigDecimal getAmount() { return amount; }
    public BigDecimal getCommission() { return commission; }
}
