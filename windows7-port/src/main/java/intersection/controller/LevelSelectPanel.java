package intersection.controller;

import java.awt.BorderLayout;
import java.awt.Color;
import java.awt.Dimension;
import java.awt.FlowLayout;
import java.awt.Font;
import java.awt.GridLayout;
import java.awt.Image;
import java.awt.image.BufferedImage;
import java.io.IOException;
import java.io.InputStream;
import java.util.HashMap;
import java.util.Map;
import javax.imageio.ImageIO;
import javax.swing.BorderFactory;
import javax.swing.ImageIcon;
import javax.swing.JButton;
import javax.swing.JLabel;
import javax.swing.JPanel;
import javax.swing.SwingConstants;

/** Level browser using the preview atlases supplied with the original game. */
public final class LevelSelectPanel extends JPanel {
    public interface Listener {
        void startLevel(LevelCatalog.LevelInfo level);
    }

    private final LevelCatalog catalog;
    private final ScoreStore scores;
    private final Listener listener;
    private final JPanel cards = new JPanel(new GridLayout(3, 4, 12, 12));
    private final JPanel categoryBar = new JPanel(new FlowLayout(FlowLayout.CENTER, 8, 8));
    private final Map<String, BufferedImage> atlases = new HashMap<String, BufferedImage>();
    private String category;

    public LevelSelectPanel(LevelCatalog catalog, ScoreStore scores, Listener listener) throws IOException {
        super(new BorderLayout());
        this.catalog = catalog;
        this.scores = scores;
        this.listener = listener;
        this.category = catalog.categories().get(0);
        setBackground(Ui.PANEL);
        add(createHeader(), BorderLayout.NORTH);
        cards.setOpaque(false);
        cards.setBorder(BorderFactory.createEmptyBorder(10, 18, 12, 18));
        add(cards, BorderLayout.CENTER);
        JLabel footer = new JLabel("Offline desktop compatibility edition · Original maps and preview art · No ads or account");
        footer.setHorizontalAlignment(SwingConstants.CENTER);
        footer.setForeground(Ui.MUTED);
        footer.setFont(new Font(Font.SANS_SERIF, Font.PLAIN, 12));
        footer.setBorder(BorderFactory.createEmptyBorder(4, 10, 10, 10));
        add(footer, BorderLayout.SOUTH);
        reload();
    }

    private JPanel createHeader() {
        JPanel container = new JPanel(new BorderLayout());
        container.setOpaque(false);
        JPanel heading = new JPanel(new BorderLayout());
        heading.setOpaque(false);
        heading.setBorder(BorderFactory.createEmptyBorder(18, 20, 4, 20));
        JLabel title = new JLabel("INTERSECTION CONTROLLER");
        title.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 27));
        title.setForeground(Ui.INK);
        JLabel edition = new JLabel("WINDOWS 7 DESKTOP EDITION");
        edition.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 12));
        edition.setForeground(Ui.GREEN);
        JPanel titles = new JPanel(new BorderLayout());
        titles.setOpaque(false);
        titles.add(title, BorderLayout.NORTH);
        titles.add(edition, BorderLayout.SOUTH);
        heading.add(titles, BorderLayout.WEST);
        JLabel instruction = new JLabel("Choose a map. Control the lights. Clear as many vehicles as you can in 3 minutes.");
        instruction.setForeground(Ui.MUTED);
        instruction.setFont(new Font(Font.SANS_SERIF, Font.PLAIN, 13));
        heading.add(instruction, BorderLayout.EAST);
        container.add(heading, BorderLayout.NORTH);
        categoryBar.setOpaque(false);
        container.add(categoryBar, BorderLayout.SOUTH);
        return container;
    }

    private void reload() {
        categoryBar.removeAll();
        for (String id : catalog.categories()) {
            java.util.List<LevelCatalog.LevelInfo> levels = catalog.levelsFor(id);
            if (levels.isEmpty()) {
                continue;
            }
            JButton button = Ui.button(levels.get(0).categoryTitle);
            if (id.equals(category)) {
                Ui.makePrimary(button);
            }
            button.addActionListener(event -> {
                category = id;
                reload();
            });
            categoryBar.add(button);
        }
        cards.removeAll();
        for (LevelCatalog.LevelInfo level : catalog.levelsFor(category)) {
            cards.add(createCard(level));
        }
        categoryBar.revalidate();
        categoryBar.repaint();
        cards.revalidate();
        cards.repaint();
    }

    private JButton createCard(LevelCatalog.LevelInfo level) {
        JButton card = new JButton();
        card.setLayout(new BorderLayout(4, 4));
        card.setBackground(Color.WHITE);
        card.setBorder(BorderFactory.createCompoundBorder(BorderFactory.createLineBorder(Ui.LINE),
                BorderFactory.createEmptyBorder(8, 8, 8, 8)));
        card.setFocusPainted(false);
        card.setCursor(new java.awt.Cursor(java.awt.Cursor.HAND_CURSOR));
        card.setPreferredSize(new Dimension(170, 185));
        card.setToolTipText(level.mapResource);
        JLabel title = new JLabel(level.title(), SwingConstants.CENTER);
        title.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 13));
        title.setForeground(Ui.INK);
        card.add(title, BorderLayout.NORTH);
        try {
            BufferedImage atlas = atlas(level);
            int tileX = level.previewTile % 4;
            int tileY = level.previewTile / 4;
            BufferedImage tile = atlas.getSubimage(tileX * 128, tileY * 128, 128, 128);
            JLabel preview = new JLabel(new ImageIcon(tile.getScaledInstance(128, 128, Image.SCALE_SMOOTH)));
            preview.setHorizontalAlignment(SwingConstants.CENTER);
            card.add(preview, BorderLayout.CENTER);
        } catch (IOException ignored) {
            JLabel unavailable = new JLabel("Map " + (level.previewTile + 1), SwingConstants.CENTER);
            card.add(unavailable, BorderLayout.CENTER);
        }
        int best = scores.best(level);
        JLabel score = new JLabel(best == 0 ? "Not played yet" : "Best: " + best + " cleared", SwingConstants.CENTER);
        score.setForeground(best == 0 ? Ui.MUTED : Ui.GREEN_DARK);
        score.setFont(new Font(Font.SANS_SERIF, Font.PLAIN, 12));
        card.add(score, BorderLayout.SOUTH);
        card.addActionListener(event -> listener.startLevel(level));
        return card;
    }

    private BufferedImage atlas(LevelCatalog.LevelInfo level) throws IOException {
        BufferedImage cached = atlases.get(level.previewResource);
        if (cached != null) {
            return cached;
        }
        InputStream input = LevelSelectPanel.class.getResourceAsStream(level.previewPath());
        if (input == null) {
            throw new IOException("Missing preview " + level.previewPath());
        }
        BufferedImage loaded;
        try (InputStream closeable = input) {
            loaded = ImageIO.read(closeable);
        }
        if (loaded == null) {
            throw new IOException("Invalid preview " + level.previewPath());
        }
        atlases.put(level.previewResource, loaded);
        return loaded;
    }

    public void refreshScores() {
        reload();
    }
}
