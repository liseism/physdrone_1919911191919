using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class WaterWave : MonoBehaviour
{

    [Tooltip("verts")]
    public int resolution = 100;

    [Tooltip("plane size")]
    public float size = 10f;
    [Tooltip("max height of wave")]
    public float amplitude = 0.1f;

    [Tooltip("oscillation speed")]
    public float frequency = 0.3f;

    [Tooltip("wavelength")]
    public float wavelength = 1.98f;

    [Tooltip("phase anglöe")]
    public float phaseAngle = 0.0f;

    [Tooltip("switch direction")]
    public bool direction = true;

    [Tooltip("Cross-axis contribution to the wave position; nonzero values create diagonal waves.")]
    public float diagonalOffset = 0f;

    [Tooltip("Rotate the wave direction over time.")]
    public bool rotateWaveDirection = false;

    [Tooltip("Wave direction rotation speed in degrees per second.")]
    public float waveDirectionRotationSpeed = 5f;

    [Header("crate buoyancy")]
    [Min(0f)] public float buoyancyStrength = 20f;
    [Min(0f)] public float verticalDamping = 4f;

    [Header("validation logging")]
    public bool logwavestuff = false;
    private Mesh mesh;
    private Vector3[] baseVertices;
    private Vector3[] vertices;
    private readonly List<Rigidbody> crateBodies = new List<Rigidbody>();
    private float timer = 0.0f;
    private float logTimer = 0f;

    void Start()
    {
        mesh = GetComponent<MeshFilter>().mesh;
        GenerateMesh();
        baseVertices = mesh.vertices;
        vertices = new Vector3[baseVertices.Length];

        foreach (Rigidbody body in FindObjectsByType<Rigidbody>())
        {
            if (HasCrateTag(body.transform))
                crateBodies.Add(body);
        }
    }

    void GenerateMesh()
    {
        Vector3[] verts = new Vector3[(resolution+1)*(resolution+1)];
        Vector2[] uv = new Vector2[verts.Length];
        for (int z = 0; z <= resolution; z++)
        {
            for (int x = 0; x <= resolution; x++)
            {
                int i = z * (resolution + 1) + x;
                float xPos = ((float)x/resolution-0.5f)*size;
                float zPos = ((float)z/resolution-0.5f)*size;
                verts[i] = new Vector3(xPos, 0, zPos);
                uv[i] = new Vector2((float)x/resolution,(float)z/resolution);
            }
        }

        int[] triangles = new int[resolution * resolution * 6];
        int vert = 0;
        int tris = 0;
        for (int z = 0; z < resolution; z++)
        {
            for (int x = 0; x < resolution; x++)
            {
                triangles[tris+0] = vert+0;
                triangles[tris+1] = vert+resolution+1;
                triangles[tris+2] = vert+1;
                triangles[tris+3] = vert+1;
                triangles[tris+4] = vert+resolution+1;
                triangles[tris+5] = vert+resolution+2;

                vert++;
                tris += 6;
            }
            vert++;
        }

        mesh.Clear();
        mesh.vertices = verts;
        mesh.triangles = triangles;
        mesh.uv = uv;
        mesh.RecalculateNormals();
    }

    void Update()
    {
        timer += Time.deltaTime;
        GetWaveDirection(out float waveDirectionX, out float waveDirectionZ);
        for (int i = 0; i < baseVertices.Length; i++)
        {
            Vector3 vertex = baseVertices[i];
            float position = GetWavePosition(
                vertex.x, vertex.z, waveDirectionX, waveDirectionZ);

            // y(t) = A*sin((2*PI/half life 2 symbol)*x-2*PI*f*t+phase angle)
            float k = (2*Mathf.PI)/wavelength;
            float omega = 2*Mathf.PI*frequency;
            float waveInput = (k*position)-(omega*timer)+phaseAngle;
            vertex.y = amplitude * Mathf.Sin(waveInput);

            vertices[i] = vertex;
        }

        mesh.vertices = vertices;
        
        mesh.RecalculateNormals();

        if (logwavestuff) logging();
    }

    void FixedUpdate()
    {
        if (buoyancyStrength <= 0f && verticalDamping <= 0f)
            return;

        GetWaveDirection(out float waveDirectionX, out float waveDirectionZ);
        foreach (Rigidbody body in crateBodies)
        {
            if (body == null || body.isKinematic)
                continue;

            Vector3 localPosition = transform.InverseTransformPoint(body.worldCenterOfMass);
            if (Mathf.Abs(localPosition.x) > size * 0.5f ||
                Mathf.Abs(localPosition.z) > size * 0.5f)
                continue;

            float wavePosition = GetWavePosition(
                localPosition.x, localPosition.z, waveDirectionX, waveDirectionZ);
            float waveNumber = 2f * Mathf.PI / wavelength;
            float angularFrequency = 2f * Mathf.PI * frequency;
            float surfaceLocalY = amplitude *
                Mathf.Sin(waveNumber * wavePosition - angularFrequency * timer + phaseAngle);
            float surfaceWorldY = transform.TransformPoint(
                new Vector3(localPosition.x, surfaceLocalY, localPosition.z)).y;
            float depth = surfaceWorldY - body.worldCenterOfMass.y;

            if (depth <= 0f)
                continue;

            float verticalAcceleration =
                depth * buoyancyStrength - body.linearVelocity.y * verticalDamping;
            body.AddForce(Vector3.up * verticalAcceleration, ForceMode.Acceleration);
        }
    }

    void GetWaveDirection(out float xDirection, out float zDirection)
    {
        xDirection = direction ? diagonalOffset : 1f;
        zDirection = direction ? 1f : diagonalOffset;

        if (rotateWaveDirection)
        {
            float angle = timer * waveDirectionRotationSpeed * Mathf.Deg2Rad;
            float cosine = Mathf.Cos(angle);
            float sine = Mathf.Sin(angle);
            float rotatedX = xDirection * cosine - zDirection * sine;
            zDirection = xDirection * sine + zDirection * cosine;
            xDirection = rotatedX;
        }

        float scale = Mathf.Sqrt(xDirection * xDirection + zDirection * zDirection);
        xDirection /= scale;
        zDirection /= scale;
    }

    float GetWavePosition(float x, float z, float xDirection, float zDirection)
    {
        return x * xDirection + z * zDirection;
    }

    bool HasCrateTag(Transform candidate)
    {
        while (candidate != null)
        {
            if (candidate.CompareTag("crate"))
                return true;

            candidate = candidate.parent;
        }

        return false;
    }

    void logging() 
    {
        logTimer += Time.deltaTime;
        if (logTimer < 0.5f) return;
        logTimer = 0f;
        float trackedY = vertices[0].y; // first vert is fine
        Debug.Log($"t={timer:F2}s height={trackedY:F3} and should be ±{amplitude} with period {1f/frequency:F2}s");

        int mid = resolution / 2;
        int peaks = 0;
        float firstPeak = 0f, lastPeak = 0f;
        for (int sample = 1; sample < resolution; sample++)
        {
            int i = direction
                ? sample * (resolution + 1) + mid
                : mid * (resolution + 1) + sample;
            int previous = direction ? i - resolution - 1 : i - 1;
            int next = direction ? i + resolution + 1 : i + 1;
            if (vertices[i].y > vertices[previous].y &&
                vertices[i].y > vertices[next].y &&
                vertices[i].y > amplitude * 0.9f)
            {
                float peakPosition = direction ? baseVertices[i].z : baseVertices[i].x;
                if (peaks == 0) firstPeak = peakPosition;
                lastPeak = peakPosition;
                peaks++;
            }
        }

        if (peaks >= 2)
        {
            Debug.Log($"wavelength {peaks} peaks, measured lambda {(lastPeak - firstPeak) / (peaks - 1):F2}m (expect {wavelength}m)");
        }
        else
        {
            Debug.LogWarning($"Water wavelength validation found only {peaks} peak(s); at least two are required to measure wavelength.");
        }
    }
}