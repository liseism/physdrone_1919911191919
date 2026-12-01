using UnityEngine;
using System.Collections.Generic;

public class SpringBand : MonoBehaviour
{
    private bool logonce = false;
    [Header("band settings")]
    public int vertexCount = 6;
    public float spacing = 0.5f;
    public float mass = 1f;
    public float springConstant = 500f; 
    public float damper = 10f;          
    [Header("visual")]
    public float vertexRadius = 0.1f;
    public Material vertexMaterial;
    public float lineWidth = 0.05f;
    public Material lineMaterial;
    [Header("validation")]
    public bool Validationmode = false;


    private List<GameObject> vertices = new List<GameObject>();
    private LineRenderer lineRenderer;
    private float settleTimer = 0f;
    void Start()
    {
        GenerateBand();
    }

    void FixedUpdate()
    {
        ApplySpringForces();

        if (Validationmode)
        {
        CheckValidation();
        }

    }

    void GenerateBand()
    {
        lineRenderer = gameObject.AddComponent<LineRenderer>();
        lineRenderer.positionCount = vertexCount;
        lineRenderer.startWidth = lineWidth;
        lineRenderer.endWidth = lineWidth;
        if (lineMaterial != null) lineRenderer.material = lineMaterial;

        for (int i = 0; i < vertexCount; i++)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = $"Vertex_{i}";
            sphere.transform.parent = transform;
            sphere.transform.localScale = Vector3.one * (vertexRadius * 2f);
            
            sphere.transform.position = transform.position - new Vector3(0, i * spacing, 0);

            if (vertexMaterial != null) sphere.GetComponent<Renderer>().material = vertexMaterial;

            Rigidbody rb = sphere.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = damper;

            if (i == 0)
            {
                rb.isKinematic = true;
            }

            vertices.Add(sphere);
        }
    }

    void ApplySpringForces()
    {
        float restLength = spacing;

        for (int i = 0; i < vertices.Count - 1; i++)
        {
            Rigidbody rbA = vertices[i].GetComponent<Rigidbody>();
            Rigidbody rbB = vertices[i + 1].GetComponent<Rigidbody>();

            Vector3 posA = rbA.position;
            Vector3 posB = rbB.position;

            Vector3 direction = posB - posA;
            float currentLength = direction.magnitude;

            if (currentLength == 0) continue;

            Vector3 normalizedDir = direction / currentLength;


            float displacement = currentLength - restLength; // F = -k * x
            Vector3 force = springConstant * displacement * normalizedDir;

            if (i > 0) // 0th is top so dont move it
            {
                rbA.AddForce(force); 
            }
            
            rbB.AddForce(-force);
        }

        Vector3[] linePositions = new Vector3[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            linePositions[i] = vertices[i].transform.position;
        }
        lineRenderer.SetPositions(linePositions);
    }


 void CheckValidation()
    {
        if (logonce) return;    
        settleTimer += Time.fixedDeltaTime;
        if (settleTimer < 3.0f) return;

        // measure distances
        float[] distances = new float[vertices.Count - 1];
        float totalLength = 0f;
        for (int i = 0; i < vertices.Count - 1; i++)
        {
            distances[i] = Vector3.Distance(vertices[i].transform.position, vertices[i + 1].transform.position);
            totalLength += distances[i];
        }

        int N = vertexCount;
        float g = Mathf.Abs(Physics.gravity.y); // Usually 9.81
        float expectedStretch = (N - 1) * mass * g / springConstant;
        
        float predictedTotalLength = ((N - 1) * spacing) + expectedStretch;
        
        float predictedTopLinkLength = spacing + expectedStretch;
        float actualTopLinkLength = distances[0];

        Debug.Log($"elastic band validation");
        Debug.Log($"Top link distance:    {actualTopLinkLength:F4} m (predicted: {predictedTopLinkLength:F4} m)");
        Debug.Log($"Bottom link distance: {distances[distances.Length - 1]:F4} m (rest length: {spacing:F4} m)");
        Debug.Log($"Total rope length:    {totalLength:F4} m (predicted: {predictedTotalLength:F4} m)");
        
        bool isTopLongest = distances[0] > distances[distances.Length - 1];
        Debug.Log($"{(isTopLongest ? "top link is longest and bottom shortest" : "not longest and shortest")}");
        
        float errorMargin = 0.01f;
        bool hookeLawMatches = Mathf.Abs(actualTopLinkLength - predictedTopLinkLength) < errorMargin;
        Debug.Log($"{(hookeLawMatches ? "top link matches hooks law" : "top link does not match hookes law")}");

        logonce = true;
    }

}