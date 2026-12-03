package intersection.controller;

import java.io.BufferedReader;
import java.io.IOException;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/** The sixty playable maps bundled with the supplied APK. */
public final class LevelCatalog {
    private final List<LevelInfo> levels;
    private final Map<String, List<LevelInfo>> categories;

    public LevelCatalog() throws IOException {
        List<LevelInfo> loaded = new ArrayList<LevelInfo>();
        Map<String, List<LevelInfo>> byCategory = new LinkedHashMap<String, List<LevelInfo>>();
        InputStream input = LevelCatalog.class.getResourceAsStream("/maps/index.txt");
        if (input == null) {
            throw new IOException("Missing map index");
        }
        try (BufferedReader reader = new BufferedReader(new InputStreamReader(input, StandardCharsets.UTF_8))) {
            String line;
            while ((line = reader.readLine()) != null) {
                if (line.trim().isEmpty()) {
                    continue;
                }
                String[] fields = line.split("\\|");
                if (fields.length != 5) {
                    throw new IOException("Invalid map index line: " + line);
                }
                String category = fields[0];
                int tile = Integer.parseInt(fields[3]);
                int count = Integer.parseInt(fields[4]);
                LevelInfo level = new LevelInfo(loaded.size(), category, displayName(category),
                        fields[1], fields[2], tile, count);
                loaded.add(level);
                List<LevelInfo> group = byCategory.get(category);
                if (group == null) {
                    group = new ArrayList<LevelInfo>();
                    byCategory.put(category, group);
                }
                group.add(level);
            }
        }
        this.levels = Collections.unmodifiableList(loaded);
        Map<String, List<LevelInfo>> immutable = new LinkedHashMap<String, List<LevelInfo>>();
        for (Map.Entry<String, List<LevelInfo>> entry : byCategory.entrySet()) {
            immutable.put(entry.getKey(), Collections.unmodifiableList(entry.getValue()));
        }
        this.categories = Collections.unmodifiableMap(immutable);
    }

    private static String displayName(String category) {
        if (category.startsWith("world")) {
            return "World " + category.substring(5);
        }
        if (category.startsWith("simworld")) {
            return "Simulation " + category.substring(8);
        }
        return category;
    }

    public List<LevelInfo> levels() {
        return levels;
    }

    public List<String> categories() {
        return new ArrayList<String>(categories.keySet());
    }

    public List<LevelInfo> levelsFor(String category) {
        List<LevelInfo> result = categories.get(category);
        return result == null ? Collections.<LevelInfo>emptyList() : result;
    }

    public LevelInfo get(int index) {
        return levels.get(index);
    }

    public static final class LevelInfo {
        public final int index;
        public final String category;
        public final String categoryTitle;
        public final String mapResource;
        public final String previewResource;
        public final int previewTile;
        public final int levelsInCategory;

        private LevelInfo(int index, String category, String categoryTitle, String mapResource,
                String previewResource, int previewTile, int levelsInCategory) {
            this.index = index;
            this.category = category;
            this.categoryTitle = categoryTitle;
            this.mapResource = mapResource;
            this.previewResource = previewResource;
            this.previewTile = previewTile;
            this.levelsInCategory = levelsInCategory;
        }

        public String title() {
            return categoryTitle + " · Level " + (previewTile + 1);
        }

        public String resourcePath() {
            return "/maps/" + mapResource;
        }

        public String previewPath() {
            return "/previews/" + previewResource;
        }
    }
}
