package intersection.controller;

import java.util.prefs.Preferences;

/** Small local-only high-score store; no account or network access is used. */
public final class ScoreStore {
    private final Preferences preferences;

    public ScoreStore() {
        preferences = Preferences.userNodeForPackage(ScoreStore.class);
    }

    public int best(LevelCatalog.LevelInfo level) {
        try {
            return preferences.getInt(key(level), 0);
        } catch (RuntimeException ignored) {
            return 0;
        }
    }

    public boolean submit(LevelCatalog.LevelInfo level, int score) {
        int previous = best(level);
        if (score <= previous) {
            return false;
        }
        try {
            preferences.putInt(key(level), score);
            preferences.flush();
            return true;
        } catch (Exception ignored) {
            return true;
        }
    }

    private static String key(LevelCatalog.LevelInfo level) {
        return "best." + level.mapResource.replace('/', '.');
    }
}
