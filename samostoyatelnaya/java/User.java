package bank.service;

import java.math.BigDecimal;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.ArrayList;

/** Учётная запись пользователя системы. */
public class User {
    public enum Role { CLIENT, OPERATOR, ADMIN }

    private String login;
    private String passwordHash;
    private Role role;
    private String status;

    public User(String login, String passwordHash, Role role) {
        this.login = login;
        this.passwordHash = passwordHash;
        this.role = role;
        this.status = "ACTIVE";
    }

    /** Проверка учётных данных; в рабочей версии — хеширование и сравнение. */
    public User authenticate() {
        // структурная заглушка: реализация не входит в учебную модель
        return null;
    }

    public void changePassword(String oldPassword, String newPassword) {
        // структурная заглушка: реализация не входит в учебную модель
    }

    public boolean hasRole(Role r) {
        return role == r;
    }

    public String getLogin() { return login; }
    public Role getRole() { return role; }
}
