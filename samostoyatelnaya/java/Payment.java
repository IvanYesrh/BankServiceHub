package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Платёж контрагенту (по аналогии с переводом наследует Operation). */
public class Payment extends Operation {
    private String payeeId;
    private String personalAccount;

    public Payment(BigDecimal amount, String payeeId, String personalAccount) {
        super(amount);
        this.payeeId = payeeId;
        this.personalAccount = personalAccount;
    }

    @Override
    public void execute() {
        // структурная заглушка: реализация не входит в учебную модель
    }
}
