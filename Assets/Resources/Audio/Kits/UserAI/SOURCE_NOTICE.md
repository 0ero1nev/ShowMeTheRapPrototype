# Neon Dust prototype source

`NeonDustOneShot.wav` and `NeonDustReferenceLoop.wav` were derived from the
user-supplied file `cdd3fe98c98b44ff80cf51157a7f5406.mp3`.

Processing:

- Demucs `htdemucs` two-stem separation (`drums` / `no_drums`)
- selected from the non-drum stem at approximately 19.737 seconds
- high-pass filtering, fades, loudness normalization and PCM WAV export
- five time-preserving pitch lanes at -7, -3, 0, +4 and +7 semitones

These assets are approved for prototype evaluation only. Before a commercial
build ships, retain proof that the source AI music platform grants commercial
game use for this generation.
