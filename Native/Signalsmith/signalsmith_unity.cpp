#include <algorithm>
#include <cmath>
#include <vector>

#include "signalsmith-stretch.h"

using Stretch = signalsmith::stretch::SignalsmithStretch<float>;

extern "C" int sm_pitch_correct(
    const float *input,
    int sampleCount,
    int sampleRate,
    const float *correctionSemitones,
    int correctionCount,
    int correctionHop,
    float *output
) {
    if (!input || !output || sampleCount <= 0 || sampleRate <= 0 ||
        !correctionSemitones || correctionCount <= 0 || correctionHop <= 0) {
        return 0;
    }

    const int windowSize = 8192;
    const int hopSize = windowSize / 2;
    std::vector<float> accumulated(sampleCount, 0.0f);
    std::vector<float> weights(sampleCount, 0.0f);

    for (int start = -hopSize; start < sampleCount; start += hopSize) {
        std::vector<std::vector<float>> inputWindow(1, std::vector<float>(windowSize, 0.0f));
        std::vector<std::vector<float>> outputWindow(1, std::vector<float>(windowSize, 0.0f));

        for (int i = 0; i < windowSize; ++i) {
            int sourceIndex = start + i;
            if (sourceIndex >= 0 && sourceIndex < sampleCount) {
                inputWindow[0][i] = input[sourceIndex];
            }
        }

        int centre = std::clamp(start + windowSize / 2, 0, sampleCount - 1);
        int correctionIndex = std::clamp(centre / correctionHop, 0, correctionCount - 1);
        float semitones = std::clamp(correctionSemitones[correctionIndex], -6.0f, 6.0f);

        Stretch stretch(1708 + correctionIndex);
        stretch.presetDefault(1, sampleRate);
        stretch.setTransposeSemitones(semitones, 9000.0f / sampleRate);
        stretch.setFormantFactor(1.0f, true);
        stretch.setFormantBase(180.0f / sampleRate);
        if (!stretch.exact(inputWindow, windowSize, outputWindow, windowSize)) {
            return 0;
        }

        for (int i = 0; i < windowSize; ++i) {
            int destination = start + i;
            if (destination < 0 || destination >= sampleCount) continue;
            float phase = (i + 0.5f) / windowSize;
            float window = 0.5f - 0.5f * std::cos(phase * 2.0f * float(M_PI));
            accumulated[destination] += outputWindow[0][i] * window;
            weights[destination] += window;
        }
    }

    for (int i = 0; i < sampleCount; ++i) {
        output[i] = weights[i] > 1.0e-5f ? accumulated[i] / weights[i] : input[i];
    }
    return 1;
}
