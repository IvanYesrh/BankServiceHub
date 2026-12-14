package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Расчётный счёт клиента. */
public class Account {
    private String accountNo;
    private String currency;
    private BigDecimal balance;
    private BigDecimal dailyLimit;
    private long rowVersion;

    public Account(String accountNo, String currency) {
        this.accountNo = accountNo;
        this.currency = currency;
        this.balance = BigDecimal.ZERO;
        this.dailyLimit = new BigDecimal("5000.00");
    }

    public BigDecimal getBalance() { return balance; }

    /** Списание со счёта (в рабочей версии — с проверкой остатка). */
    public void debit(BigDecimal amount) {
        // структурная заглушка: реализация не входит в учебную модель
    }

    /** Зачисление на счёт. */
    public void credit(BigDecimal amount) {
        // структурная заглушка: реализация не входит в учебную модель
    }

    public void applyLimit(BigDecimal limit) { this.dailyLimit = limit; }

    public String getAccountNo() { return accountNo; }
    public BigDecimal getDailyLimit() { return dailyLimit; }
    public long getRowVersion() { return rowVersion; }
}
