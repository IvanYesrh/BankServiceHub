package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Запись журнала аудита. */
public class AuditRecord {
    private String action;
    private String ip;
    private String result;
    private Instant createdAt;

    public AuditRecord(String action, String ip, String result) {
        this.action = action;
        this.ip = ip;
        this.result = result;
        this.createdAt = Instant.now();
    }

    public String getAction() { return action; }
    public Instant getCreatedAt() { return createdAt; }
}
