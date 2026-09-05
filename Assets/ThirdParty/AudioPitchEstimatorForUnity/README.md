# AudioPitchEstimatorForUnity offline adapter

Source: https://github.com/nakakq/AudioPitchEstimatorForUnity

Pinned upstream commit: `274830be67e0c45002489e19d9af1e81673a8e50`

License: Unlicense (see `LICENSE`).

The upstream component estimates pitch from a playing Unity `AudioSource` via
`GetSpectrumData`. For the standalone WAV A/B diagnostic, this project keeps
the upstream SRH scoring formula and defaults while replacing the real-time
audio-source input with an offline 2048-point Hanning FFT. No code in the
Replacement Effect path calls this adapter.
