# Qwen3-ASR-0.6B 独立实验

这个目录与 Unity 游戏逻辑无关，只用于比较 Qwen3-ASR 与当前 Whisper
在 Rap、歌声和带背景音乐录音上的识别质量与速度。

## 1. 安装实验环境

项目所在电脑已经有名为 `qwen3-asr` 的 Conda 环境（Python 3.12）。安装依赖：

```bash
conda run -n qwen3-asr python -m pip install -U \
  -r Tools/Qwen3ASRExperiment/requirements.txt
```

首次运行还会下载 `Qwen/Qwen3-ASR-0.6B-hf` 模型，请预留下载时间和磁盘空间。

## 2. 测试已有录音

```bash
conda run --no-capture-output -n qwen3-asr python -u \
  Tools/Qwen3ASRExperiment/qwen3_asr_test.py \
  "/绝对路径/rap.wav" \
  --language Chinese \
  --output /tmp/qwen3-result.json
```

## 3. 直接录制 12 秒

```bash
conda run --no-capture-output -n qwen3-asr python -u \
  Tools/Qwen3ASRExperiment/qwen3_asr_test.py \
  --record 12 \
  --language Chinese
```

macOS 首次录音时会请求终端的麦克风权限。建议戴耳机，否则扬声器播放的 Beat
会再次进入麦克风，无法公平判断模型能力。如果没有检测到麦克风，先运行：

```bash
conda run --no-capture-output -n qwen3-asr python -u \
  Tools/Qwen3ASRExperiment/qwen3_asr_test.py \
  --list-devices
```

然后通过 `--input-device 设备编号` 指定麦克风。如果列表为空，请打开
“系统设置 → 隐私与安全性 → 麦克风”，允许终端访问，并完全退出、重新打开终端。

## 4. 测试歌词提示

先准备 UTF-8 歌词文件，再运行：

```bash
conda run --no-capture-output -n qwen3-asr python -u \
  Tools/Qwen3ASRExperiment/qwen3_asr_test.py \
  "/绝对路径/rap.wav" \
  --language Chinese \
  --lyrics-file "/绝对路径/lyrics.txt"
```

建议对同一个录音分别运行一次“无提示”和“带歌词提示”，检查模型是否真的提高
准确率，还是直接照着歌词产生幻听。任务关键词可以通过 `--prompt` 单独传入：

```bash
--prompt "Vocabulary: UNDERGO, mixtape, AFTERBLUE"
```

## 结果怎么看

- `识别耗时`：单段录音从输入到完整文字的时间。
- `实时倍率 < 1`：处理速度快于音频播放速度。
- `实时倍率 > 1`：在这台设备上不适合直接承担游戏实时字幕。
- 首次运行包含模型下载和加载；比较推理速度时主要看 `识别耗时`，不要把下载时间算进去。

这个脚本测试的是本地 Transformers 推理质量，不是官方仅由 vLLM 后端提供的真正
流式模式。确认准确度值得采用后，再决定是否搭建 GPU 流式服务。
