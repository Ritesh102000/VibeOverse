# Performance Guidelines

## Runtime Direction

Balance visual quality, gameplay feel, development speed, and stable frame
pacing. Set concrete performance targets only after profiling representative
standalone builds on the intended hardware.

## Rules

- Use URP.
- Choose art resolution and model detail to support the approved visual style.
- Use LODs, occlusion, batching, and streaming where profiling shows a benefit.
- Pool repeated simulation objects when it improves frame pacing or stability.
- Keep imported art behind project-owned prefabs so assets remain replaceable.
- Profile representative gameplay at each milestone.
- Optimize measured bottlenecks instead of imposing speculative asset caps.

## First Performance Review

The first playable build should prove:

- stable movement and camera behavior
- multiplayer synchronization at the current target player count
- one representative district loaded
- acceptable frame rate and frame pacing on the development Mac
- no recurring stalls, runaway allocations, or gameplay-breaking errors
