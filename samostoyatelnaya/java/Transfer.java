package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Перевод другому клиенту (1 % от суммы, не менее 0,50 и не более 50,00 BYN). */
public class Transfer extends Operation {
    private String receiverAccount;
    private String comment;

    public Transfer(BigDecimal amount, String receiverAccount, String comment) {
        super(amount);
        this.receiverAccount = receiverAccount;
        this.comment = comment;
    }

    @Override
    public void execute() {
        // структурная заглушка: реализация не входит в учебную модель
    }

    /** Проверка суточного лимита и остатка на счёте. */
    public boolean checkLimits() {
        return false;
    }

    public String getReceiverAccount() { return receiverAccount; }
}
