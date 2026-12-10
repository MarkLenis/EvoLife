# M3 quadruped sleep source

`M3WolfSleepSource.glb` is the wolf example from the M3 interoperable pets
repository. It contains authored quadruped `sleep` and `stay` actions. EvoLife
uses the `sleep` action's stand-to-prone, prone hold, and prone-to-stand
segments as the motion source for both licensed Quaternius `AnimalArmature`
rigs.

- Upstream: https://github.com/M3-org/pets/tree/main/examples/wolf
- Source file: `examples/wolf/wolf.glb`
- Upstream file SHA: `f60f40e1974936c9907fd7b2438a28f0de7ddb69`
- Downloaded file SHA-256: `0bff5d0676fb88a102fe38d7f91e57cc541580d615612a1692fc41835f44614a`
- License: MIT, copyright 2023 M3; see `LICENSE-M3-MIT.txt`
- Retrieved: 2026-08-26

The deterministic baker is `Tools/SleepClipBake/Bake-SleepClips.ps1`. It transfers
the source's joint motion as world-space deltas measured from its own standing
frame, so the two skeletons' very different local bone axes cannot swing a leg
around the wrong axis. It time-compresses the bed-down/get-up portions to the
gameplay phase durations and freezes one authored prone frame for the looping
hold.

Both rigs park their hooves and paws on IK target bones (`IKFrontLeg.*`,
`IKBackLeg.*`) parented to `AnimalArmature` rather than to the leg chain, so
rotation curves alone cannot carry the feet: they stay planted in the standing
pose while the folded legs move away from them, and the skin stretches between
the two into spider legs. The baker therefore drives those four bones by position
as well, re-anchoring each foot onto the ankle its leg actually ends at.

Two things then set the pose. The body drops by the same fraction of its own
standing torso height that the source's torso drops, and each leg's fold is
scaled until that leg's own foot tip reaches the ground - the source keeps all
four feet planted throughout, and solving per leg fits the motion to deer and
wolf proportions without a hand-tuned per-species constant.

Pose maths runs in the FBX's own right-handed space; only position curves are
converted on the way out, because Unity imports these rigs mirrored in X and at a
hundredth of the file's units (the armature root carries a matching 100x scale).
Rotations need no conversion - the same quaternion components read in Unity's
left-handed frame already describe the mirrored rotation.

Generated clips contain no scale curves, no `AnimalArmature` root curve, and no
root-motion data; the simulation/Animator root stays fixed. `PresentationAssetCli`
loads these clips rather than regenerating them, and the
`PresentationPolishTests` sleep-clip cases guard the invariants above.
