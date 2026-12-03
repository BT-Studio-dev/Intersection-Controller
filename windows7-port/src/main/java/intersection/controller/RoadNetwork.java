package intersection.controller;

import java.util.ArrayList;
import java.util.Collections;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;

/** Directed road connectivity recovered from the n0/n1/... links in each map. */
public final class RoadNetwork {
    private final TrzMap.MapData map;
    private final Map<Integer, List<TrzMap.Road>> outgoing = new HashMap<Integer, List<TrzMap.Road>>();
    private final Map<Integer, List<TrzMap.Road>> incoming = new HashMap<Integer, List<TrzMap.Road>>();
    private final List<TrzMap.Road> sources;
    private final Set<Integer> junctions;

    public RoadNetwork(TrzMap.MapData map) {
        this.map = map;
        for (TrzMap.Road road : map.roads) {
            add(outgoing, road.firstNode(), road);
            add(incoming, road.lastNode(), road);
        }
        List<TrzMap.Road> sourceRoads = new ArrayList<TrzMap.Road>();
        Set<Integer> junctionNodes = new HashSet<Integer>();
        for (TrzMap.Road road : map.roads) {
            if (!incoming.containsKey(road.firstNode()) && road.length > 20) {
                sourceRoads.add(road);
            }
        }
        Set<Integer> nodes = new HashSet<Integer>();
        nodes.addAll(outgoing.keySet());
        nodes.addAll(incoming.keySet());
        for (Integer node : nodes) {
            int in = incoming.containsKey(node) ? incoming.get(node).size() : 0;
            int out = outgoing.containsKey(node) ? outgoing.get(node).size() : 0;
            if ((in >= 2 && out >= 1) || (out >= 2 && in >= 1)) {
                junctionNodes.add(node);
            }
        }
        if (sourceRoads.isEmpty()) {
            for (TrzMap.Road road : map.roads) {
                if (road.length > 20) {
                    sourceRoads.add(road);
                }
            }
        }
        this.sources = Collections.unmodifiableList(sourceRoads);
        this.junctions = Collections.unmodifiableSet(junctionNodes);
    }

    private static void add(Map<Integer, List<TrzMap.Road>> graph, int node, TrzMap.Road road) {
        List<TrzMap.Road> roads = graph.get(node);
        if (roads == null) {
            roads = new ArrayList<TrzMap.Road>();
            graph.put(node, roads);
        }
        roads.add(road);
    }

    public TrzMap.MapData map() {
        return map;
    }

    public List<TrzMap.Road> sources() {
        return sources;
    }

    public Set<Integer> junctions() {
        return junctions;
    }

    public List<TrzMap.Road> outgoing(TrzMap.Road road) {
        List<TrzMap.Road> result = outgoing.get(road.lastNode());
        return result == null ? Collections.<TrzMap.Road>emptyList() : Collections.unmodifiableList(result);
    }

    public List<TrzMap.Road> incomingAt(int node) {
        List<TrzMap.Road> result = incoming.get(node);
        return result == null ? Collections.<TrzMap.Road>emptyList() : Collections.unmodifiableList(result);
    }
}
