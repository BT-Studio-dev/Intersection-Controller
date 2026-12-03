package intersection.controller;

import java.awt.geom.Point2D;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.Random;

/** Offline traffic-flow simulation built on the original directed road maps. */
public final class GameSimulation {
    public static final int MAX_CRASHES = 3;
    public static final double SHIFT_SECONDS = 180;
    private static final double STOP_DISTANCE = 24;

    public enum SignalState {
        GREEN, RED
    }

    public enum State {
        RUNNING, PAUSED, FINISHED
    }

    public static final class Signal {
        public final int id;
        public final TrzMap.Road road;
        public final Point2D.Double position;
        public final double angle;
        public final int group;
        public SignalState state;

        private Signal(int id, TrzMap.Road road, SignalState state) {
            this.id = id;
            this.road = road;
            this.position = road.pointAt(Math.max(0, road.length - STOP_DISTANCE));
            this.angle = road.angleAt(Math.max(0, road.length - 8));
            double dx = Math.abs(Math.cos(angle));
            double dy = Math.abs(Math.sin(angle));
            this.group = dx >= dy ? 0 : 1;
            this.state = state;
        }
    }

    public static final class Car {
        public final int id;
        public TrzMap.Road road;
        public double distance;
        public double maximumSpeed;
        public double speed;
        public final int color;
        public double grace;

        private Car(int id, TrzMap.Road road, double maximumSpeed, int color) {
            this.id = id;
            this.road = road;
            this.maximumSpeed = maximumSpeed;
            this.speed = maximumSpeed * 0.75;
            this.color = color;
            this.grace = 0.35;
        }

        public Point2D.Double position() {
            return road.pointAt(distance);
        }

        public double angle() {
            return road.angleAt(distance);
        }
    }

    public static final class CrashMarker {
        public final double x;
        public final double y;
        public double age;

        private CrashMarker(double x, double y) {
            this.x = x;
            this.y = y;
        }
    }

    private final LevelCatalog.LevelInfo level;
    private final RoadNetwork network;
    private final Random random;
    private final List<Signal> signals = new ArrayList<Signal>();
    private final Map<Integer, Signal> signalsByRoad = new HashMap<Integer, Signal>();
    private final List<Car> cars = new ArrayList<Car>();
    private final List<CrashMarker> crashMarkers = new ArrayList<CrashMarker>();
    private State state = State.RUNNING;
    private boolean collisionsEnabled = true;
    private boolean failed;
    private double elapsed;
    private double spawnCountdown = 0.4;
    private int nextCarId = 1;
    private int delivered;
    private int crashes;
    private int totalSpawned;

    public GameSimulation(LevelCatalog.LevelInfo level, TrzMap.MapData map) {
        this.level = level;
        this.network = new RoadNetwork(map);
        this.random = new Random(7919L * (level.index + 1));
        createSignals();
    }

    private void createSignals() {
        for (Integer node : network.junctions()) {
            for (TrzMap.Road road : network.incomingAt(node)) {
                if (road.length < STOP_DISTANCE * 2 || signalsByRoad.containsKey(road.id)) {
                    continue;
                }
                int group = Math.abs(Math.cos(road.angleAt(road.length - 1)))
                        >= Math.abs(Math.sin(road.angleAt(road.length - 1))) ? 0 : 1;
                Signal signal = new Signal(signals.size(), road, group == 0 ? SignalState.GREEN : SignalState.RED);
                signals.add(signal);
                signalsByRoad.put(road.id, signal);
            }
        }
        if (signals.isEmpty()) {
            List<TrzMap.Road> candidates = new ArrayList<TrzMap.Road>(network.map().roads);
            Collections.sort(candidates, (a, b) -> Double.compare(b.length, a.length));
            for (TrzMap.Road road : candidates) {
                if (road.length < STOP_DISTANCE * 3) {
                    continue;
                }
                Signal signal = new Signal(signals.size(), road,
                        signals.size() % 2 == 0 ? SignalState.GREEN : SignalState.RED);
                signals.add(signal);
                signalsByRoad.put(road.id, signal);
                if (signals.size() == 4) {
                    break;
                }
            }
        }
    }

    public void update(double deltaSeconds) {
        if (state != State.RUNNING) {
            return;
        }
        double delta = Math.max(0, Math.min(0.1, deltaSeconds));
        elapsed += delta;
        if (elapsed >= SHIFT_SECONDS) {
            elapsed = SHIFT_SECONDS;
            state = State.FINISHED;
            return;
        }
        for (CrashMarker marker : crashMarkers) {
            marker.age += delta;
        }
        spawnCountdown -= delta;
        if (spawnCountdown <= 0) {
            spawnCar();
            double progress = elapsed / SHIFT_SECONDS;
            spawnCountdown += Math.max(0.58, 1.55 - progress * 0.85);
        }
        updateCars(delta);
        if (collisionsEnabled) {
            detectCollisions();
        }
    }

    private void spawnCar() {
        if (cars.size() >= 70 || network.sources().isEmpty()) {
            return;
        }
        for (int attempt = 0; attempt < 16; attempt++) {
            TrzMap.Road road = network.sources().get(random.nextInt(network.sources().size()));
            if (road.length < 45 || !spawnAreaClear(road)) {
                continue;
            }
            Car car = new Car(nextCarId++, road, 48 + random.nextDouble() * 20, random.nextInt(8));
            cars.add(car);
            totalSpawned++;
            return;
        }
    }

    private boolean spawnAreaClear(TrzMap.Road road) {
        for (Car car : cars) {
            if (car.road == road && car.distance < 38) {
                return false;
            }
        }
        return true;
    }

    private void updateCars(double delta) {
        List<Car> remove = new ArrayList<Car>();
        List<Car> snapshot = new ArrayList<Car>(cars);
        for (Car car : snapshot) {
            car.grace = Math.max(0, car.grace - delta);
            TrzMap.Road road = car.road;
            double remaining = road.length - car.distance;
            double targetSpeed = car.maximumSpeed;

            Signal signal = signalsByRoad.get(road.id);
            if (signal != null && signal.state == SignalState.RED && remaining > 10) {
                double distanceToStop = remaining - STOP_DISTANCE;
                if (distanceToStop <= 1.5) {
                    targetSpeed = 0;
                } else if (distanceToStop < 55) {
                    targetSpeed = Math.min(targetSpeed, Math.max(0, distanceToStop * 1.7));
                }
            }

            double nearestGap = Double.POSITIVE_INFINITY;
            for (Car other : cars) {
                if (other != car && other.road == road && other.distance > car.distance) {
                    nearestGap = Math.min(nearestGap, other.distance - car.distance);
                }
            }
            if (nearestGap < 38) {
                targetSpeed = Math.min(targetSpeed, Math.max(0, (nearestGap - 13) * 2.2));
            }

            if (targetSpeed > car.speed) {
                car.speed = Math.min(targetSpeed, car.speed + 30 * delta);
            } else {
                car.speed = Math.max(targetSpeed, car.speed - 85 * delta);
            }
            car.distance += car.speed * delta;

            remaining = road.length - car.distance;
            if (signal != null && signal.state == SignalState.RED && remaining < STOP_DISTANCE && remaining > 10) {
                car.distance = road.length - STOP_DISTANCE;
                car.speed = 0;
                remaining = STOP_DISTANCE;
            }

            if (remaining <= 0.5) {
                List<TrzMap.Road> options = network.outgoing(road);
                if (options.isEmpty()) {
                    remove.add(car);
                    delivered++;
                } else {
                    TrzMap.Road next = options.get(random.nextInt(options.size()));
                    if (spawnAreaClear(next)) {
                        car.road = next;
                        car.distance = 0;
                        car.grace = 0.25;
                        car.speed = Math.min(car.speed, car.maximumSpeed * 0.65);
                    } else {
                        car.distance = Math.max(0, road.length - 1);
                        car.speed = 0;
                    }
                }
            }
        }
        cars.removeAll(remove);
    }

    private void detectCollisions() {
        List<Car> wrecked = new ArrayList<Car>();
        for (int i = 0; i < cars.size(); i++) {
            Car a = cars.get(i);
            if (wrecked.contains(a) || a.grace > 0) {
                continue;
            }
            Point2D.Double pa = a.position();
            for (int j = i + 1; j < cars.size(); j++) {
                Car b = cars.get(j);
                if (wrecked.contains(b) || b.grace > 0 || a.road == b.road) {
                    continue;
                }
                Point2D.Double pb = b.position();
                if (pa.distance(pb) < 10.5) {
                    wrecked.add(a);
                    wrecked.add(b);
                    crashMarkers.add(new CrashMarker((pa.x + pb.x) * 0.5, (pa.y + pb.y) * 0.5));
                    crashes++;
                    break;
                }
            }
        }
        if (!wrecked.isEmpty()) {
            cars.removeAll(wrecked);
        }
        if (crashes >= MAX_CRASHES) {
            failed = true;
            state = State.FINISHED;
        }
    }

    public void togglePause() {
        if (state == State.RUNNING) {
            state = State.PAUSED;
        } else if (state == State.PAUSED) {
            state = State.RUNNING;
        }
    }

    public void toggleSignal(int signalId) {
        if (signalId < 0 || signalId >= signals.size()) {
            return;
        }
        Signal signal = signals.get(signalId);
        signal.state = signal.state == SignalState.GREEN ? SignalState.RED : SignalState.GREEN;
    }

    public void toggleGroup(int group) {
        boolean makeGreen = false;
        for (Signal signal : signals) {
            if (signal.group == group && signal.state == SignalState.RED) {
                makeGreen = true;
                break;
            }
        }
        for (Signal signal : signals) {
            if (signal.group == group) {
                signal.state = makeGreen ? SignalState.GREEN : SignalState.RED;
            }
        }
    }

    public void setAllSignals(SignalState state) {
        for (Signal signal : signals) {
            signal.state = state;
        }
    }

    public LevelCatalog.LevelInfo level() {
        return level;
    }

    public RoadNetwork network() {
        return network;
    }

    public List<Signal> signals() {
        return Collections.unmodifiableList(signals);
    }

    public List<Car> cars() {
        return Collections.unmodifiableList(cars);
    }

    public List<CrashMarker> crashMarkers() {
        return Collections.unmodifiableList(crashMarkers);
    }

    public State state() {
        return state;
    }

    public boolean failed() {
        return failed;
    }

    public double elapsed() {
        return elapsed;
    }

    public double remaining() {
        return Math.max(0, SHIFT_SECONDS - elapsed);
    }

    public int delivered() {
        return delivered;
    }

    public int crashes() {
        return crashes;
    }

    public int totalSpawned() {
        return totalSpawned;
    }

    public void setCollisionsEnabled(boolean enabled) {
        this.collisionsEnabled = enabled;
    }
}
