package intersection.controller;

import java.awt.geom.Point2D;
import java.awt.geom.Rectangle2D;
import java.io.BufferedReader;
import java.io.IOException;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.zip.GZIPInputStream;

/** Reader for the original game's gzip-compressed, semicolon-delimited map files. */
public final class TrzMap {
    private TrzMap() {
    }

    public static MapData load(String resourceName) throws IOException {
        InputStream input = TrzMap.class.getResourceAsStream(resourceName);
        if (input == null) {
            throw new IOException("Missing map resource: " + resourceName);
        }
        try (GZIPInputStream gzip = new GZIPInputStream(input);
                BufferedReader reader = new BufferedReader(new InputStreamReader(gzip, StandardCharsets.UTF_8))) {
            return parse(reader);
        }
    }

    private static MapData parse(BufferedReader reader) throws IOException {
        Map<Integer, Point2D.Double> points = new HashMap<Integer, Point2D.Double>();
        List<Record> records = new ArrayList<Record>();
        String line;
        while ((line = reader.readLine()) != null) {
            if (line.trim().isEmpty()) {
                continue;
            }
            Record record = new Record(line);
            records.add(record);
            if (record.type == 0 && record.has("id") && record.has("x") && record.has("y")) {
                points.put(record.integer("id", 0),
                        new Point2D.Double(record.number("x", 0), record.number("y", 0)));
            }
        }

        List<Road> roads = new ArrayList<Road>();
        List<Decoration> decorations = new ArrayList<Decoration>();
        for (Record record : records) {
            if (record.type == 2) {
                Road road = readRoad(record, points);
                if (road != null) {
                    roads.add(road);
                }
            } else if (record.type == 3) {
                decorations.add(readDecoration(record));
            }
        }
        if (roads.isEmpty()) {
            throw new IOException("The map contains no usable roads");
        }
        return new MapData(points, roads, decorations);
    }

    private static Road readRoad(Record record, Map<Integer, Point2D.Double> points) {
        List<Integer> nodeIds = new ArrayList<Integer>();
        List<Point2D.Double> path = new ArrayList<Point2D.Double>();
        for (int i = 0; i <= 64; i++) {
            String key = "n" + i;
            if (!record.has(key)) {
                continue;
            }
            int nodeId = record.integer(key, Integer.MIN_VALUE);
            Point2D.Double point = points.get(nodeId);
            if (point != null) {
                nodeIds.add(nodeId);
                path.add(new Point2D.Double(point.x, point.y));
            }
        }
        if (path.size() < 2) {
            return null;
        }
        return new Road(record.integer("id", roadsafeId(record)), nodeIds, path,
                Math.max(12, record.number("w", 36)));
    }

    private static int roadsafeId(Record record) {
        return System.identityHashCode(record);
    }

    private static Decoration readDecoration(Record record) {
        Point2D.Double[] corners = null;
        boolean complete = true;
        for (int i = 1; i <= 4; i++) {
            if (!record.has("c" + i + "x") || !record.has("c" + i + "y")) {
                complete = false;
                break;
            }
        }
        if (complete) {
            corners = new Point2D.Double[4];
            for (int i = 1; i <= 4; i++) {
                corners[i - 1] = new Point2D.Double(record.number("c" + i + "x", 0),
                        record.number("c" + i + "y", 0));
            }
        }
        return new Decoration(record.integer("stid", -1), record.integer("tt", -1),
                record.number("x", 0), record.number("y", 0), record.number("s", 1), corners);
    }

    public static final class MapData {
        public final Map<Integer, Point2D.Double> points;
        public final List<Road> roads;
        public final List<Decoration> decorations;
        public final Map<Integer, Road> roadsById;
        public final Rectangle2D.Double bounds;

        private MapData(Map<Integer, Point2D.Double> points, List<Road> roads, List<Decoration> decorations) {
            this.points = Collections.unmodifiableMap(points);
            this.roads = Collections.unmodifiableList(roads);
            this.decorations = Collections.unmodifiableList(decorations);
            Map<Integer, Road> byId = new HashMap<Integer, Road>();
            double minX = Double.POSITIVE_INFINITY;
            double minY = Double.POSITIVE_INFINITY;
            double maxX = Double.NEGATIVE_INFINITY;
            double maxY = Double.NEGATIVE_INFINITY;
            for (Road road : roads) {
                byId.put(road.id, road);
                for (Point2D.Double point : road.path) {
                    minX = Math.min(minX, point.x - road.width);
                    minY = Math.min(minY, point.y - road.width);
                    maxX = Math.max(maxX, point.x + road.width);
                    maxY = Math.max(maxY, point.y + road.width);
                }
            }
            this.roadsById = Collections.unmodifiableMap(byId);
            this.bounds = new Rectangle2D.Double(minX - 40, minY - 40,
                    maxX - minX + 80, maxY - minY + 80);
        }
    }

    public static final class Road {
        public final int id;
        public final List<Integer> nodeIds;
        public final List<Point2D.Double> path;
        public final double width;
        public final double length;
        private final double[] cumulative;

        private Road(int id, List<Integer> nodeIds, List<Point2D.Double> path, double width) {
            this.id = id;
            this.nodeIds = Collections.unmodifiableList(nodeIds);
            this.path = Collections.unmodifiableList(path);
            this.width = width;
            this.cumulative = new double[path.size()];
            double total = 0;
            for (int i = 1; i < path.size(); i++) {
                total += path.get(i - 1).distance(path.get(i));
                cumulative[i] = total;
            }
            this.length = total;
        }

        public int firstNode() {
            return nodeIds.get(0);
        }

        public int lastNode() {
            return nodeIds.get(nodeIds.size() - 1);
        }

        public Point2D.Double pointAt(double distance) {
            if (distance <= 0) {
                return new Point2D.Double(path.get(0).x, path.get(0).y);
            }
            if (distance >= length) {
                Point2D.Double end = path.get(path.size() - 1);
                return new Point2D.Double(end.x, end.y);
            }
            int segment = segmentAt(distance);
            double segmentLength = cumulative[segment + 1] - cumulative[segment];
            double t = segmentLength == 0 ? 0 : (distance - cumulative[segment]) / segmentLength;
            Point2D.Double a = path.get(segment);
            Point2D.Double b = path.get(segment + 1);
            return new Point2D.Double(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
        }

        public double angleAt(double distance) {
            int segment = Math.min(segmentAt(distance), path.size() - 2);
            Point2D.Double a = path.get(segment);
            Point2D.Double b = path.get(segment + 1);
            return Math.atan2(b.y - a.y, b.x - a.x);
        }

        private int segmentAt(double distance) {
            for (int i = 0; i < cumulative.length - 1; i++) {
                if (distance <= cumulative[i + 1]) {
                    return i;
                }
            }
            return cumulative.length - 2;
        }
    }

    public static final class Decoration {
        public final int kind;
        public final int variant;
        public final double x;
        public final double y;
        public final double scale;
        public final Point2D.Double[] corners;

        private Decoration(int kind, int variant, double x, double y, double scale, Point2D.Double[] corners) {
            this.kind = kind;
            this.variant = variant;
            this.x = x;
            this.y = y;
            this.scale = scale;
            this.corners = corners;
        }
    }

    private static final class Record {
        private final int type;
        private final Map<String, String> values = new HashMap<String, String>();

        private Record(String line) {
            String[] fields = line.split(";");
            int parsedType = -1;
            for (String field : fields) {
                int colon = field.indexOf(':');
                if (colon <= 0) {
                    continue;
                }
                String key = field.substring(0, colon);
                String value = field.substring(colon + 1);
                values.put(key, value);
                if ("type".equals(key)) {
                    try {
                        parsedType = Integer.parseInt(value);
                    } catch (NumberFormatException ignored) {
                        parsedType = -1;
                    }
                }
            }
            this.type = parsedType;
        }

        private boolean has(String key) {
            return values.containsKey(key);
        }

        private int integer(String key, int fallback) {
            try {
                return Integer.parseInt(values.get(key));
            } catch (Exception ignored) {
                return fallback;
            }
        }

        private double number(String key, double fallback) {
            try {
                return Double.parseDouble(values.get(key));
            } catch (Exception ignored) {
                return fallback;
            }
        }
    }
}
