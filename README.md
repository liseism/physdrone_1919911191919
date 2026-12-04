# Physics Drone Game

## This group

The illustrious Lise Kjellman and Erik Leppänen


## Water waves validation

Every 0.5 seconds, the logger reports elapsed time, a sample vertex height
(expected to stay within `±amplitude`), and the expected period (`1 / frequency`).
It also finds near-crest peaks along the configured wave direction and estimates
the wavelength from their spacing. Compare this measurement with the configured
`wavelength`; use a large enough `size` and `resolution` to produce at least two
detectable peaks.

This validates the generated wave mesh and its measurements; it does not simulate
or validate fluid forces, buoyancy, or crate floating.

## Rope validation

The `SpringBand` component has two independent checks, both reported in the Unity
Console. Enable their bools in the Inspector:

- `Validationmode` checks the rope's static stretch after 6 seconds. It reports
  the measured and predicted top-link lengths, the bottom-link and total rope
  lengths, whether the top link is longer than the bottom link, and whether the
  top-link length is within 0.01 m of the Hooke's-law prediction. The prediction
  uses the weight of the rope's evenly-massed moving vertices and
  `F = springConstant * extension`. A matching top-link result and longer top
  link are consistent with a hanging spring rope under gravity; the reported
  total length is for inspection.
  
- `validateRopeForce` waits 6 seconds, then compares each intact segment's
  measured spring force (`springConstant * extension`) with the weight it
  supports. Expected load includes the rope vertices and any attached crates
  connected below that segment. Each segment reports PASS when the values are
  within 20% (with a minimum tolerance of 0.1 N); broken segments report FAIL.

Run the checks with the rope hanging still and avoid moving it while it settles.
Together, the length check and the per-segment load check show whether the
current rope's stretch and supporting forces agree with the simple spring and
static-gravity model. They validate this settled setup, not every dynamic
condition or material behavior.


## Drone Physics validation

Run the check in Play Mode by pressing `V` while `showHud` is enabled, or use
the PhysicsDrone component's context menu and select **Run Physics Validation**.
The validator takes control of the drone during the run, lifts it by
`testLiftHeight` (3 m by default), and runs four no-W/S hover cases:

1. Level hover
2. Hover at `testTiltDegrees` (20 degrees by default)
3. Hover at `maxTiltAngle`
4. Tilted hover with an extra simulated payload mass

Each case settles before collecting a `testMeasureSeconds` (10 s by default)
measurement window. The payload case settles for 8 seconds; the other cases
settle for 3 seconds. For each case, the expected thrust follows the force
balance for a tilted hover:

`T = total mass * gravity / cos(mean tilt)`

The report compares this with mean measured thrust. Thrust passes only when it
is within `thrustTolerancePercent` (3% by default) and the drone did not hit its
thrust limit. Altitude passes when its maximum deviation from the target during
the measurement window is within `altitudeToleranceMeters` (0.05 m by default).
The validator also checks that the deepest dip during the case stays within
`maxAllowedSagMeters` (0.5 m by default). A case passes only when all checks
pass; individual results and the final total are written to the Unity Console
and debug HUD.

The fourth case simulates a payload by increasing the drone Rigidbody's mass;
it does not attach a physical crate. The controller is not told about this
extra mass, so the case checks whether altitude hold recovers from the added
load. The four results provide evidence that thrust balance, tilt
compensation, altitude hold, and recovery behave as expected under these
controlled conditions. They are not a proof of correctness for every flight
condition, collision, or real crate/rope interaction.
