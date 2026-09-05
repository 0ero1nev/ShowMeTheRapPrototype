#include "signalsmith-stretch.h"

#include <algorithm>
#include <cstdint>
#include <cmath>
#include <exception>

using Stretch = signalsmith::stretch::SignalsmithStretch<float>;

#if defined(_WIN32)
#define SM_EXPORT extern "C" __declspec(dllexport)
#else
#define SM_EXPORT extern "C" __attribute__((visibility("default")))
#endif

namespace {
struct SmStretchDiagnostics {
	int inputLatency;
	int outputLatency;
	int blockSamples;
	int intervalSamples;
	int instanceCreations;
	int presetCalls;
	int transposeCalls;
	int formantCalls;
	float peak;
	float rms;
	std::int64_t abovePositiveOne;
	std::int64_t belowNegativeOne;
	std::int64_t nonFinite;
};

struct InterleavedInput {
	const float *samples;
	int channels;
	struct Channel {
		const float *samples;
		int channels;
		int channel;
		float operator[](int frame) const {
			return samples[frame*channels + channel];
		}
	};
	Channel operator[](int channel) const {
		return {samples, channels, channel};
	}
};

struct InterleavedOutput {
	float *samples;
	int channels;
	struct Channel {
		float *samples;
		int channels;
		int channel;
		float &operator[](int frame) const {
			return samples[frame*channels + channel];
		}
	};
	Channel operator[](int channel) const {
		return {samples, channels, channel};
	}
};
}

SM_EXPORT int sm_stretch_version_major() { return int(Stretch::version[0]); }
SM_EXPORT int sm_stretch_version_minor() { return int(Stretch::version[1]); }
SM_EXPORT int sm_stretch_version_patch() { return int(Stretch::version[2]); }

// Offline, exact-length, time-preserving pitch/formant processing.
// Returns 0 on success, negative values for invalid input or processing errors.
SM_EXPORT int sm_stretch_process_diagnostic(const float *input, int frameCount,
	int channels, int sampleRate, float pitchSemitones,
	float formantSemitones, float formantBaseHz, int compensatePitch,
	float *output, SmStretchDiagnostics *diagnostics) {
	if (!input || !output || frameCount <= 0 || channels < 1 || channels > 2 ||
		sampleRate < 8000) return -1;
	const std::size_t sampleCount = std::size_t(frameCount)*std::size_t(channels);
	std::fill(output, output + sampleCount, 0.0f);
	if (diagnostics) *diagnostics = {};
	try {
		// One instance and one configuration for the complete vocal.  exact()
		// performs its internal block loop while preserving phase/history.
		Stretch stretch;
		stretch.presetDefault(channels, float(sampleRate));
		stretch.setTransposeSemitones(pitchSemitones,
			std::min(0.49f, 8000.0f/float(sampleRate)));
		stretch.setFormantSemitones(formantSemitones,
			compensatePitch != 0);
		// A non-positive value intentionally leaves Signalsmith's default
		// formant-base detector untouched.  Positive API units are relative to
		// sample-rate, not Nyquist.
		if (formantBaseHz > 0)
			stretch.setFormantBase(formantBaseHz/float(sampleRate));
		if (diagnostics) {
			diagnostics->inputLatency = stretch.inputLatency();
			diagnostics->outputLatency = stretch.outputLatency();
			diagnostics->blockSamples = stretch.blockSamples();
			diagnostics->intervalSamples = stretch.intervalSamples();
			diagnostics->instanceCreations = 1;
			diagnostics->presetCalls = 1;
			diagnostics->transposeCalls = 1;
			diagnostics->formantCalls = 1;
		}
		InterleavedInput in{input, channels};
		InterleavedOutput out{output, channels};
		if (!stretch.exact(in, frameCount, out, frameCount)) return -2;

		double sumSquares = 0;
		float peak = 0;
		std::int64_t above = 0, below = 0, nonFinite = 0;
		for (std::size_t index = 0; index < sampleCount; ++index) {
			float sample = output[index];
			if (!std::isfinite(sample)) {
				output[index] = sample = 0;
				++nonFinite;
			}
			peak = std::max(peak, std::abs(sample));
			sumSquares += double(sample)*double(sample);
			if (sample > 1.0f) ++above;
			if (sample < -1.0f) ++below;
		}
		if (diagnostics) {
			diagnostics->peak = peak;
			diagnostics->rms = float(std::sqrt(sumSquares/double(sampleCount)));
			diagnostics->abovePositiveOne = above;
			diagnostics->belowNegativeOne = below;
			diagnostics->nonFinite = nonFinite;
		}
		return 0;
	} catch (const std::exception &) {
		return -3;
	} catch (...) {
		return -4;
	}
}

SM_EXPORT int sm_stretch_process(const float *input, int frameCount,
	int channels, int sampleRate, float pitchSemitones,
	float formantSemitones, float formantBaseHz, int compensatePitch,
	float *output) {
	return sm_stretch_process_diagnostic(input, frameCount, channels,
		sampleRate, pitchSemitones, formantSemitones, formantBaseHz,
		compensatePitch, output, nullptr);
}
