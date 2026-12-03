package intersection.controller;

import java.awt.CardLayout;
import java.awt.Cursor;
import java.awt.Dimension;
import java.io.IOException;
import javax.swing.JFrame;
import javax.swing.JOptionPane;
import javax.swing.JPanel;

/** Main desktop window. */
public final class GameFrame extends JFrame {
    private final JPanel content = new JPanel(new CardLayout());
    private final LevelCatalog catalog;
    private final ScoreStore scores = new ScoreStore();
    private final LevelSelectPanel levelSelect;
    private GamePanel game;

    public GameFrame() throws IOException {
        super("Intersection Controller — Windows 7 Desktop Edition");
        catalog = new LevelCatalog();
        levelSelect = new LevelSelectPanel(catalog, scores, this::startLevel);
        setDefaultCloseOperation(JFrame.EXIT_ON_CLOSE);
        setMinimumSize(new Dimension(1050, 720));
        setSize(1280, 860);
        setLocationRelativeTo(null);
        content.add(levelSelect, "levels");
        setContentPane(content);
    }

    private void startLevel(LevelCatalog.LevelInfo level) {
        setCursor(Cursor.getPredefinedCursor(Cursor.WAIT_CURSOR));
        try {
            TrzMap.MapData map = TrzMap.load(level.resourcePath());
            if (game != null) {
                game.stop();
                content.remove(game);
            }
            game = new GamePanel(level, map, scores, this::exitToLevels);
            content.add(game, "game");
            CardLayout layout = (CardLayout) content.getLayout();
            layout.show(content, "game");
            game.start();
        } catch (IOException error) {
            JOptionPane.showMessageDialog(this, "Could not load this map:\n" + error.getMessage(),
                    "Map loading error", JOptionPane.ERROR_MESSAGE);
        } finally {
            setCursor(Cursor.getDefaultCursor());
        }
    }

    private void exitToLevels() {
        CardLayout layout = (CardLayout) content.getLayout();
        layout.show(content, "levels");
        levelSelect.refreshScores();
        if (game != null) {
            content.remove(game);
            game = null;
        }
    }
}
