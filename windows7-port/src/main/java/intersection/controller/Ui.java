package intersection.controller;

import java.awt.Color;
import java.awt.Cursor;
import java.awt.Font;
import javax.swing.BorderFactory;
import javax.swing.JButton;

final class Ui {
    static final Color INK = new Color(35, 52, 48);
    static final Color MUTED = new Color(91, 110, 102);
    static final Color GREEN = new Color(36, 132, 91);
    static final Color GREEN_DARK = new Color(27, 105, 73);
    static final Color PANEL = new Color(248, 250, 246);
    static final Color LINE = new Color(210, 220, 211);

    private Ui() {
    }

    static JButton button(String text) {
        JButton button = new JButton(text);
        button.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 12));
        button.setForeground(INK);
        button.setBackground(Color.WHITE);
        button.setBorder(BorderFactory.createCompoundBorder(BorderFactory.createLineBorder(LINE),
                BorderFactory.createEmptyBorder(7, 12, 7, 12)));
        button.setFocusPainted(false);
        button.setCursor(Cursor.getPredefinedCursor(Cursor.HAND_CURSOR));
        return button;
    }

    static void makePrimary(JButton button) {
        button.setBackground(GREEN);
        button.setForeground(Color.WHITE);
        button.setBorder(BorderFactory.createCompoundBorder(BorderFactory.createLineBorder(GREEN_DARK),
                BorderFactory.createEmptyBorder(7, 12, 7, 12)));
    }

    static String time(double seconds) {
        int total = (int) Math.ceil(Math.max(0, seconds));
        return String.format("%d:%02d", total / 60, total % 60);
    }
}
