package intersection.controller;

import java.io.InputStream;
import javax.imageio.ImageIO;

/** Headless checks that can run on any build machine without a display. */
public final class SmokeTest {
    private SmokeTest() {
    }

    public static void run() throws Exception {
        LevelCatalog catalog = new LevelCatalog();
        require(catalog.levels().size() == 60, "Expected 60 playable maps");
        int roads = 0;
        int signals = 0;
        for (LevelCatalog.LevelInfo level : catalog.levels()) {
            TrzMap.MapData map = TrzMap.load(level.resourcePath());
            RoadNetwork network = new RoadNetwork(map);
            require(!map.roads.isEmpty(), "No roads: " + level.mapResource);
            require(!network.sources().isEmpty(), "No spawn roads: " + level.mapResource);
            GameSimulation simulation = new GameSimulation(level, map);
            require(!simulation.signals().isEmpty(), "No controllable lights: " + level.mapResource);
            roads += map.roads.size();
            signals += simulation.signals().size();
            InputStream preview = SmokeTest.class.getResourceAsStream(level.previewPath());
            require(preview != null, "Missing preview: " + level.previewPath());
            try (InputStream closeable = preview) {
                require(ImageIO.read(closeable) != null, "Invalid preview: " + level.previewPath());
            }
        }
        for (int index = 0; index < 5; index++) {
            LevelCatalog.LevelInfo level = catalog.get(index);
            GameSimulation simulation = new GameSimulation(level, TrzMap.load(level.resourcePath()));
            simulation.setCollisionsEnabled(false);
            simulation.setAllSignals(GameSimulation.SignalState.GREEN);
            require(!simulation.signals().isEmpty(), "Simulation has no lights");
            GameSimulation.SignalState before = simulation.signals().get(0).state;
            simulation.toggleSignal(0);
            require(simulation.signals().get(0).state != before, "Light did not toggle");
            simulation.toggleSignal(0);
            for (int frame = 0; frame < 30 * 60; frame++) {
                simulation.update(1.0 / 30);
            }
            require(simulation.totalSpawned() > 0, "No cars spawned: " + level.mapResource);
            require(simulation.delivered() > 0, "No vehicles cleared the network: " + level.mapResource);
        }
        LevelCatalog.LevelInfo fullShiftLevel = catalog.get(0);
        GameSimulation fullShift = new GameSimulation(fullShiftLevel, TrzMap.load(fullShiftLevel.resourcePath()));
        fullShift.setCollisionsEnabled(false);
        fullShift.setAllSignals(GameSimulation.SignalState.GREEN);
        for (int frame = 0; frame < 30 * 181; frame++) {
            fullShift.update(1.0 / 30);
        }
        require(fullShift.state() == GameSimulation.State.FINISHED, "The three-minute shift did not finish");
        require(fullShift.delivered() > 0, "The full shift delivered no vehicles");
        System.out.println("Verification passed: " + catalog.levels().size() + " maps, "
                + roads + " roads, " + signals + " controllable lights, 5 sixty-second simulations, and one full shift ("
                + fullShift.delivered() + " vehicles cleared).");
    }

    private static void require(boolean condition, String message) {
        if (!condition) {
            throw new IllegalStateException(message);
        }
    }
}
