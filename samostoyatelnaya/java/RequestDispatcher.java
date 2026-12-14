package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Диспетчер сетевых запросов: разбирает кадр и вызывает фасад. */
public class RequestDispatcher {
    private BankServiceFacade facade;

    public RequestDispatcher(BankServiceFacade facade) {
        this.facade = facade;
    }

    /** Обработка входящего кадра (JSON) и формирование ответа. */
    public String dispatch(String requestJson) {
        // структурная заглушка: реализация не входит в учебную модель
        return null;
    }
}
