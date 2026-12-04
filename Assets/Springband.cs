using UnityEngine;
using System.Collections.Generic;

public class SpringBand : MonoBehaviour
{
    struct MagnetTarget
    {
        public Rigidbody body;
        public Vector3 cratePosition;
        public Vector3 position;
        public float surfaceDistance;
    }

    private bool logonce = false;
    [Header("band settings")]
    public int vertexCount = 6;
    public float spacing = 0.5f;
    public float mass = 1f;
    public float springConstant = 500f; 
    public float damper = 10f;          
    [Header("breaking")]
    [Min(0f)] public float maxAllowedForce = 100f;
    [Header("magnet")]
    [Min(0f)] public float magnetRange = 3f;
    [Min(0f)] public float magnetPullAcceleration = 80f;
    [Min(0f)] public float magnetDamping = 12f;
    [Min(0f)] public float magnetStickDistance = 0.25f;
    private bool magnetEnabled = true;
    public bool HasBrokenSegment { get; private set; }
    [Header("visual")]
    [Tooltip("Hide the vertex balls while keeping their colliders and physics active.")]
    public bool showVertices = true;
    [Tooltip("Keep the bottom vertex visible when the other vertex balls are hidden.")]
    public bool keepFinalVertexVisible = true;
    public float vertexRadius = 0.1f;
    public Material vertexMaterial;
    public float lineWidth = 0.05f;
    public Material lineMaterial;
    [Header("validation")]
    [Tooltip("Enable validation mode to check the springband's behavior against expected physics.")]
    public bool Validationmode = false;
    [Tooltip("Compare each rope segment's spring force with its expected static load once the rope settles. Do not move after starting and wait 6 seconds for the validation to complete.")]
    public bool validateRopeForce = false;


    private List<GameObject> vertices = new List<GameObject>();
    private List<Renderer> vertexRenderers = new List<Renderer>();
    private List<LineRenderer> segmentRenderers = new List<LineRenderer>();
    private bool[] connectedSegments;
    private HashSet<Rigidbody> attachedCrates = new HashSet<Rigidbody>();
    private Dictionary<Rigidbody, FixedJoint> crateJoints = new Dictionary<Rigidbody, FixedJoint>();
    private Material stressLineMaterial;
    private MaterialPropertyBlock segmentPropertyBlock;
    private int baseColorPropertyId;
    private int colorPropertyId;
    private GUIStyle controlsStyle;
    private float settleTimer = 0f;
    private float maxCurrentForce;
    private float ropeForceValidationTimer;
    private bool ropeForceValidationComplete;
    void Start()
    {
        GenerateBand();
    }

    void Update()
    {
        for (int i = 0; i < vertexRenderers.Count; i++)
        {
            bool shouldBeVisible = showVertices ||
                (keepFinalVertexVisible && i == vertexRenderers.Count - 1);
            Renderer vertexRenderer = vertexRenderers[i];
            if (vertexRenderer != null && vertexRenderer.enabled != shouldBeVisible)
                vertexRenderer.enabled = shouldBeVisible;
        }

        if (!Input.GetKeyDown(KeyCode.F)) return;

        magnetEnabled = !magnetEnabled;
        if (!magnetEnabled)
        {
            ReleaseCrates();
        }

        Debug.Log($"Springband magnet {(magnetEnabled ? "ON" : "OFF")}.", this);
    }

    void FixedUpdate()
    {
        ApplySpringForces();
        ApplyMagnetForces();

        if (Validationmode)
        {
            CheckValidation();
        }

        if (validateRopeForce)
        {
            CheckRopeForceValidation();
        }
        else
        {
            ropeForceValidationTimer = 0f;
            ropeForceValidationComplete = false;
        }

    }

    void GenerateBand()
    {
        segmentPropertyBlock = new MaterialPropertyBlock();
        baseColorPropertyId = Shader.PropertyToID("_BaseColor");
        colorPropertyId = Shader.PropertyToID("_Color");

        if (lineMaterial != null)
        {
            stressLineMaterial = new Material(lineMaterial);
            stressLineMaterial.color = Color.white;
        }

        connectedSegments = new bool[Mathf.Max(0, vertexCount - 1)];
        for (int i = 0; i < connectedSegments.Length; i++)
        {
            connectedSegments[i] = true;
            GameObject segmentObject = new GameObject($"RopeSegment_{i}");
            segmentObject.transform.SetParent(transform, false);
            LineRenderer segmentRenderer = segmentObject.AddComponent<LineRenderer>();
            segmentRenderer.positionCount = 2;
            segmentRenderer.startWidth = lineWidth;
            segmentRenderer.endWidth = lineWidth;
            segmentRenderer.startColor = Color.white;
            segmentRenderer.endColor = Color.white;
            if (stressLineMaterial != null) segmentRenderer.sharedMaterial = stressLineMaterial;
            segmentRenderers.Add(segmentRenderer);
        }

        List<Collider> droneColliders = new List<Collider>();
        foreach (PhysicsDrone drone in FindObjectsByType<PhysicsDrone>())
        {
            droneColliders.AddRange(drone.GetComponentsInChildren<Collider>());
        }

        for (int i = 0; i < vertexCount; i++)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = $"Vertex_{i}";
            sphere.transform.parent = transform;
            sphere.transform.localScale = Vector3.one * (vertexRadius * 2f);
            
            sphere.transform.position = transform.position - new Vector3(0, i * spacing, 0);

            Renderer sphereRenderer = sphere.GetComponent<Renderer>();
            if (vertexMaterial != null) sphereRenderer.material = vertexMaterial;
            sphereRenderer.enabled = showVertices || (keepFinalVertexVisible && i == vertexCount - 1);
            vertexRenderers.Add(sphereRenderer);

            Collider sphereCollider = sphere.GetComponent<Collider>();
            foreach (Collider droneCollider in droneColliders)
            {
                Physics.IgnoreCollision(sphereCollider, droneCollider);
            }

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

    void OnDestroy()
    {
        if (stressLineMaterial != null)
        {
            Destroy(stressLineMaterial);
        }
    }

    void ApplySpringForces()
    {
        float restLength = spacing;
        maxCurrentForce = 0f;

        for (int i = 0; i < vertices.Count - 1; i++)
        {
            if (!connectedSegments[i]) continue;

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
            float forceMagnitude = force.magnitude;
            maxCurrentForce = Mathf.Max(maxCurrentForce, forceMagnitude);
            float forceRatio = maxAllowedForce > 0f
                ? Mathf.Clamp01(forceMagnitude / maxAllowedForce)
                : (forceMagnitude > 0f ? 1f : 0f);
            Color forceColor = Color.Lerp(Color.green, Color.red, forceRatio);
            segmentPropertyBlock.Clear();
            segmentPropertyBlock.SetColor(baseColorPropertyId, forceColor);
            segmentPropertyBlock.SetColor(colorPropertyId, forceColor);
            segmentRenderers[i].SetPropertyBlock(segmentPropertyBlock);

            if (forceMagnitude > maxAllowedForce)
            {
                connectedSegments[i] = false;
                HasBrokenSegment = true;
                segmentRenderers[i].enabled = false;
                Debug.LogWarning(
                    $"Springband segment {i}-{i + 1} broke at {forceMagnitude:F1} N (limit {maxAllowedForce:F1} N).",
                    this);
                continue;
            }

            if (i > 0) // 0th is top so dont move it
            {
                rbA.AddForce(force); 
            }
            
            rbB.AddForce(-force);
        }

        for (int i = 0; i < connectedSegments.Length; i++)
        {
            if (!connectedSegments[i]) continue;

            segmentRenderers[i].SetPosition(0, vertices[i].transform.position);
            segmentRenderers[i].SetPosition(1, vertices[i + 1].transform.position);
        }
    }

    public float GetSupportedMass()
    {
        float supportedMass = 0f;
        for (int i = 1; i < vertices.Count; i++)
        {
            if (!connectedSegments[i - 1]) return supportedMass;

            Rigidbody vertexBody = vertices[i].GetComponent<Rigidbody>();
            if (vertexBody != null && !vertexBody.isKinematic)
            {
                supportedMass += vertexBody.mass;
            }
        }

        foreach (Rigidbody crateBody in attachedCrates)
        {
            if (crateBody != null)
            {
                supportedMass += crateBody.mass;
            }
        }

        return supportedMass;
    }

    void OnGUI()
    {
        float x = Mathf.Max(10f, Screen.width - 310f);
        GUI.Label(new Rect(x, 10f, 300f, 60f),
            $"Rope force limit: {maxAllowedForce:F1} N\n" +
            $"Largest current link force: {maxCurrentForce:F1} N\n" +
            $"Magnet: {(magnetEnabled ? "ON" : "OFF")}");

        if (controlsStyle == null)
        {
            controlsStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.LowerRight,
                fontSize = 14,
                normal = { textColor = Color.white }
            };
        }

        float controlsX = Mathf.Max(10f, Screen.width - 250f);
        GUI.Label(new Rect(controlsX, Screen.height - 70f, 240f, 60f),
            "W / S: Move vertically\nArrow keys: Tilt\nF: Activate / deactivate magnet",
            controlsStyle);
    }

    void ApplyMagnetForces()
    {
        if (!magnetEnabled || vertices.Count == 0 || magnetRange <= 0f) return;

        Rigidbody magnetBody = vertices[vertices.Count - 1].GetComponent<Rigidbody>();
        Vector3 magnetPosition = magnetBody.worldCenterOfMass;
        Collider[] nearbyColliders = Physics.OverlapSphere(
            magnetPosition, magnetRange, Physics.AllLayers, QueryTriggerInteraction.Collide);
        Dictionary<Rigidbody, MagnetTarget> crateTargets = new Dictionary<Rigidbody, MagnetTarget>();

        foreach (Collider nearbyCollider in nearbyColliders)
        {
            Rigidbody crateBody = nearbyCollider.attachedRigidbody;
            if (crateBody == null || crateBody.isKinematic || attachedCrates.Contains(crateBody) ||
                !HasCrateTag(nearbyCollider.transform))
            {
                continue;
            }

            MagnetTarget target = FindNearestMagnetTarget(nearbyCollider, magnetBody);
            if (!crateTargets.TryGetValue(crateBody, out MagnetTarget currentTarget) ||
                target.surfaceDistance < currentTarget.surfaceDistance)
            {
                crateTargets[crateBody] = target;
            }
        }

        foreach (KeyValuePair<Rigidbody, MagnetTarget> crate in crateTargets)
        {
            Rigidbody crateBody = crate.Key;
            MagnetTarget target = crate.Value;
            if (target.surfaceDistance <= magnetStickDistance)
            {
                AttachCrate(crateBody, target.body, target.cratePosition, target.position);
                continue;
            }

            Vector3 towardTarget = target.position - crateBody.worldCenterOfMass;
            if (towardTarget.sqrMagnitude <= 0.0001f) continue;

            Vector3 direction = towardTarget.normalized;
            Vector3 relativeVelocity = crateBody.linearVelocity - target.body.linearVelocity;
            float radialSpeed = Vector3.Dot(relativeVelocity, direction);
            float dampingAcceleration = Mathf.Clamp(
                radialSpeed * magnetDamping, -magnetPullAcceleration, magnetPullAcceleration);
            Vector3 acceleration = direction * (magnetPullAcceleration - dampingAcceleration);
            crateBody.AddForce(acceleration, ForceMode.Acceleration);
        }
    }

    MagnetTarget FindNearestMagnetTarget(Collider crateCollider, Rigidbody magnetBody)
    {
        MagnetTarget nearestTarget = new MagnetTarget
        {
            body = magnetBody,
            cratePosition = crateCollider.ClosestPoint(magnetBody.worldCenterOfMass),
            position = magnetBody.worldCenterOfMass,
            surfaceDistance = Vector3.Distance(
                crateCollider.ClosestPoint(magnetBody.worldCenterOfMass),
                magnetBody.worldCenterOfMass)
        };

        foreach (Rigidbody attachedCrate in attachedCrates)
        {
            if (attachedCrate == null) continue;

            foreach (Collider attachedCollider in attachedCrate.GetComponentsInChildren<Collider>())
            {
                if (attachedCollider == null || !attachedCollider.enabled) continue;

                float surfaceDistance = GetColliderSurfaceDistance(
                    crateCollider, attachedCollider, out Vector3 cratePosition, out Vector3 targetPosition);
                if (surfaceDistance < nearestTarget.surfaceDistance)
                {
                    nearestTarget.body = attachedCrate;
                    nearestTarget.cratePosition = cratePosition;
                    nearestTarget.position = targetPosition;
                    nearestTarget.surfaceDistance = surfaceDistance;
                }
            }
        }

        Collider magnetCollider = magnetBody.GetComponent<Collider>();
        if (magnetCollider != null)
        {
            float surfaceDistance = GetColliderSurfaceDistance(
                crateCollider, magnetCollider, out Vector3 cratePosition, out Vector3 targetPosition);
            if (surfaceDistance < nearestTarget.surfaceDistance)
            {
                nearestTarget.cratePosition = cratePosition;
                nearestTarget.position = targetPosition;
                nearestTarget.surfaceDistance = surfaceDistance;
            }
        }

        return nearestTarget;
    }

    float GetColliderSurfaceDistance(
        Collider crateCollider, Collider targetCollider,
        out Vector3 cratePosition, out Vector3 targetPosition)
    {
        cratePosition = crateCollider.bounds.center;
        targetPosition = targetCollider.ClosestPoint(cratePosition);
        for (int i = 0; i < 2; i++)
        {
            cratePosition = crateCollider.ClosestPoint(targetPosition);
            targetPosition = targetCollider.ClosestPoint(cratePosition);
        }

        return Vector3.Distance(cratePosition, targetPosition);
    }

    void AttachCrate(
        Rigidbody crateBody, Rigidbody connectionBody,
        Vector3 crateContactPoint, Vector3 targetContactPoint)
    {
        FixedJoint joint = crateBody.gameObject.AddComponent<FixedJoint>();
        joint.connectedBody = connectionBody;
        joint.autoConfigureConnectedAnchor = false;
        Vector3 sharedAnchor = (crateContactPoint + targetContactPoint) * 0.5f;
        joint.anchor = crateBody.transform.InverseTransformPoint(sharedAnchor);
        joint.connectedAnchor = connectionBody.transform.InverseTransformPoint(sharedAnchor);
        joint.enableCollision = false;
        attachedCrates.Add(crateBody);
        crateJoints.Add(crateBody, joint);
    }

    void ReleaseCrates()
    {
        foreach (FixedJoint joint in crateJoints.Values)
        {
            if (joint == null) continue;

            Destroy(joint);
        }

        crateJoints.Clear();
        attachedCrates.Clear();
    }

    bool HasCrateTag(Transform candidate)
    {
        while (candidate != null)
        {
            if (candidate.CompareTag("crate")) return true;
            candidate = candidate.parent;
        }

        return false;
    }


    void CheckRopeForceValidation()
    {
        if (ropeForceValidationComplete)
            return;

        ropeForceValidationTimer += Time.fixedDeltaTime;
        if (ropeForceValidationTimer < 6f)
            return;

        Debug.Log("Springband rope force validation:", this);
        for (int i = 0; i < connectedSegments.Length; i++)
        {
            if (!connectedSegments[i])
            {
                Debug.LogWarning($"Segment {i}-{i + 1}: FAIL (segment is broken).", this);
                continue;
            }

            Rigidbody bodyA = vertices[i].GetComponent<Rigidbody>();
            Rigidbody bodyB = vertices[i + 1].GetComponent<Rigidbody>();
            float measuredForce = springConstant *
                Mathf.Abs(Vector3.Distance(bodyA.position, bodyB.position) - spacing);

            float expectedMass = 0f;
            int lastSupportedVertex = i + 1;
            expectedMass += bodyB.mass;
            while (lastSupportedVertex < vertices.Count - 1 &&
                   connectedSegments[lastSupportedVertex])
            {
                lastSupportedVertex++;
                expectedMass += vertices[lastSupportedVertex].GetComponent<Rigidbody>().mass;
            }

            foreach (Rigidbody crateBody in attachedCrates)
            {
                if (crateBody == null)
                    continue;

                int anchorIndex = FindRopeAnchorIndex(crateBody);
                if (anchorIndex > i && anchorIndex <= lastSupportedVertex)
                    expectedMass += crateBody.mass;
            }

            float expectedForce = expectedMass * Physics.gravity.magnitude;
            float tolerance = Mathf.Max(expectedForce * 0.2f, 0.1f);
            bool passed = Mathf.Abs(measuredForce - expectedForce) <= tolerance;
            Debug.Log(
                $"Segment {i}-{i + 1}: {(passed ? "PASS" : "FAIL")} - " +
                $"measured {measuredForce:F1} N, expected {expectedForce:F1} N " +
                $"(tolerance ±{tolerance:F1} N).",
                this);
        }

        ropeForceValidationComplete = true;
    }

    int FindRopeAnchorIndex(Rigidbody body)
    {
        HashSet<Rigidbody> visited = new HashSet<Rigidbody>();
        Rigidbody currentBody = body;

        while (currentBody != null && visited.Add(currentBody))
        {
            for (int i = 0; i < vertices.Count; i++)
            {
                if (vertices[i].GetComponent<Rigidbody>() == currentBody)
                    return i;
            }

            if (!crateJoints.TryGetValue(currentBody, out FixedJoint joint) || joint == null)
                return -1;

            currentBody = joint.connectedBody;
        }

        return -1;
    }

    void CheckValidation()
    {
        if (logonce) return;    
        settleTimer += Time.fixedDeltaTime;
        if (settleTimer < 6.0f) return;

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