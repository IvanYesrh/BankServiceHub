package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Клиентское приложение: интерфейс и модуль сетевого протокола. */
public class ClientApp {
    private String serverHost;
    private int serverPort;
    private String sessionToken;
    private String currentPage;

    public ClientApp(String serverHost, int serverPort) {
        this.serverHost = serverHost;
        this.serverPort = serverPort;
    }

    /** Установление TCP-соединения с сервером (порт 5050). */
    public void connect() {
        // структурная заглушка: реализация не входит в учебную модель
    }

    /** Отправка кадра: 4 байта длины + JSON, ожидание ответа. */
    public String sendRequest(String requestJson) {
        // структурная заглушка: реализация не входит в учебную модель
        return null;
    }

    /** Обработка входящего push-кадра от сервера. */
    public void handlePush(String pushJson) {
        // структурная заглушка: реализация не входит в учебную модель
    }

    public void showPage(String page) { this.currentPage = page; }

    public String getSessionToken() { return sessionToken; }
    public String getCurrentPage() { return currentPage; }
}
