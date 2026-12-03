package intersection.controller;

import java.awt.AlphaComposite;
import java.awt.Color;
import java.awt.Font;
import java.awt.Graphics2D;
import java.awt.RenderingHints;
import java.awt.image.BufferedImage;
import java.io.File;
import javax.imageio.ImageIO;
import javax.swing.SwingUtilities;
import javax.swing.UIManager;

/** Java 8 entry point for the Windows 7 desktop compatibility edition. */
public final class IntersectionController {
    private IntersectionController() {
    }

    public static void main(String[] args) {
        System.setProperty("sun.java2d.d3d", "false");
        System.setProperty("sun.java2d.opengl", "false");
        System.setProperty("awt.useSystemAAFontSettings", "on");
        System.setProperty("swing.aatext", "true");
        try {
            if (args.length > 0 && "--verify".equals(args[0])) {
                System.setProperty("java.awt.headless", "true");
                SmokeTest.run();
                return;
            }
            if (args.length > 0 && "--screenshot".equals(args[0])) {
                System.setProperty("java.awt.headless", "true");
                File output = args.length > 1 ? new File(args[1]) : new File("intersection-controller.png");
                int level = args.length > 2 ? Integer.parseInt(args[2]) : 0;
                screenshot(output, level);
                return;
            }
            if (args.length != 0) {
                System.err.println("Usage: java -jar IntersectionController.jar [--verify | --screenshot output.png [level]]");
                return;
            }
            UIManager.setLookAndFeel(UIManager.getSystemLookAndFeelClassName());
            SwingUtilities.invokeLater(() -> {
                try {
                    new GameFrame().setVisible(true);
                } catch (Exception error) {
                    error.printStackTrace();
                }
            });
        } catch (Exception error) {
            error.printStackTrace();
        }
    }

    private static void screenshot(File output, int levelIndex) throws Exception {
        LevelCatalog catalog = new LevelCatalog();
        LevelCatalog.LevelInfo level = catalog.get(levelIndex);
        TrzMap.MapData map = TrzMap.load(level.resourcePath());
        GameSimulation simulation = new GameSimulation(level, map);
        simulation.setCollisionsEnabled(false);
        simulation.setAllSignals(GameSimulation.SignalState.GREEN);
        for (int i = 0; i < 30 * 14; i++) {
            simulation.update(1.0 / 30);
        }
        int width = 1280;
        int height = 800;
        BufferedImage image = new BufferedImage(width, height, BufferedImage.TYPE_INT_ARGB);
        Graphics2D graphics = image.createGraphics();
        GameRenderer.Viewport viewport = new GameRenderer.Viewport(map.bounds);
        viewport.resize(width, height);
        new GameRenderer(simulation).render(graphics, width, height, viewport);
        graphics.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_ON);
        graphics.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, 0.92f));
        graphics.setColor(new Color(248, 250, 246));
        graphics.fillRoundRect(20, 20, 385, 85, 15, 15);
        graphics.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, 1f));
        graphics.setColor(Ui.INK);
        graphics.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 20));
        graphics.drawString(level.title(), 38, 52);
        graphics.setFont(new Font(Font.SANS_SERIF, Font.PLAIN, 14));
        graphics.drawString("Windows 7 Desktop Edition · " + simulation.cars().size() + " active vehicles", 38, 80);
        graphics.dispose();
        File parent = output.getAbsoluteFile().getParentFile();
        if (parent != null) {
            parent.mkdirs();
        }
        ImageIO.write(image, "png", output);
        System.out.println("Screenshot written to " + output.getAbsolutePath());
    }
}
