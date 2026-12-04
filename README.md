Physics Drone Game.

This group:
The illustrious Lise Kjellman, Erik Leppänen

Water waves validation:
Every 0.5 seconds, the logger reports elapsed time, a sample vertex height
(expected to stay within `±amplitude`), and the expected period (`1 / frequency`).
It also finds near-crest peaks along the configured wave direction and estimates
the wavelength from their spacing. Compare this measurement with the configured
`wavelength`; use a large enough `size` and `resolution` to produce at least two
detectable peaks.

This validates the generated wave mesh and its measurements; it does not simulate
or validate fluid forces, buoyancy, or crate floating.

Rope validation:
todo


Drone Physics validation:
todo