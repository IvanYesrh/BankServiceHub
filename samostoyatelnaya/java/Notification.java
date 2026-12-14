package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Уведомление, отправленное клиенту. */
public class Notification {
    private String channel;
    private String text;
    private boolean read;

    public Notification(String channel, String text) {
        this.channel = channel;
        this.text = text;
        this.read = false;
    }

    public void markRead() { this.read = true; }

    public String getText() { return text; }
    public boolean isRead() { return read; }
}
