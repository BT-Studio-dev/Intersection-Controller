package intersection.controller;

import java.awt.AlphaComposite;
import java.awt.BorderLayout;
import java.awt.Color;
import java.awt.Dimension;
import java.awt.FlowLayout;
import java.awt.Font;
import java.awt.Graphics;
import java.awt.Graphics2D;
import java.awt.Point;
import java.awt.RenderingHints;
import java.awt.event.ActionEvent;
import java.awt.event.KeyEvent;
import java.awt.event.MouseAdapter;
import java.awt.event.MouseEvent;
import java.awt.event.MouseWheelEvent;
import java.awt.geom.Point2D;
import javax.swing.AbstractAction;
import javax.swing.ActionMap;
import javax.swing.BorderFactory;
import javax.swing.InputMap;
import javax.swing.JButton;
import javax.swing.JComponent;
import javax.swing.JLabel;
import javax.swing.JPanel;
import javax.swing.KeyStroke;
import javax.swing.Timer;

/** Interactive game screen and its keyboard/mouse controls. */
public final class GamePanel extends JPanel {
    public interface Listener {
        void exitToLevels();
    }

    private final LevelCatalog.LevelInfo level;
    private final TrzMap.MapData map;
    private final ScoreStore scores;
    private final Listener listener;
    private final JLabel deliveredLabel = new JLabel();
    private final JLabel timeLabel = new JLabel();
    private final JLabel crashesLabel = new JLabel();
    private final JButton pauseButton = Ui.button("Pause");
    private final Timer timer;
    private GameSimulation simulation;
    private GameRenderer renderer;
    private GameRenderer.Viewport viewport;
    private GameSurface surface;
    private long previousNanos;
    private boolean scoreSubmitted;
    private int bestScore;

    public GamePanel(LevelCatalog.LevelInfo level, TrzMap.MapData map, ScoreStore scores, Listener listener) {
        super(new BorderLayout());
        this.level = level;
        this.map = map;
        this.scores = scores;
        this.listener = listener;
        this.bestScore = scores.best(level);
        setBackground(Ui.PANEL);
        buildSimulation();
        add(createHeader(), BorderLayout.NORTH);
        surface = new GameSurface();
        add(surface, BorderLayout.CENTER);
        JLabel help = new JLabel("Click a light: red / green   •   1: E/W   2: N/S   •   Space: pause   "
                + "•   F: fit map   •   Drag: pan   •   Wheel: zoom   •   R: restart");
        help.setBorder(BorderFactory.createEmptyBorder(8, 14, 9, 14));
        help.setFont(new Font(Font.SANS_SERIF, Font.PLAIN, 12));
        help.setForeground(Ui.MUTED);
        add(help, BorderLayout.SOUTH);
        installKeys();
        timer = new Timer(33, event -> tick());
    }

    private JPanel createHeader() {
        JPanel header = new JPanel(new BorderLayout(10, 0));
        header.setBackground(Ui.PANEL);
        header.setBorder(BorderFactory.createMatteBorder(0, 0, 1, 0, Ui.LINE));
        header.setPreferredSize(new Dimension(100, 108));

        JPanel titlePanel = new JPanel(new BorderLayout());
        titlePanel.setOpaque(false);
        titlePanel.setBorder(BorderFactory.createEmptyBorder(10, 15, 8, 5));
        JLabel title = new JLabel(level.title());
        title.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 17));
        title.setForeground(Ui.INK);
        JLabel subtitle = new JLabel("Keep traffic moving · Three crashes end the shift");
        subtitle.setFont(new Font(Font.SANS_SERIF, Font.PLAIN, 11));
        subtitle.setForeground(Ui.MUTED);
        titlePanel.add(title, BorderLayout.NORTH);
        titlePanel.add(subtitle, BorderLayout.SOUTH);

        JPanel stats = new JPanel(new FlowLayout(FlowLayout.RIGHT, 22, 13));
        stats.setOpaque(false);
        stats.setBorder(BorderFactory.createEmptyBorder(0, 10, 0, 15));
        deliveredLabel.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 15));
        timeLabel.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 15));
        crashesLabel.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 15));
        stats.add(deliveredLabel);
        stats.add(timeLabel);
        stats.add(crashesLabel);
        JPanel topRow = new JPanel(new BorderLayout());
        topRow.setOpaque(false);
        topRow.add(titlePanel, BorderLayout.WEST);
        topRow.add(stats, BorderLayout.EAST);
        header.add(topRow, BorderLayout.CENTER);

        JPanel buttons = new JPanel(new FlowLayout(FlowLayout.RIGHT, 6, 4));
        buttons.setOpaque(false);
        buttons.setBorder(BorderFactory.createEmptyBorder(0, 8, 3, 8));
        JButton eastWest = Ui.button("E/W lights");
        JButton northSouth = Ui.button("N/S lights");
        JButton restart = Ui.button("Restart");
        JButton levels = Ui.button("Levels");
        eastWest.addActionListener(event -> simulation.toggleGroup(0));
        northSouth.addActionListener(event -> simulation.toggleGroup(1));
        pauseButton.addActionListener(event -> simulation.togglePause());
        restart.addActionListener(event -> restart());
        levels.addActionListener(event -> {
            stop();
            listener.exitToLevels();
        });
        buttons.add(eastWest);
        buttons.add(northSouth);
        buttons.add(pauseButton);
        buttons.add(restart);
        buttons.add(levels);
        header.add(buttons, BorderLayout.SOUTH);
        return header;
    }

    private void buildSimulation() {
        simulation = new GameSimulation(level, map);
        renderer = new GameRenderer(simulation);
        viewport = new GameRenderer.Viewport(map.bounds);
        scoreSubmitted = false;
        bestScore = scores.best(level);
        updateLabels();
    }

    public void restart() {
        buildSimulation();
        if (surface != null) {
            surface.repaint();
        }
        previousNanos = System.nanoTime();
    }

    public void start() {
        previousNanos = System.nanoTime();
        timer.start();
        surface.requestFocusInWindow();
    }

    public void stop() {
        timer.stop();
    }

    private void tick() {
        long now = System.nanoTime();
        double delta = (now - previousNanos) / 1_000_000_000.0;
        previousNanos = now;
        simulation.update(delta);
        if (simulation.state() == GameSimulation.State.FINISHED && !scoreSubmitted) {
            scoreSubmitted = true;
            scores.submit(level, simulation.delivered());
            bestScore = Math.max(bestScore, simulation.delivered());
        }
        updateLabels();
        surface.repaint();
    }

    private void updateLabels() {
        deliveredLabel.setText("Cleared  " + simulation.delivered());
        deliveredLabel.setForeground(Ui.GREEN_DARK);
        timeLabel.setText("Time  " + Ui.time(simulation.remaining()));
        timeLabel.setForeground(Ui.INK);
        crashesLabel.setText("Crashes  " + simulation.crashes() + " / " + GameSimulation.MAX_CRASHES);
        crashesLabel.setForeground(simulation.crashes() == 0 ? Ui.INK : new Color(190, 55, 42));
        pauseButton.setText(simulation.state() == GameSimulation.State.PAUSED ? "Resume" : "Pause");
    }

    private void installKeys() {
        InputMap input = getInputMap(JComponent.WHEN_IN_FOCUSED_WINDOW);
        ActionMap actions = getActionMap();
        bind(input, actions, KeyEvent.VK_SPACE, "pause", new AbstractAction() {
            @Override public void actionPerformed(ActionEvent event) {
                simulation.togglePause();
            }
        });
        bind(input, actions, KeyEvent.VK_R, "restart", new AbstractAction() {
            @Override public void actionPerformed(ActionEvent event) {
                restart();
            }
        });
        bind(input, actions, KeyEvent.VK_ESCAPE, "levels", new AbstractAction() {
            @Override public void actionPerformed(ActionEvent event) {
                stop();
                listener.exitToLevels();
            }
        });
        bind(input, actions, KeyEvent.VK_1, "eastwest", new AbstractAction() {
            @Override public void actionPerformed(ActionEvent event) {
                simulation.toggleGroup(0);
            }
        });
        bind(input, actions, KeyEvent.VK_2, "northsouth", new AbstractAction() {
            @Override public void actionPerformed(ActionEvent event) {
                simulation.toggleGroup(1);
            }
        });
        bind(input, actions, KeyEvent.VK_F, "fit", new AbstractAction() {
            @Override public void actionPerformed(ActionEvent event) {
                viewport.reset();
            }
        });
    }

    private static void bind(InputMap input, ActionMap actions, int key, String name, AbstractAction action) {
        input.put(KeyStroke.getKeyStroke(key, 0), name);
        actions.put(name, action);
    }

    private final class GameSurface extends JPanel {
        private Point dragStart;
        private Point previousDrag;
        private boolean dragged;

        private GameSurface() {
            setBackground(new Color(223, 235, 211));
            MouseAdapter mouse = new MouseAdapter() {
                @Override public void mousePressed(MouseEvent event) {
                    dragStart = event.getPoint();
                    previousDrag = event.getPoint();
                    dragged = false;
                }

                @Override public void mouseDragged(MouseEvent event) {
                    if (previousDrag == null) {
                        return;
                    }
                    int dx = event.getX() - previousDrag.x;
                    int dy = event.getY() - previousDrag.y;
                    if (Math.abs(event.getX() - dragStart.x) + Math.abs(event.getY() - dragStart.y) > 4) {
                        dragged = true;
                    }
                    if (dragged) {
                        viewport.pan(dx, dy);
                        repaint();
                    }
                    previousDrag = event.getPoint();
                }

                @Override public void mouseReleased(MouseEvent event) {
                    if (!dragged) {
                        clickSignal(event.getPoint());
                    }
                    dragStart = null;
                    previousDrag = null;
                }

                @Override public void mouseWheelMoved(MouseWheelEvent event) {
                    viewport.zoom(Math.exp(-event.getWheelRotation() * 0.14));
                    repaint();
                }
            };
            addMouseListener(mouse);
            addMouseMotionListener(mouse);
            addMouseWheelListener(mouse);
        }

        private void clickSignal(Point point) {
            GameSimulation.Signal nearest = null;
            double nearestDistance = 22;
            for (GameSimulation.Signal signal : simulation.signals()) {
                Point2D.Double screen = GameRenderer.signalScreenPosition(viewport, signal);
                double distance = screen.distance(point.x, point.y);
                if (distance < nearestDistance) {
                    nearest = signal;
                    nearestDistance = distance;
                }
            }
            if (nearest != null) {
                simulation.toggleSignal(nearest.id);
                repaint();
            }
        }

        @Override protected void paintComponent(Graphics graphics) {
            super.paintComponent(graphics);
            Graphics2D g = (Graphics2D) graphics.create();
            viewport.resize(getWidth(), getHeight());
            renderer.render(g, getWidth(), getHeight(), viewport);
            if (simulation.state() != GameSimulation.State.RUNNING) {
                drawOverlay(g);
            }
            g.dispose();
        }

        private void drawOverlay(Graphics2D graphics) {
            graphics.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, 0.64f));
            graphics.setColor(new Color(20, 31, 28));
            graphics.fillRect(0, 0, getWidth(), getHeight());
            graphics.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, 1f));
            graphics.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_ON);
            boolean paused = simulation.state() == GameSimulation.State.PAUSED;
            String heading = paused ? "PAUSED" : simulation.failed() ? "SHIFT FAILED" : "SHIFT COMPLETE";
            String subheading = paused ? "Press Space to keep the traffic moving"
                    : simulation.failed() ? "Three collisions ended this shift" : "Three minutes of traffic control complete";
            int centerX = getWidth() / 2;
            int y = getHeight() / 2 - 55;
            graphics.setColor(Color.WHITE);
            graphics.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 34));
            drawCentered(graphics, heading, centerX, y);
            graphics.setFont(new Font(Font.SANS_SERIF, Font.PLAIN, 15));
            drawCentered(graphics, subheading, centerX, y + 34);
            if (!paused) {
                graphics.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 23));
                drawCentered(graphics, simulation.delivered() + " vehicles cleared  ·  Best " + bestScore, centerX, y + 86);
            }
            graphics.setFont(new Font(Font.SANS_SERIF, Font.PLAIN, 14));
            drawCentered(graphics, "R: restart    ·    Esc: choose another map", centerX, y + 128);
        }

        private void drawCentered(Graphics2D graphics, String text, int centerX, int y) {
            int width = graphics.getFontMetrics().stringWidth(text);
            graphics.drawString(text, centerX - width / 2, y);
        }
    }
}
