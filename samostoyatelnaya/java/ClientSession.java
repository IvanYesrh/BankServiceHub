package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;
import java.net.Socket;

/** Сетевая сессия клиента: наблюдатель в паттерне Observer. */
public class ClientSession {
    private Socket socket;
    private User user;

    public ClientSession(Socket socket, User user) {
        this.socket = socket;
        this.user = user;
    }

    /** Обновление: получение push-уведомления от службы. */
    public void update() {
        // структурная заглушка: реализация не входит в учебную модель
    }

    public User getUser() { return user; }
}
