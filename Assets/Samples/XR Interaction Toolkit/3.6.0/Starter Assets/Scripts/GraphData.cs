using System;
using System.Collections.Generic;

[Serializable]
public class GraphAttributes { // FIXED: Renamed to match GraphManager expectations
    public string severity;
    public string protocol;
    public float duration;
    public string bert_line_metadata;
    public string behavioral_summary;
}

[Serializable]
public class GraphTriple {
    public string source_node;
    public string relationship_edge;
    public string target_node;
    public GraphAttributes attributes; // FIXED: Matches the updated class name above
}

[Serializable]
public class GraphWrapper {
    public List<GraphTriple> triples;
}