# Mixer slot drop sound

Replaced the 180 ms rising electronic cue with a 75 ms dry, soft contact tap.
Placement gain is 0.52 (previously 0.76). Trash and completion sounds retain their previous synthesis and routing.

The attached WAV was exported from the actual Unity playback path with its AudioSource gain applied. It is a single placement sound, not a different preview synthesis.

Unity 6000.5.7f1 isolated QA project: 39 Mixing Desktop checks and 4 Mix Completion checks passed. Coverage includes endpoints, peak/step limits, fast decay, deterministic samples, source caching, hot-reload replacement, correct slot/trash routing, and no placement feedback on outside drops. Current source files match the tested copies.
