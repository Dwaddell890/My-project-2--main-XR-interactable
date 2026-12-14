using UnityEngine;
using TMPro;

public class NodeMetadata : MonoBehaviour
{
    [Header("Node Identification & Metrics")]
    public string ipAddress;
    public string bertTag;
    public string summary;
    public string severity;
    public string protocol;
    public float duration;

    [Header("XR UI Canvas Reference")]
    public GameObject worldSpaceCanvasPrefab;
    private GameObject activeCanvasInstance;
    private TextMeshProUGUI panelText;

    public void SetInfo(string ip, string bert, string behavioralSummary, string alertLevel, string proto, float dur)
    {
        ipAddress = ip;
        bertTag = bert;
        summary = behavioralSummary;
        severity = alertLevel;
        protocol = proto;
        duration = dur;
        gameObject.name = $"Node_{ip}";
    }

    public void OnXRSelectOrHover()
    {
        if (activeCanvasInstance == null && worldSpaceCanvasPrefab != null)
        {
            Vector3 canvasPos = transform.position + new Vector3(0, 0.35f, 0);
            activeCanvasInstance = Instantiate(worldSpaceCanvasPrefab, canvasPos, Quaternion.identity, transform);

            if (Camera.main != null)
            {
                activeCanvasInstance.transform.LookAt(Camera.main.transform);
                activeCanvasInstance.transform.Rotate(0, 180, 0);
            }

            panelText = activeCanvasInstance.GetComponentInChildren<TextMeshProUGUI>();
            if (panelText != null)
            {
                // Safely evaluate color outside the string interpolation
                string colorHex = (severity == "High") ? "red" : "cyan";

                panelText.text = "<b>IP:</b> " + ipAddress + "\n" +
                                 "<b>Severity:</b> <color=" + colorHex + ">" + severity + "</color>\n" +
                                 "<b>Protocol:</b> " + protocol + " | <b>Duration:</b> " + duration + "s\n" +
                                 "<b>BERT Tag:</b> " + bertTag + "\n\n" +
                                 "<b>Summary:</b> " + summary;
            }
        }
    }

    public void OnXRFocusExit()
    {
        if (activeCanvasInstance != null)
        {
            Destroy(activeCanvasInstance);
        }
    }
}