#!/usr/bin/env python3
"""Standalone Qwen3-ASR-0.6B accuracy and latency experiment.

This file is intentionally independent from the Unity project. It can either
transcribe an existing audio file or record a short microphone take first.
"""

from __future__ import annotations

import argparse
import ctypes
import json
import os
import platform
import sys
import tempfile
import time
from pathlib import Path
from typing import Any


MODEL_ID = "Qwen/Qwen3-ASR-0.6B-hf"


def dependency_error(package: str, error: Exception) -> SystemExit:
    command = (
        "conda run -n qwen3-asr python -m pip install -U "
        '"torch>=2.8" "transformers>=5.13.0" accelerate '
        "numpy soundfile sounddevice"
    )
    return SystemExit(
        f"\n缺少或无法导入 {package}: {error}\n\n"
        "请先执行：\n"
        f"  {command}\n"
    )


def import_runtime() -> tuple[Any, Any, Any, Any]:
    try:
        import numpy as np
    except Exception as error:
        raise dependency_error("numpy", error)
    try:
        import torch
    except Exception as error:
        raise dependency_error("torch", error)
    try:
        import soundfile as sf
    except Exception as error:
        raise dependency_error("soundfile", error)
    try:
        from transformers import AutoModelForMultimodalLM, AutoProcessor
    except Exception as error:
        raise dependency_error("transformers>=5.13.0", error)
    return np, torch, sf, (AutoModelForMultimodalLM, AutoProcessor)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="在 Unity 之外测试 Qwen3-ASR-0.6B 的 Rap 识别效果。",
        formatter_class=argparse.ArgumentDefaultsHelpFormatter,
    )
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument("audio", nargs="?", type=Path, help="需要识别的 WAV/MP3/FLAC 文件")
    source.add_argument(
        "--record",
        type=float,
        metavar="SECONDS",
        help="先从默认麦克风录制指定秒数，再进行识别",
    )
    source.add_argument(
        "--list-devices",
        action="store_true",
        help="列出可用的麦克风设备后退出",
    )
    source.add_argument(
        "--server-dir",
        type=Path,
        help="常驻模型并监听该目录中的 request-*.json 文件",
    )
    parser.add_argument(
        "--owner-token",
        default="",
        help="服务目录所有权令牌；令牌变化时常驻服务自动退出",
    )
    parser.add_argument(
        "--parent-pid",
        type=int,
        default=0,
        help="宿主游戏进程 PID；宿主退出时常驻服务自动退出",
    )
    parser.add_argument("--model", default=MODEL_ID, help="Hugging Face 模型名或本地模型目录")
    parser.add_argument(
        "--language",
        default="Chinese",
        help="Chinese/English/Japanese/Korean 等；传 auto 时不强制语言",
    )
    parser.add_argument("--prompt", default="", help="热词或上下文提示；建议只写专有名词")
    parser.add_argument("--lyrics-file", type=Path, help="可选歌词文本，用作识别上下文")
    parser.add_argument(
        "--device",
        choices=("auto", "cuda", "mps", "cpu"),
        default="auto",
        help="推理设备",
    )
    parser.add_argument("--sample-rate", type=int, default=16000, help="麦克风采样率")
    parser.add_argument(
        "--input-device",
        help="麦克风设备编号或名称；先使用 --list-devices 查询",
    )
    parser.add_argument("--output", type=Path, help="将结果和耗时保存为 JSON")
    parser.add_argument("--max-new-tokens", type=int, default=1024, help="最大输出 token 数")
    return parser.parse_args()


def choose_device(torch: Any, requested: str) -> tuple[str, Any]:
    if requested == "auto":
        if torch.cuda.is_available():
            requested = "cuda"
        elif hasattr(torch.backends, "mps") and torch.backends.mps.is_available():
            requested = "mps"
        else:
            requested = "cpu"

    if requested == "cuda" and not torch.cuda.is_available():
        raise SystemExit("指定了 CUDA，但 PyTorch 没有检测到可用的 NVIDIA GPU。")
    if requested == "mps" and not (
        hasattr(torch.backends, "mps") and torch.backends.mps.is_available()
    ):
        raise SystemExit("指定了 MPS，但当前 PyTorch/macOS 没有检测到 Apple GPU。")

    if requested == "cuda":
        dtype = torch.bfloat16 if torch.cuda.is_bf16_supported() else torch.float16
    elif requested == "mps":
        dtype = torch.float16
    else:
        dtype = torch.float32
    return requested, dtype


def import_sounddevice() -> Any:
    try:
        import sounddevice as sd
    except Exception as error:
        raise dependency_error("sounddevice", error)
    return sd


def print_input_devices() -> int:
    sd = import_sounddevice()
    devices = sd.query_devices()
    available = False
    print("可用输入设备：")
    for index, device in enumerate(devices):
        if int(device["max_input_channels"]) <= 0:
            continue
        available = True
        marker = "（默认）" if index == sd.default.device[0] else ""
        print(
            f"  {index}: {device['name']} · "
            f"{int(device['max_input_channels'])} 声道 {marker}"
        )
    if not available:
        print(
            "  没有发现麦克风。\n"
            "  macOS：系统设置 → 隐私与安全性 → 麦克风，允许“终端”访问，"
            "然后完全退出并重新打开终端。"
        )
    return 0


def normalize_input_device(value: str | None) -> int | str | None:
    if value is None:
        return None
    stripped = value.strip()
    if stripped.lstrip("-").isdigit():
        return int(stripped)
    return stripped


def record_microphone(
    seconds: float,
    sample_rate: int,
    sf: Any,
    input_device: str | None,
) -> Path:
    if seconds <= 0:
        raise SystemExit("--record 必须大于 0 秒。")
    sd = import_sounddevice()
    device = normalize_input_device(input_device)
    try:
        devices = sd.query_devices()
        has_input = any(int(item["max_input_channels"]) > 0 for item in devices)
    except Exception as error:
        raise SystemExit(f"无法查询麦克风设备：{error}") from error
    if not has_input:
        raise SystemExit(
            "没有发现可用麦克风。\n"
            "macOS：打开“系统设置 → 隐私与安全性 → 麦克风”，允许终端访问；"
            "完全退出终端后重新打开，再运行 --list-devices。"
        )

    frames = int(round(seconds * sample_rate))
    print(f"即将录制 {seconds:.1f} 秒。建议戴耳机，避免 Beat 被麦克风再次收录。")
    for remaining in (3, 2, 1):
        print(f"{remaining}…", flush=True)
        time.sleep(1)
    print("● REC", flush=True)
    try:
        audio = sd.rec(
            frames,
            samplerate=sample_rate,
            channels=1,
            dtype="float32",
            device=device,
        )
        sd.wait()
    except Exception as error:
        raise SystemExit(
            f"麦克风录制失败：{error}\n"
            "请先运行 --list-devices，再通过 --input-device 编号选择设备。"
        ) from error
    destination = Path(tempfile.gettempdir()) / "qwen3-asr-test-recording.wav"
    sf.write(destination, audio, sample_rate, subtype="PCM_16")
    print(f"录音已保存：{destination}")
    return destination


def audio_duration(path: Path, sf: Any) -> float | None:
    try:
        return float(sf.info(str(path)).duration)
    except Exception:
        return None


def load_audio_waveform(path: Path, sf: Any, target_sample_rate: int = 16000) -> Any:
    """Load audio ourselves so Transformers does not require librosa for local paths."""
    import numpy as np

    audio, sample_rate = sf.read(str(path), dtype="float32", always_2d=False)
    if audio.ndim > 1:
        audio = audio.mean(axis=1)
    if sample_rate != target_sample_rate:
        source_length = len(audio)
        target_length = max(1, int(round(source_length * target_sample_rate / sample_rate)))
        source_positions = np.linspace(0.0, 1.0, source_length, endpoint=False)
        target_positions = np.linspace(0.0, 1.0, target_length, endpoint=False)
        audio = np.interp(target_positions, source_positions, audio).astype(np.float32)
    return np.asarray(audio, dtype=np.float32)


def build_prompt(args: argparse.Namespace) -> str | None:
    parts: list[str] = []
    if args.prompt.strip():
        parts.append(args.prompt.strip())
    if args.lyrics_file:
        if not args.lyrics_file.is_file():
            raise SystemExit(f"找不到歌词文件：{args.lyrics_file}")
        lyrics = args.lyrics_file.read_text(encoding="utf-8").strip()
        if lyrics:
            parts.append("Reference lyrics:\n" + lyrics[:1200])
    return "\n".join(parts) or None


def move_inputs_to_device(inputs: Any, torch: Any, device: str, dtype: Any) -> Any:
    # BatchFeature.to(device, dtype) only casts floating tensors in current
    # Transformers, but doing it explicitly keeps token IDs as integers.
    for key, value in list(inputs.items()):
        if not torch.is_tensor(value):
            continue
        value = value.to(device)
        if value.is_floating_point():
            value = value.to(dtype=dtype)
        inputs[key] = value
    return inputs


def resolve_cached_model(model: str) -> str:
    """Prefer a complete local Hugging Face snapshot when it is already downloaded."""
    model_path = Path(model).expanduser()
    if model_path.exists():
        return str(model_path.resolve())
    try:
        from huggingface_hub import snapshot_download

        return snapshot_download(repo_id=model, local_files_only=True)
    except Exception:
        return model


def load_transcriber(args: argparse.Namespace) -> tuple[Any, ...]:
    _, torch, sf, transformer_classes = import_runtime()
    AutoModelForMultimodalLM, AutoProcessor = transformer_classes
    device, dtype = choose_device(torch, args.device)
    if device == "cpu":
        # This process runs beside a real-time game. PyTorch defaults to using
        # most available cores, which can starve Unity even without any shared
        # GPU work.
        torch.set_num_threads(max(1, min(2, os.cpu_count() or 1)))
        try:
            torch.set_num_interop_threads(1)
        except RuntimeError:
            # PyTorch only permits setting this before inter-op work begins.
            pass
    model_source = resolve_cached_model(args.model)
    load_started = time.perf_counter()
    processor = AutoProcessor.from_pretrained(model_source)
    model = AutoModelForMultimodalLM.from_pretrained(
        model_source,
        torch_dtype=dtype,
        low_cpu_mem_usage=True,
    )
    model = model.to(device).eval()
    load_seconds = time.perf_counter() - load_started
    return torch, sf, processor, model, device, dtype, model_source, load_seconds


def transcribe_audio(
    audio_path: Path,
    language_name: str,
    prompt: str | None,
    max_new_tokens: int,
    runtime: tuple[Any, ...],
) -> dict[str, Any]:
    torch, sf, processor, model, device, dtype, model_source, load_seconds = runtime
    audio_path = audio_path.expanduser().resolve()
    if not audio_path.is_file():
        raise FileNotFoundError(f"找不到音频文件：{audio_path}")

    language = None if language_name.lower() in {"auto", "none", ""} else language_name
    request_kwargs: dict[str, Any] = {"audio": load_audio_waveform(audio_path, sf)}
    if language is not None:
        request_kwargs["language"] = language
    if prompt:
        request_kwargs["prompt"] = prompt
    inputs = processor.apply_transcription_request(**request_kwargs)
    inputs = move_inputs_to_device(inputs, torch, device, dtype)

    inference_started = time.perf_counter()
    with torch.inference_mode():
        output_ids = model.generate(
            **inputs,
            max_new_tokens=max_new_tokens,
            do_sample=False,
        )
    inference_seconds = time.perf_counter() - inference_started
    generated_ids = output_ids[:, inputs["input_ids"].shape[1] :]
    text = processor.decode(
        generated_ids,
        return_format="transcription_only",
    )[0].strip()
    duration = audio_duration(audio_path, sf)
    return {
        "model": model_source,
        "device": device,
        "dtype": str(dtype).replace("torch.", ""),
        "audio": str(audio_path),
        "audio_seconds": duration,
        "language": language,
        "prompt_enabled": bool(prompt),
        "load_seconds": load_seconds,
        "inference_seconds": inference_seconds,
        "real_time_factor": (
            inference_seconds / duration if duration and duration > 0 else None
        ),
        "text": text,
    }


def write_json_atomically(path: Path, payload: dict[str, Any]) -> None:
    # Unity domain reloads can briefly leave more than one warm ASR worker
    # watching the same request directory. Give every writer a unique staging
    # file so one worker cannot move another worker's .tmp file away.
    temporary = path.with_name(
        f"{path.name}.tmp-{os.getpid()}-{time.time_ns()}"
    )
    try:
        temporary.write_text(
            json.dumps(payload, ensure_ascii=False, indent=2),
            encoding="utf-8",
        )
        temporary.replace(path)
    finally:
        temporary.unlink(missing_ok=True)


def owner_token_is_current(server_dir: Path, owner_token: str) -> bool:
    if not owner_token:
        return True
    try:
        return (server_dir / "owner.token").read_text(
            encoding="utf-8"
        ).strip() == owner_token
    except OSError:
        return False


def process_is_alive(pid: int) -> bool:
    if pid <= 0:
        return True
    if os.name == "nt":
        process_query_limited_information = 0x1000
        still_active = 259
        handle = ctypes.windll.kernel32.OpenProcess(
            process_query_limited_information, False, pid
        )
        if not handle:
            return False
        try:
            exit_code = ctypes.c_ulong()
            if not ctypes.windll.kernel32.GetExitCodeProcess(
                handle, ctypes.byref(exit_code)
            ):
                return False
            return exit_code.value == still_active
        finally:
            ctypes.windll.kernel32.CloseHandle(handle)
    try:
        os.kill(pid, 0)
    except ProcessLookupError:
        return False
    except PermissionError:
        return True
    return True


def server_lease_is_current(args: argparse.Namespace, server_dir: Path) -> bool:
    return owner_token_is_current(server_dir, args.owner_token) and process_is_alive(
        args.parent_pid
    )


def run_server(args: argparse.Namespace) -> int:
    assert args.server_dir is not None
    server_dir = args.server_dir.expanduser().resolve()
    server_dir.mkdir(parents=True, exist_ok=True)
    if not server_lease_is_current(args, server_dir):
        return 0
    runtime = load_transcriber(args)
    # Loading a model can take several seconds. Re-check before advertising
    # readiness because a Unity domain reload may have replaced us meanwhile.
    if not server_lease_is_current(args, server_dir):
        return 0
    ready_path = server_dir / "ready.json"
    write_json_atomically(
        ready_path,
        {
            "ready": True,
            "model": runtime[6],
            "device": runtime[4],
            "load_seconds": runtime[7],
            "owner_token": args.owner_token,
            "pid": os.getpid(),
        },
    )

    while True:
        if not server_lease_is_current(args, server_dir):
            return 0
        requests = sorted(server_dir.glob("request-*.json"))
        if not requests:
            time.sleep(0.04)
            continue
        for request_path in requests:
            if not server_lease_is_current(args, server_dir):
                return 0
            request_id = request_path.stem.removeprefix("request-")
            response_path = server_dir / f"response-{request_id}.json"
            busy_path = server_dir / "busy.json"
            try:
                write_json_atomically(busy_path, {"id": request_id})
                payload = json.loads(request_path.read_text(encoding="utf-8"))
                result = transcribe_audio(
                    Path(payload["audio"]),
                    str(payload.get("language", "auto")),
                    str(payload.get("prompt", "")).strip() or None,
                    int(payload.get("max_new_tokens", 256)),
                    runtime,
                )
                if not server_lease_is_current(args, server_dir):
                    return 0
                result["id"] = request_id
                result["ok"] = True
            except Exception as error:
                result = {
                    "id": request_id,
                    "ok": False,
                    "text": "",
                    "error": f"{type(error).__name__}: {error}",
                }
            write_json_atomically(response_path, result)
            try:
                request_path.unlink()
            except FileNotFoundError:
                pass
            try:
                busy_path.unlink()
            except FileNotFoundError:
                pass


def main() -> int:
    args = parse_args()
    if sys.version_info < (3, 10):
        raise SystemExit(
            f"当前 Python 是 {platform.python_version()}，请使用已有的 qwen3-asr "
            "Conda 环境（Python 3.12）。"
        )

    if args.list_devices:
        return print_input_devices()
    if args.server_dir is not None:
        return run_server(args)

    runtime = load_transcriber(args)
    _, sf, _, _, _, _, _, _ = runtime
    audio_path = (
        record_microphone(args.record, args.sample_rate, sf, args.input_device)
        if args.record is not None
        else args.audio
    )
    assert audio_path is not None
    audio_path = audio_path.expanduser().resolve()
    if not audio_path.is_file():
        raise SystemExit(f"找不到音频文件：{audio_path}")

    language = None if args.language.lower() in {"auto", "none"} else args.language
    prompt = build_prompt(args)
    _, _, _, _, device, dtype, model_source, load_seconds = runtime
    print(f"\n模型：{model_source}")
    print(f"设备：{device} / {str(dtype).replace('torch.', '')}")
    print(f"音频：{audio_path}")
    print(f"语言：{language or '自动检测'}")
    print(f"提示：{'已启用' if prompt else '未启用'}")

    result = transcribe_audio(
        audio_path, args.language, prompt, args.max_new_tokens, runtime
    )
    text = result["text"]
    inference_seconds = result["inference_seconds"]
    real_time_factor = result["real_time_factor"]
    print("\n识别结果")
    print("────────")
    print(text or "（没有返回文字）")
    print("────────")
    print(f"模型加载：{load_seconds:.2f}s")
    print(f"识别耗时：{inference_seconds:.2f}s")
    if real_time_factor is not None:
        verdict = "快于实时" if real_time_factor < 1 else "慢于实时"
        print(f"实时倍率：{real_time_factor:.2f}×（{verdict}）")

    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(
            json.dumps(result, ensure_ascii=False, indent=2),
            encoding="utf-8",
        )
        print(f"JSON 已保存：{args.output.resolve()}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
