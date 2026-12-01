using UnityEngine;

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

    [Header("validation logging")]
    public bool logwavestuff = false;
    private Mesh mesh;
    private Vector3[] baseVertices;
    private Vector3[] vertices;
    private float timer = 0.0f;
    private float logTimer = 0f;
        void Start()
    {
        mesh = GetComponent<MeshFilter>().mesh;
        GenerateMesh();
        baseVertices = mesh.vertices;
        vertices = new Vector3[baseVertices.Length];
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
        for (int i = 0; i < baseVertices.Length; i++)
        {
            Vector3 vertex = baseVertices[i];
            float position = direction ? vertex.z : vertex.x;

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

    void logging() 
    {
        logTimer += Time.deltaTime;
        if (logTimer < 0.5f) return;
        logTimer = 0f;
        float trackedY = vertices[0].y; // first vert is fine
        Debug.Log($"t={timer:F2}s height={trackedY:F3} and should be ±{amplitude} with period {1f/frequency:F2}s");

        int midRow = (resolution/2)*(resolution+1);
        int peaks = 0;
        float firstPeak = 0f, lastPeak = 0f;
        for (int x = 1; x < resolution; x++)
        {
            int i = midRow + x;
            if (vertices[i].y>vertices[i-1].y&&vertices[i].y>vertices[i+1].y&&vertices[i].y>amplitude*0.9f)
            {
                if (peaks == 0) firstPeak = baseVertices[i].x;
                lastPeak = baseVertices[i].x;
                peaks++;
            }
        }

        Debug.Log($"wavelenght {peaks} peaks, measured lambda {(lastPeak-firstPeak)/(peaks-1):F2}m (expect {wavelength}m)");
    }
}