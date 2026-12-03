package intersection.controller;

import java.awt.AlphaComposite;
import java.awt.BasicStroke;
import java.awt.Color;
import java.awt.Font;
import java.awt.Graphics2D;
import java.awt.RenderingHints;
import java.awt.geom.AffineTransform;
import java.awt.geom.Ellipse2D;
import java.awt.geom.GeneralPath;
import java.awt.geom.Line2D;
import java.awt.geom.Point2D;
import java.awt.geom.Rectangle2D;
import java.awt.geom.RoundRectangle2D;

/** Resolution-independent Swing renderer; it uses no native or OpenGL libraries. */
public final class GameRenderer {
    private static final Color[] CAR_COLORS = {
        new Color(210, 55, 48), new Color(245, 180, 35), new Color(45, 105, 180),
        new Color(238, 238, 229), new Color(45, 155, 115), new Color(128, 75, 155),
        new Color(35, 38, 42), new Color(235, 105, 45)
    };

    public static final class Viewport {
        private final Rectangle2D.Double bounds;
        private double zoom = 1;
        private double panX;
        private double panY;
        private double fitScale = 1;
        private int width = 1;
        private int height = 1;

        public Viewport(Rectangle2D.Double bounds) {
            this.bounds = bounds;
        }

        public void resize(int width, int height) {
            this.width = Math.max(1, width);
            this.height = Math.max(1, height);
            fitScale = Math.min(this.width / bounds.width, this.height / bounds.height) * 0.92;
        }

        public void reset() {
            zoom = 1;
            panX = 0;
            panY = 0;
        }

        public void zoom(double factor) {
            zoom = Math.max(0.45, Math.min(4, zoom * factor));
        }

        public void pan(double dx, double dy) {
            panX += dx;
            panY += dy;
        }

        public double scale() {
            return fitScale * zoom;
        }

        public Point2D.Double worldToScreen(Point2D.Double world) {
            double scale = scale();
            return new Point2D.Double(width * 0.5 + panX + (world.x - bounds.getCenterX()) * scale,
                    height * 0.5 + panY - (world.y - bounds.getCenterY()) * scale);
        }

        public Point2D.Double screenToWorld(Point2D.Double screen) {
            double scale = scale();
            return new Point2D.Double(bounds.getCenterX() + (screen.x - width * 0.5 - panX) / scale,
                    bounds.getCenterY() - (screen.y - height * 0.5 - panY) / scale);
        }

        private void apply(Graphics2D graphics) {
            graphics.translate(width * 0.5 + panX, height * 0.5 + panY);
            graphics.scale(scale(), -scale());
            graphics.translate(-bounds.getCenterX(), -bounds.getCenterY());
        }
    }

    private final GameSimulation simulation;

    public GameRenderer(GameSimulation simulation) {
        this.simulation = simulation;
    }

    public void render(Graphics2D graphics, int width, int height, Viewport viewport) {
        graphics.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
        graphics.setRenderingHint(RenderingHints.KEY_RENDERING, RenderingHints.VALUE_RENDER_QUALITY);
        graphics.setRenderingHint(RenderingHints.KEY_STROKE_CONTROL, RenderingHints.VALUE_STROKE_PURE);
        graphics.setColor(new Color(223, 235, 211));
        graphics.fillRect(0, 0, width, height);

        Graphics2D world = (Graphics2D) graphics.create();
        viewport.apply(world);
        world.setColor(new Color(232, 240, 219));
        Rectangle2D.Double bounds = simulation.network().map().bounds;
        world.fill(bounds);
        for (TrzMap.Decoration decoration : simulation.network().map().decorations) {
            if (isGroundDecoration(decoration.kind)) {
                drawDecoration(world, decoration);
            }
        }
        for (TrzMap.Road road : simulation.network().map().roads) {
            drawRoad(world, road);
        }
        for (TrzMap.Decoration decoration : simulation.network().map().decorations) {
            if (!isGroundDecoration(decoration.kind)) {
                drawDecoration(world, decoration);
            }
        }
        world.dispose();

        for (GameSimulation.CrashMarker marker : simulation.crashMarkers()) {
            drawCrash(graphics, viewport, marker);
        }
        for (GameSimulation.Car car : simulation.cars()) {
            drawCar(graphics, viewport, car);
        }
        for (GameSimulation.Signal signal : simulation.signals()) {
            drawSignal(graphics, viewport, signal);
        }
    }

    private static boolean isGroundDecoration(int kind) {
        return kind == 3 || kind == 7 || kind == 8 || kind == 33;
    }

    private static void drawDecoration(Graphics2D graphics, TrzMap.Decoration decoration) {
        GeneralPath polygon = polygon(decoration.corners);
        switch (decoration.kind) {
            case 1:
                fillCircle(graphics, decoration.x, decoration.y, 15 * decoration.scale, new Color(92, 143, 76));
                fillCircle(graphics, decoration.x - 3, decoration.y + 3, 10 * decoration.scale, new Color(111, 158, 88));
                break;
            case 2:
            case 21:
                graphics.setColor(new Color(91, 99, 101));
                if (polygon != null) {
                    graphics.fill(polygon);
                    graphics.setColor(new Color(68, 75, 77));
                    graphics.setStroke(new BasicStroke(1.5f));
                    graphics.draw(polygon);
                } else if (decoration.kind == 21) {
                    fillCircle(graphics, decoration.x, decoration.y, Math.max(10, 28 * decoration.scale),
                            new Color(103, 111, 111));
                } else {
                    double size = Math.max(14, 42 * decoration.scale);
                    graphics.fill(new Rectangle2D.Double(decoration.x - size / 2, decoration.y - size / 2, size, size));
                }
                break;
            case 3:
                graphics.setColor(new Color(199, 202, 192));
                if (polygon != null) {
                    graphics.fill(polygon);
                }
                break;
            case 7:
                graphics.setColor(new Color(119, 157, 94));
                if (polygon != null) {
                    graphics.fill(polygon);
                }
                break;
            case 8:
                graphics.setColor(new Color(181, 186, 181));
                if (polygon != null) {
                    graphics.fill(polygon);
                }
                break;
            case 33:
                graphics.setColor(new Color(149, 156, 126));
                if (polygon != null) {
                    graphics.fill(polygon);
                }
                break;
            case 34:
                fillCircle(graphics, decoration.x, decoration.y, 3.5, new Color(147, 102, 54));
                break;
            case 48:
                double x = decoration.x;
                double y = decoration.y;
                GeneralPath cone = new GeneralPath();
                cone.moveTo(x, y + 4);
                cone.lineTo(x - 3, y - 3);
                cone.lineTo(x + 3, y - 3);
                cone.closePath();
                graphics.setColor(new Color(236, 105, 31));
                graphics.fill(cone);
                break;
            default:
                break;
        }
    }

    private static GeneralPath polygon(Point2D.Double[] corners) {
        if (corners == null || corners.length != 4) {
            return null;
        }
        GeneralPath path = new GeneralPath();
        path.moveTo(corners[0].x, corners[0].y);
        for (int i = 1; i < corners.length; i++) {
            path.lineTo(corners[i].x, corners[i].y);
        }
        path.closePath();
        return path;
    }

    private static void fillCircle(Graphics2D graphics, double x, double y, double radius, Color color) {
        graphics.setColor(color);
        graphics.fill(new Ellipse2D.Double(x - radius, y - radius, radius * 2, radius * 2));
    }

    private static void drawRoad(Graphics2D graphics, TrzMap.Road road) {
        GeneralPath path = new GeneralPath();
        path.moveTo(road.path.get(0).x, road.path.get(0).y);
        for (int i = 1; i < road.path.size(); i++) {
            path.lineTo(road.path.get(i).x, road.path.get(i).y);
        }
        graphics.setStroke(new BasicStroke((float) (road.width + 7), BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
        graphics.setColor(new Color(224, 224, 214));
        graphics.draw(path);
        graphics.setStroke(new BasicStroke((float) road.width, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
        graphics.setColor(new Color(100, 105, 106));
        graphics.draw(path);
        graphics.setStroke(new BasicStroke(1.2f, BasicStroke.CAP_BUTT, BasicStroke.JOIN_ROUND,
                0, new float[]{8, 8}, 0));
        graphics.setColor(new Color(232, 226, 180));
        graphics.draw(path);
    }

    private static void drawCar(Graphics2D graphics, Viewport viewport, GameSimulation.Car car) {
        Point2D.Double world = car.position();
        Point2D.Double screen = viewport.worldToScreen(world);
        double length = Math.max(11, Math.min(30, viewport.scale() * 24));
        double width = length * 0.52;
        Graphics2D g = (Graphics2D) graphics.create();
        g.translate(screen.x, screen.y);
        g.rotate(-car.angle());
        g.setColor(new Color(0, 0, 0, 55));
        g.fill(new RoundRectangle2D.Double(-length / 2 + 1.5, -width / 2 + 2, length, width, 3, 3));
        g.setColor(CAR_COLORS[car.color % CAR_COLORS.length]);
        g.fill(new RoundRectangle2D.Double(-length / 2, -width / 2, length, width, 3, 3));
        g.setColor(new Color(178, 211, 220));
        g.fill(new RoundRectangle2D.Double(-length * 0.12, -width * 0.37, length * 0.34, width * 0.74, 2, 2));
        g.setColor(new Color(35, 40, 42));
        g.fill(new Rectangle2D.Double(-length * 0.34, -width * 0.62, length * 0.2, width * 0.13));
        g.fill(new Rectangle2D.Double(length * 0.15, -width * 0.62, length * 0.2, width * 0.13));
        g.fill(new Rectangle2D.Double(-length * 0.34, width * 0.49, length * 0.2, width * 0.13));
        g.fill(new Rectangle2D.Double(length * 0.15, width * 0.49, length * 0.2, width * 0.13));
        g.setColor(new Color(255, 241, 170));
        g.fill(new Rectangle2D.Double(length * 0.42, -width * 0.34, length * 0.06, width * 0.18));
        g.fill(new Rectangle2D.Double(length * 0.42, width * 0.16, length * 0.06, width * 0.18));
        g.dispose();
    }

    public static Point2D.Double signalScreenPosition(Viewport viewport, GameSimulation.Signal signal) {
        double offset = signal.road.width * 0.55 + 7;
        Point2D.Double iconWorld = new Point2D.Double(signal.position.x - Math.sin(signal.angle) * offset,
                signal.position.y + Math.cos(signal.angle) * offset);
        return viewport.worldToScreen(iconWorld);
    }

    private static void drawSignal(Graphics2D graphics, Viewport viewport, GameSimulation.Signal signal) {
        Point2D.Double stop = viewport.worldToScreen(signal.position);
        double lineLength = Math.max(12, signal.road.width * viewport.scale() * 0.72);
        Graphics2D line = (Graphics2D) graphics.create();
        line.translate(stop.x, stop.y);
        line.rotate(-signal.angle + Math.PI / 2);
        line.setStroke(new BasicStroke(2f));
        line.setColor(signal.state == GameSimulation.SignalState.RED ? new Color(245, 230, 220) : new Color(210, 220, 205));
        line.draw(new Line2D.Double(-lineLength / 2, 0, lineLength / 2, 0));
        line.dispose();

        Point2D.Double screen = signalScreenPosition(viewport, signal);
        int x = (int) Math.round(screen.x);
        int y = (int) Math.round(screen.y);
        graphics.setColor(new Color(32, 39, 40));
        graphics.fill(new RoundRectangle2D.Double(x - 8, y - 14, 16, 28, 5, 5));
        graphics.setColor(signal.state == GameSimulation.SignalState.RED ? new Color(244, 62, 49) : new Color(92, 32, 30));
        graphics.fill(new Ellipse2D.Double(x - 4, y - 11, 8, 8));
        graphics.setColor(new Color(91, 77, 31));
        graphics.fill(new Ellipse2D.Double(x - 4, y - 4, 8, 8));
        graphics.setColor(signal.state == GameSimulation.SignalState.GREEN ? new Color(62, 224, 113) : new Color(27, 83, 49));
        graphics.fill(new Ellipse2D.Double(x - 4, y + 3, 8, 8));
        graphics.setFont(new Font(Font.SANS_SERIF, Font.BOLD, 9));
        graphics.setColor(new Color(35, 52, 45));
        String group = signal.group == 0 ? "E/W" : "N/S";
        graphics.drawString(group, x + 11, y + 3);
    }

    private static void drawCrash(Graphics2D graphics, Viewport viewport, GameSimulation.CrashMarker marker) {
        Point2D.Double screen = viewport.worldToScreen(new Point2D.Double(marker.x, marker.y));
        float alpha = (float) Math.max(0.25, 1 - marker.age / 8);
        Graphics2D g = (Graphics2D) graphics.create();
        g.setComposite(AlphaComposite.getInstance(AlphaComposite.SRC_OVER, alpha));
        g.setColor(new Color(205, 45, 35));
        g.setStroke(new BasicStroke(4f, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
        g.draw(new Line2D.Double(screen.x - 10, screen.y - 10, screen.x + 10, screen.y + 10));
        g.draw(new Line2D.Double(screen.x - 10, screen.y + 10, screen.x + 10, screen.y - 10));
        g.dispose();
    }
}
