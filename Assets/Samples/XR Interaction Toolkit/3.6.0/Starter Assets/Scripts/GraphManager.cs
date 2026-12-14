using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[AddComponentMenu("Network Visualization/Graph Manager")]
public class GraphManager : MonoBehaviour
{
    private struct EdgeLink
    {
        public LineRenderer line;
        public Transform source;
        public Transform target;
    }

    [Header("3D Prefabs")]
    public GameObject hostNodePrefab;
    public GameObject edgeLinePrefab;

    [Header("Spatial & Dynamic Layout")]
    public float spawnRadius = 5.0f;
    public Vector3 graphCenterOffset = new Vector3(0f, 1.5f, 2.0f);
    public bool enableForceLayout = true;
    public float repulsionStrength = 0.5f;
    public float springStrength = 0.25f;
    public float desiredEdgeLength = 1.5f;
    public float damping = 0.85f;

    [Header("Runtime Reload")]
    public KeyCode reloadKey = KeyCode.R;
    public bool autoPollFile = false;
    public float pollIntervalSeconds = 2.0f;

    private readonly Dictionary<string, GameObject> nodeRegistry = new Dictionary<string, GameObject>();
    private readonly Dictionary<GameObject, Vector3> nodeVelocities = new Dictionary<GameObject, Vector3>();
    private readonly List<EdgeLink> activeEdges = new List<EdgeLink>();
    private string lastLoadedJson = string.Empty;

    void Start()
    {
        RebuildGraph();
        if (autoPollFile)
        {
            StartCoroutine(PollGraphFileRoutine());
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(reloadKey))
        {
            RebuildGraph();
        }

        if (enableForceLayout && nodeRegistry.Count > 1)
        {
            StepForceLayout();
        }

        SyncEdgesToNodes();
    }

    public void RebuildGraph()
    {
        LoadAndBuildGraph();
    }

    private IEnumerator PollGraphFileRoutine()
    {
        WaitForSeconds wait = new WaitForSeconds(pollIntervalSeconds);
        while (true)
        {
            yield return wait;
            string path = Path.Combine(Application.streamingAssetsPath, "network_graph.json");
            if (File.Exists(path))
            {
                string currentJson = File.ReadAllText(path);
                if (!string.IsNullOrEmpty(currentJson) && currentJson != lastLoadedJson)
                {
                    BuildFromRawJson(currentJson);
                }
            }
        }
    }

    public void LoadAndBuildGraph()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "network_graph.json");

        if (!File.Exists(path))
        {
            Debug.LogError($"[GraphManager] Could not find graph data at path: {path}");
            return;
        }

        string rawJson = File.ReadAllText(path);
        if (string.IsNullOrEmpty(rawJson))
        {
            Debug.LogError("[GraphManager] 'network_graph.json' is empty!");
            return;
        }

        BuildFromRawJson(rawJson);
    }

    public void BuildFromRawJson(string rawJson)
    {
        lastLoadedJson = rawJson;
        ClearExistingGraph();

        string wrappedJson = "{\"triples\":" + rawJson + "}";
        GraphWrapper graphData = JsonUtility.FromJson<GraphWrapper>(wrappedJson);

        if (graphData == null || graphData.triples == null)
        {
            Debug.LogError("[GraphManager] Failed to deserialize JSON into GraphWrapper objects!");
            return;
        }

        foreach (GraphTriple triple in graphData.triples)
        {
            GameObject srcObj = GetOrCreateNode(triple.source_node);
            GameObject dstObj = GetOrCreateNode(triple.target_node);

            CreateDynamicEdge(srcObj, dstObj, triple);

            NodeMetadata metadata = srcObj.GetComponent<NodeMetadata>();
            if (metadata != null && triple.attributes != null)
            {
                metadata.SetInfo(
                    triple.source_node,
                    triple.attributes.bert_line_metadata,
                    triple.attributes.behavioral_summary,
                    triple.attributes.severity,
                    triple.attributes.protocol,
                    triple.attributes.duration
                );
            }
        }
    }

    private void ClearExistingGraph()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Destroy(transform.GetChild(i).gameObject);
        }

        nodeRegistry.Clear();
        nodeVelocities.Clear();
        activeEdges.Clear();
    }

    private GameObject GetOrCreateNode(string nodeIp)
    {
        if (nodeRegistry.TryGetValue(nodeIp, out GameObject existingNode))
        {
            return existingNode;
        }

        Vector3 position = UnityEngine.Random.insideUnitSphere * spawnRadius + graphCenterOffset;
        GameObject node;

        if (hostNodePrefab != null)
        {
            node = Instantiate(hostNodePrefab, position, Quaternion.identity, transform);
        }
        else
        {
            node = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            node.transform.position = position;
            node.transform.SetParent(transform);
        }

        node.name = nodeIp;

        if (node.GetComponent<NodeMetadata>() == null)
        {
            node.AddComponent<NodeMetadata>();
        }

        nodeRegistry.Add(nodeIp, node);
        nodeVelocities[node] = Vector3.zero;
        return node;
    }

    private void CreateDynamicEdge(GameObject sourceObj, GameObject targetObj, GraphTriple triple)
    {
        if (edgeLinePrefab == null) return;

        GameObject edgeObj = Instantiate(edgeLinePrefab, Vector3.zero, Quaternion.identity, transform);
        LineRenderer line = edgeObj.GetComponent<LineRenderer>();

        if (line == null)
        {
            Debug.LogWarning("[GraphManager] edgeLinePrefab is missing a LineRenderer component!");
            return;
        }

        line.positionCount = 2;
        line.useWorldSpace = true;
        line.SetPosition(0, sourceObj.transform.position);
        line.SetPosition(1, targetObj.transform.position);

        string sev = triple.attributes != null ? triple.attributes.severity : "Low";
        Color edgeColor = (sev == "High") ? Color.red : Color.cyan;
        line.startColor = edgeColor;
        line.endColor = edgeColor;

        activeEdges.Add(new EdgeLink
        {
            line = line,
            source = sourceObj.transform,
            target = targetObj.transform
        });
    }

    private void StepForceLayout()
    {
        List<GameObject> nodes = new List<GameObject>(nodeRegistry.Values);
        Dictionary<GameObject, Vector3> forces = new Dictionary<GameObject, Vector3>(nodes.Count);

        foreach (GameObject n in nodes)
        {
            forces[n] = Vector3.zero;
        }

        for (int i = 0; i < nodes.Count; i++)
        {
            for (int j = i + 1; j < nodes.Count; j++)
            {
                Vector3 delta = nodes[i].transform.position - nodes[j].transform.position;
                float distSqr = Mathf.Max(delta.sqrMagnitude, 0.01f);
                Vector3 repulse = delta.normalized * (repulsionStrength / distSqr);
                forces[nodes[i]] += repulse;
                forces[nodes[j]] -= repulse;
            }
        }

        foreach (EdgeLink edge in activeEdges)
        {
            if (edge.source == null || edge.target == null) continue;
            GameObject sObj = edge.source.gameObject;
            GameObject tObj = edge.target.gameObject;
            if (!forces.ContainsKey(sObj) || !forces.ContainsKey(tObj)) continue;

            Vector3 delta = edge.target.position - edge.source.position;
            float dist = delta.magnitude;
            if (dist < 0.0001f) continue;

            float stretch = dist - desiredEdgeLength;
            Vector3 pull = delta.normalized * (stretch * springStrength);
            forces[sObj] += pull;
            forces[tObj] -= pull;
        }

        foreach (GameObject n in nodes)
        {
            XRGrabInteractable grab = n.GetComponent<XRGrabInteractable>();
            if (grab != null && grab.isSelected)
            {
                nodeVelocities[n] = Vector3.zero;
                continue;
            }

            Vector3 vel = (nodeVelocities[n] + forces[n] * Time.deltaTime) * damping;
            nodeVelocities[n] = vel;
            n.transform.position += vel * Time.deltaTime;
        }
    }

    private void SyncEdgesToNodes()
    {
        for (int i = activeEdges.Count - 1; i >= 0; i--)
        {
            EdgeLink edge = activeEdges[i];
            if (edge.line == null || edge.source == null || edge.target == null)
            {
                activeEdges.RemoveAt(i);
                continue;
            }

            edge.line.SetPosition(0, edge.source.position);
            edge.line.SetPosition(1, edge.target.position);
        }
    }
}