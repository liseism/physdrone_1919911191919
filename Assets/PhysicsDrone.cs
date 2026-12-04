using System.Collections;
using System.Text;
using UnityEngine;

/// <summary>
/// Rigidbody-based drone.
///   W / S         : climb / descend (adds / removes collective thrust)
///   Arrow keys    : tilt forward / back / left / right
///   V             : run the built-in physics validation (see "Validation" below)
///
/// Physics: the rotors produce a single thrust force (in Newtons) along the drone's own
/// UP axis. Tilting therefore really redirects thrust and the drone accelerates sideways.
/// The only "assist" is that collective thrust is divided by cos(tilt), so the vertical
/// component of thrust still cancels gravity (altitude hold) while tilted:
///
///        T = m * g / cos(tilt)          e.g. m = 2 kg, 20 deg  ->  T = 2 * 9.81 / 0.940 = 20.9 N
///
/// During normal flight, the controller adds dynamic springband and attached crate mass
/// to the drone's nominal mass. Validation mode isolates its simulated crate-mass test.
///
/// Setup: attach to a GameObject with a Rigidbody and a collider. Gravity should be ON.
/// Uses the legacy Input Manager (Project Settings > Player > Active Input Handling
/// = "Input Manager (Old)" or "Both").
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PhysicsDrone : MonoBehaviour
{
    [Header("Tilt")]
    [Tooltip("Maximum total tilt away from vertical, in degrees.")]
    public float maxTiltAngle = 35f;
    [Tooltip("How fast tilt input ramps up when a key is held (input units / sec).")]
    public float tiltResponse = 2.0f;
    [Tooltip("How fast the drone levels off when no arrow key is pressed (input units / sec).")]
    public float levelingRate = 1.2f;

    [Header("Attitude controller (flight controller)")]
    [Tooltip("Angular acceleration per unit of attitude error.")]
    public float attitudeKp = 40f;
    [Tooltip("Angular damping. ~2*sqrt(Kp) is critically damped.")]
    public float attitudeKd = 12.6f;
    [Tooltip("Extra restoring acceleration per degree beyond maxTiltAngle (safety net vs. flipping).")]
    public float hardLimitGain = 4f;

    [Header("Yaw lock")]
    [Tooltip("Restoring angular acceleration per radian of yaw error.")]
    public float yawLockKp = 8f;
    [Tooltip("Angular damping along the world Y axis.")]
    public float yawLockKd = 4f;

    [Header("Thrust")]
    [Tooltip("Max total thrust as a multiple of the combined drone, band, and attached-crate weight.")]
    public float thrustToWeight = 2.5f;
    [Tooltip("Extra vertical acceleration (m/s^2) at full W / S.")]
    public float climbAcceleration = 8f;
    [Tooltip("Lowest cos(tilt) used when compensating thrust (avoids huge thrust at extreme tilt).")]
    public float minTiltCos = 0.5f;

    [Header("Altitude hold (PID, expressed as acceleration of the nominal mass)")]
    public float altKp = 6f;
    public float altKi = 2f;
    public float altKd = 4f;
    public float altIntegralLimit = 5f;
    [Tooltip("When W/S is released, hold altitude at (current + vy * lookahead) so it brakes smoothly.")]
    public float holdLookahead = 0.3f;

    [Header("Safety")]
    [Tooltip("Hard cap on vertical speed (m/s). Also used to ignore collision depenetration spikes.")]
    public float maxVerticalSpeed = 6f;
    [Tooltip("Max speed (m/s) at which Unity may push overlapping colliders apart. Keep low.")]
    public float maxDepenetrationSpeed = 1f;

    [Header("Aerodynamic drag")]
    public float linearDrag = 0.4f;
    public float quadraticDrag = 0.02f;

    [Header("Validation (press V in play mode, or right-click the component > Run Physics Validation)")]
    public KeyCode validationKey = KeyCode.V;
    [Tooltip("Tilt angle used for the validation hover tests (degrees).")]
    public float testTiltDegrees = 20f;
    [Tooltip("Extra payload mass for the crate test (kg).")]
    public float testCrateMass = 0.5f;
    [Tooltip("How long thrust and altitude are logged per test case (s).")]
    public float testMeasureSeconds = 10f;
    [Tooltip("The drone is lifted this far before testing so it is airborne (m).")]
    public float testLiftHeight = 3f;
    [Tooltip("Allowed deviation of measured thrust from m*g/cos(tilt), in percent.")]
    public float thrustTolerancePercent = 3f;
    [Tooltip("Allowed altitude deviation during the measurement window (m).")]
    public float altitudeToleranceMeters = 0.05f;
    [Tooltip("Largest allowed temporary sink (m) before the crate test counts as failed.")]
    public float maxAllowedSagMeters = 0.5f;
    [Tooltip("Run the validation faster. Results are identical because physics uses fixed steps.")]
    public float testTimeScale = 1f;

    [Header("Debug")]
    public bool showHud = true;

    // ------------------------------------------------------------------------------------

    Rigidbody rb;
    SpringBand[] springBands;
    float nominalMass;
    float startingYaw;

    // input
    float climbInput;
    Vector2 rawTilt;       // x = roll (right +), y = pitch (forward +)
    Vector2 smoothTilt;

    // altitude hold state
    bool holding;
    float targetAltitude;
    float altIntegral;

    // telemetry
    float lastThrustN;
    bool lastThrustSaturated;

    // validation state
    bool testMode;
    Vector2 testTilt;
    Coroutine validationRoutine;
    string validationReport = "";
    Recorder caseRec, windowRec;

    Vector3 Velocity
    {
#if UNITY_6000_0_OR_NEWER
        get { return rb.linearVelocity; }
        set { rb.linearVelocity = value; }
#else
        get { return rb.velocity; }
        set { rb.velocity = value; }
#endif
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = true;
        rb.centerOfMass = Vector3.zero;
        rb.maxDepenetrationVelocity = maxDepenetrationSpeed;   // gentle un-sticking from overlaps
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        nominalMass = rb.mass;
        springBands = GetComponentsInChildren<SpringBand>();
        startingYaw = rb.rotation.eulerAngles.y;
    }

    void Update()
    {
        if (showHud && Input.GetKeyDown(validationKey) && validationRoutine == null)
            RunValidation();

        // W / S
        climbInput = 0f;
        if (Input.GetKey(KeyCode.W)) climbInput += 1f;
        if (Input.GetKey(KeyCode.S)) climbInput -= 1f;

        // Arrow keys
        float pitch = 0f, roll = 0f;
        if (Input.GetKey(KeyCode.UpArrow))    pitch += 1f;
        if (Input.GetKey(KeyCode.DownArrow))  pitch -= 1f;
        if (Input.GetKey(KeyCode.RightArrow)) roll  += 1f;
        if (Input.GetKey(KeyCode.LeftArrow))  roll  -= 1f;

        rawTilt = Vector2.ClampMagnitude(new Vector2(roll, pitch), 1f);

        // During validation the test drives the drone, not the keyboard.
        if (testMode)
        {
            climbInput = 0f;
            rawTilt = testTilt;
        }
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        float controlMass = nominalMass;
        if (!testMode)
        {
            foreach (SpringBand springBand in springBands)
            {
                if (springBand != null)
                {
                    controlMass += springBand.GetSupportedMass();
                }
            }

            rb.mass = controlMass;
        }

        // ---------- Smooth tilt command (ramps up on input, ramps back to 0 = auto level) ----------
        float rate = rawTilt.sqrMagnitude > 0.0001f ? tiltResponse : levelingRate;
        smoothTilt = Vector2.MoveTowards(smoothTilt, rawTilt, rate * dt);

        // ---------- Attitude control ----------
        // Tilt direction expressed in a yaw-only frame so "forward" is where the drone faces.
        Quaternion yawRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Vector3 dir = yawRot * new Vector3(smoothTilt.x, 0f, smoothTilt.y);
        float mag = Mathf.Min(dir.magnitude, 1f);
        Vector3 dirN = mag > 1e-4f ? dir.normalized : Vector3.zero;

        float tiltRad = mag * maxTiltAngle * Mathf.Deg2Rad;
        // Desired "up" axis of the drone: thrust points toward dirN by tiltRad. Never exceeds maxTiltAngle.
        Vector3 desiredUp = Vector3.up * Mathf.Cos(tiltRad) + dirN * Mathf.Sin(tiltRad);

        Vector3 up = transform.up;
        Vector3 torque = Vector3.Cross(up, desiredUp) * attitudeKp - rb.angularVelocity * attitudeKd;

        // Safety net: if we are somehow beyond the limit, push back toward vertical.
        float tiltDeg = Vector3.Angle(up, Vector3.up);
        if (tiltDeg > maxTiltAngle)
        {
            Vector3 restore = Vector3.Cross(up, Vector3.up).normalized;
            torque += restore * (tiltDeg - maxTiltAngle) * hardLimitGain;
        }

        float yawError = Mathf.DeltaAngle(startingYaw, transform.eulerAngles.y) * Mathf.Deg2Rad;
        float yawRate = Vector3.Dot(rb.angularVelocity, Vector3.up);
        torque += Vector3.up * (-yawError * yawLockKp - yawRate * yawLockKd);

        rb.AddTorque(torque, ForceMode.Acceleration);

        // ---------- Thrust / altitude hold ----------
        float g = Physics.gravity.magnitude;
        float cosTilt = Mathf.Max(Vector3.Dot(up, Vector3.up), minTiltCos);
        float y = rb.position.y;
        float vy = Velocity.y;

        float verticalAccel;   // desired vertical acceleration command including the g feed-forward
        if (Mathf.Abs(climbInput) > 0.01f)
        {
            // Manual climb / descend
            holding = false;
            verticalAccel = g + climbInput * climbAcceleration;
        }
        else
        {
            // Altitude hold
            if (!holding)
            {
                float vyClamped = Mathf.Clamp(vy, -maxVerticalSpeed, maxVerticalSpeed);
                targetAltitude = y + vyClamped * holdLookahead;
                altIntegral = 0f;
                holding = true;
            }

            float err = targetAltitude - y;
            altIntegral = Mathf.Clamp(altIntegral + err * dt, -altIntegralLimit, altIntegralLimit);
            float pid = altKp * err + altKi * altIntegral - altKd * vy;
            verticalAccel = g + pid;
        }

        // Vertical speed limiter: stop adding lift above the cap, stop pushing down below it.
        if (vy > maxVerticalSpeed)
            verticalAccel = Mathf.Min(verticalAccel, g - (vy - maxVerticalSpeed) * altKd);
        else if (vy < -maxVerticalSpeed)
            verticalAccel = Mathf.Max(verticalAccel, g + (-vy - maxVerticalSpeed) * altKd);

        // Thrust in Newtons, scaled for the current supported load.
        // Only the vertical component of thrust fights gravity, so scale up when tilted: T = m*g / cos(tilt).
        float requestedThrust = controlMass * verticalAccel / cosTilt;
        float maxThrustN = controlMass * g * thrustToWeight;
        float thrustN = Mathf.Clamp(requestedThrust, 0f, maxThrustN);
        lastThrustSaturated = requestedThrust > maxThrustN || requestedThrust < 0f;
        lastThrustN = thrustN;

        // Thrust acts along the drone's own up axis -> tilting produces real lateral acceleration.
        rb.AddForce(up * thrustN, ForceMode.Force);

        // ---------- Drag ----------
        Vector3 v = Velocity;
        Vector3 dragAccel = -(linearDrag * v + quadraticDrag * v.magnitude * v);
        rb.AddForce(dragAccel, ForceMode.Acceleration);

        // ---------- Validation telemetry ----------
        if (caseRec != null) caseRec.Add(y, thrustN, tiltDeg, lastThrustSaturated);
        if (windowRec != null) windowRec.Add(y, thrustN, tiltDeg, lastThrustSaturated);
    }

    // ====================================================================================
    //  PHYSICS VALIDATION
    //
    //  Expected   : T = m * g / cos(tilt), altitude stays constant while tilted with no W/S.
    //  Measurement: tilt with no W/S, log thrust and altitude for testMeasureSeconds.
    //  Comparison : thrust within tolerance of expectation? altitude change only a few cm?
    //               With a crate (extra mass): how far does it sink, and does it recover?
    // ====================================================================================

    [ContextMenu("Run Physics Validation")]
    public void RunValidation()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Drone validation] Enter play mode first.");
            return;
        }
        if (validationRoutine != null) return;
        validationRoutine = StartCoroutine(ValidationRoutine());
    }

    IEnumerator ValidationRoutine()
    {
        testMode = true;
        float prevTimeScale = Time.timeScale;
        Time.timeScale = Mathf.Max(0.1f, testTimeScale);

        float g = Physics.gravity.magnitude;
        var sb = new StringBuilder();
        sb.AppendLine("=== DRONE PHYSICS VALIDATION ===");
        sb.AppendLine($"Drone mass m = {nominalMass:F2} kg, g = {g:F2} m/s^2, max thrust = {nominalMass * g * thrustToWeight:F1} N");
        sb.AppendLine($"No W/S pressed. Logging {testMeasureSeconds:F0} s per case.");
        Debug.Log(sb.ToString());
        validationReport = sb.ToString() + "\n(running...)";

        // Make sure the drone is airborne.
        transform.position += Vector3.up * testLiftHeight;
        Physics.SyncTransforms();

        int passed = 0, total = 0;

        // 1) Baseline hover, 2) tilted hover, 3) maximum tilt, 4) tilted hover with crate
        yield return RunCase("Level hover", 0f, 0f, 3f, sb, r => { total++; if (r) passed++; });
        yield return RunCase($"Tilt {testTiltDegrees:F0}\u00B0", testTiltDegrees, 0f, 3f, sb, r => { total++; if (r) passed++; });
        yield return RunCase($"Max tilt {maxTiltAngle:F0}\u00B0", maxTiltAngle, 0f, 3f, sb, r => { total++; if (r) passed++; });
        yield return RunCase($"Tilt {testTiltDegrees:F0}\u00B0 + crate {testCrateMass:F2} kg", testTiltDegrees, testCrateMass, 8f, sb, r => { total++; if (r) passed++; });

        // Restore
        rb.mass = nominalMass;
        testTilt = Vector2.zero;
        testMode = false;
        caseRec = null;
        windowRec = null;
        Time.timeScale = prevTimeScale;

        sb.AppendLine($"=== RESULT: {passed}/{total} cases passed ===");
        Debug.Log($"[Drone validation] RESULT: {passed}/{total} cases passed");
        validationReport = sb.ToString();
        validationRoutine = null;
    }

    IEnumerator RunCase(string label, float tiltDeg, float crateMass, float settleSeconds,
                        StringBuilder sb, System.Action<bool> done)
    {
        float g = Physics.gravity.magnitude;

        // Reset to a clean hover at the current altitude (keep heading and position).
        rb.rotation = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);
        Velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        smoothTilt = Vector2.zero;
        testTilt = Vector2.zero;
        rb.mass = nominalMass + crateMass;       // the controller does NOT know about the crate
        holding = true;
        targetAltitude = rb.position.y;
        altIntegral = 0f;
        yield return new WaitForFixedUpdate();

        float target = targetAltitude;
        testTilt = new Vector2(0f, Mathf.Clamp01(tiltDeg / maxTiltAngle));   // pitch forward, no W/S
        caseRec = new Recorder(target);
        windowRec = null;

        float t = 0f, totalTime = settleSeconds + testMeasureSeconds, nextLog = 1f;
        while (t < totalTime)
        {
            yield return new WaitForFixedUpdate();
            t += Time.fixedDeltaTime;
            if (t >= settleSeconds && windowRec == null) windowRec = new Recorder(target);

            if (t >= nextLog)
            {
                float tilt = Vector3.Angle(transform.up, Vector3.up);
                float y = rb.position.y;
                Debug.Log($"[Drone validation | {label}] t={t,4:F1}s  thrust={lastThrustN,6:F2} N  alt={y:F3} m ({(y - target) * 100f:+0.0;-0.0;0.0} cm)  tilt={tilt:F1}\u00B0" +
                          (t < settleSeconds ? "  (settling)" : ""));
                nextLog += 1f;
            }
        }

        // ---------- Evaluate ----------
        float totalMass = nominalMass + crateMass;
        float meanTilt = windowRec.MeanTilt;
        float cos = Mathf.Cos(meanTilt * Mathf.Deg2Rad);
        float expectedT = totalMass * g / cos;
        float measuredT = windowRec.MeanThrust;
        float errPct = (measuredT - expectedT) / expectedT * 100f;
        bool thrustOk = Mathf.Abs(errPct) <= thrustTolerancePercent && !windowRec.Saturated;

        float driftCm = windowRec.MaxDeviation * 100f;
        bool altOk = windowRec.MaxDeviation <= altitudeToleranceMeters;

        float sag = target - caseRec.MinAltitude;          // how far below the start altitude it dipped
        bool sank = sag > 0.02f;
        bool sagOk = sag <= maxAllowedSagMeters;

        bool pass = thrustOk && altOk && sagOk;

        sb.AppendLine($"--- {label} ---");
        sb.AppendLine($"Expected   : m = {totalMass:F2} kg, tilt {meanTilt:F1}\u00B0  ->  T = {totalMass:F2} \u00B7 {g:F2} / {cos:F3} = {expectedT:F1} N, altitude constant");
        sb.AppendLine($"Measured   : mean thrust {measuredT:F1} N, max altitude deviation {driftCm:F1} cm (window {testMeasureSeconds:F0} s)");
        sb.AppendLine($"Thrust     : {(thrustOk ? "PASS" : "FAIL")}  ({errPct:+0.0;-0.0;0.0} % vs expected, tolerance \u00B1{thrustTolerancePercent:F0} %" +
                      (windowRec.Saturated ? ", thrust SATURATED - cannot lift this load at this tilt" : "") + ")");
        sb.AppendLine($"Altitude   : {(altOk ? "PASS" : "FAIL")}  ({driftCm:F1} cm, tolerance {altitudeToleranceMeters * 100f:F0} cm)");
        if (crateMass > 0f)
            sb.AppendLine($"Crate      : {(sagOk ? "PASS" : "FAIL")}  " +
                          (sank ? $"sank {sag * 100f:F0} cm at worst, then " + (altOk ? "recovered to target" : "did NOT recover")
                                : "did not sink") +
                          $" (limit {maxAllowedSagMeters * 100f:F0} cm)");
        else
            sb.AppendLine($"Sink       : {(sagOk ? "PASS" : "FAIL")}  (worst dip {sag * 100f:F1} cm)");
        sb.AppendLine($"=> {(pass ? "PASS" : "FAIL")}");
        sb.AppendLine();

        Debug.Log($"[Drone validation | {label}] {(pass ? "PASS" : "FAIL")}  expected {expectedT:F1} N, measured {measuredT:F1} N ({errPct:+0.0;-0.0;0.0} %), alt deviation {driftCm:F1} cm, worst dip {sag * 100f:F1} cm");
        validationReport = sb.ToString() + "(running...)";

        caseRec = null;
        windowRec = null;
        done(pass);
    }

    class Recorder
    {
        readonly float target;
        int n;
        double sumThrust, sumTilt;
        public float MinAltitude = float.MaxValue;
        public float MaxDeviation;
        public bool Saturated;

        public Recorder(float target) { this.target = target; }

        public void Add(float y, float thrustN, float tiltDeg, bool saturated)
        {
            n++;
            sumThrust += thrustN;
            sumTilt += tiltDeg;
            if (y < MinAltitude) MinAltitude = y;
            float dev = Mathf.Abs(y - target);
            if (dev > MaxDeviation) MaxDeviation = dev;
            if (saturated) Saturated = true;
        }

        public float MeanThrust { get { return n > 0 ? (float)(sumThrust / n) : 0f; } }
        public float MeanTilt   { get { return n > 0 ? (float)(sumTilt / n) : 0f; } }
    }

    // ------------------------------------------------------------------------------------

    void OnGUI()
    {
        if (!showHud || rb == null) return;
        float tilt = Vector3.Angle(transform.up, Vector3.up);

        GUILayout.BeginArea(new Rect(10, 10, 640, Screen.height - 20));
        GUILayout.Label(
            $"Altitude: {rb.position.y:F2} m\n" +
            $"Thrust: {lastThrustN:F1} N   (mass {rb.mass:F2} kg)\n" +
            $"Tilt: {tilt:F1}\u00B0 / {maxTiltAngle:F0}\u00B0\n" +
            $"Alt hold: {(holding ? "ON  (target " + targetAltitude.ToString("F2") + " m)" : "off (manual thrust)")}\n" +
            $"[{validationKey}] run physics validation");
        if (!string.IsNullOrEmpty(validationReport))
            GUILayout.Label(validationReport);
        GUILayout.EndArea();
    }
}
