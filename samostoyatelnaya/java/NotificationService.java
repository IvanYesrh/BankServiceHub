package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Служба уведомлений: субъект в паттерне Observer. */
public class NotificationService {
    private List<ClientSession> observers = new ArrayList<>();

    public void attach(ClientSession session) { observers.add(session); }
    public void detach(ClientSession session) { observers.remove(session); }

    /** Рассылка события всем подписанным сессиям. */
    public void notify(String event, String payload) {
        for (ClientSession session : observers) {
            session.update();
        }
    }

    public List<ClientSession> getObservers() { return observers; }
}
