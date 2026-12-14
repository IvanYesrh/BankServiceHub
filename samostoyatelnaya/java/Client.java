package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Карточка клиента банка. */
public class Client {
    private String fullName;
    private String passportNo;
    private String phone;
    private String email;
    private boolean verified;

    public Client(String fullName, String passportNo) {
        this.fullName = fullName;
        this.passportNo = passportNo;
        this.verified = false;
    }

    /** Регистрация: создание карточки и учётной записи. */
    public void register() {
        // структурная заглушка: реализация не входит в учебную модель
    }

    public void updateContacts(String phone, String email) {
        this.phone = phone;
        this.email = email;
        // структурная заглушка: реализация не входит в учебную модель
    }

    public String getFullName() { return fullName; }
    public boolean isVerified() { return verified; }
}
