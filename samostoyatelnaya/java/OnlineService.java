package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Онлайн-сервис из каталога банка. */
public class OnlineService {
    private String name;
    private BigDecimal monthlyFee;
    private boolean active;

    public OnlineService(String name, BigDecimal monthlyFee) {
        this.name = name;
        this.monthlyFee = monthlyFee;
        this.active = true;
    }

    /** Расчёт абонентской платы за период. */
    public BigDecimal calculateCharge() {
        return monthlyFee;
    }

    public void activate() { this.active = true; }

    public String getName() { return name; }
    public BigDecimal getMonthlyFee() { return monthlyFee; }
}
