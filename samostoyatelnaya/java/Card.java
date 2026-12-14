package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Банковская карта клиента. */
public class Card {
    public enum Status { АКТИВНА, ЗАБЛОКИРОВАНА }

    private String numberMask;
    private String expiry;
    private Status status;

    public Card(String numberMask, String expiry) {
        this.numberMask = numberMask;
        this.expiry = expiry;
        this.status = Status.АКТИВНА;
    }

    public void block() { this.status = Status.ЗАБЛОКИРОВАНА; }
    public void unblock() { this.status = Status.АКТИВНА; }

    /** Раскрытие реквизитов (только подтверждённому клиенту). */
    public String reveal() {
        return numberMask;
    }
}
