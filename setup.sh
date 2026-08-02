#!/usr/bin/env bash
set -euo pipefail

echo "=============================================="
echo " Show Me The Rap — 环境安装"
echo "=============================================="
echo ""

# Detect architecture
ARCH=$(uname -m)
if [[ "$ARCH" != "arm64" ]] && [[ "$ARCH" != "x86_64" ]]; then
    echo "[ERROR] Unsupported architecture: $ARCH. macOS required."
    exit 1
fi

OS_MAJOR=$(sw_vers -productVersion | cut -d. -f1)
if [[ "$OS_MAJOR" -lt 13 ]]; then
    echo "[WARNING] macOS 13+ recommended (running $OS_MAJOR)."
fi

# 1. Homebrew
if ! command -v brew &>/dev/null; then
    echo "[1/6] 安装 Homebrew..."
    /bin/bash -c "$(curl -fsSL https://raw.githubusercontent.com/Homebrew/install/HEAD/install.sh)"
    if [[ "$ARCH" == "arm64" ]]; then
        eval "$(/opt/homebrew/bin/brew shellenv)"
    else
        eval "$(/usr/local/bin/brew shellenv)"
    fi
else
    echo "[1/6] Homebrew 已安装."
fi

# 2. whisper-cpp
echo "[2/6] 安装 whisper.cpp（语音识别）..."
WHISPER_CLI=""
if command -v whisper-cli &>/dev/null; then
    echo "  whisper-cli 已安装: $(which whisper-cli)"
    WHISPER_CLI="$(which whisper-cli)"
elif [[ -f "/opt/homebrew/bin/whisper-cli" ]]; then
    WHISPER_CLI="/opt/homebrew/bin/whisper-cli"
    echo "  whisper-cli 已安装: $WHISPER_CLI"
else
    echo "  → 通过 Homebrew 安装 whisper-cpp..."
    brew install whisper-cpp
    WHISPER_CLI="$(which whisper-cli 2>/dev/null || echo "/opt/homebrew/bin/whisper-cli")"
    echo "  完成."
fi

# 3. Whisper 模型
WHISPER_MODEL_DIR="$HOME/whisper-models"
echo "[3/6] 设置 Whisper 模型目录: $WHISPER_MODEL_DIR"
mkdir -p "$WHISPER_MODEL_DIR"

if [[ ! -f "$WHISPER_MODEL_DIR/ggml-base.bin" ]]; then
    echo "  → 下载 ggml-base.bin (~142 MB, 实时转录用)..."
    curl -L --progress-bar -o "$WHISPER_MODEL_DIR/ggml-base.bin" \
        "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin"
else
    echo "  ggml-base.bin 已存在."
fi

if [[ ! -f "$WHISPER_MODEL_DIR/ggml-large-v3-turbo-q5_0.bin" ]]; then
    echo "  → 下载 ggml-large-v3-turbo-q5_0.bin (~700 MB, 高精度转录用)..."
    curl -L --progress-bar -o "$WHISPER_MODEL_DIR/ggml-large-v3-turbo-q5_0.bin" \
        "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q5_0.bin"
else
    echo "  ggml-large-v3-turbo-q5_0.bin 已存在."
fi

# 4. Ollama（可选）
echo "[4/6] 设置 Ollama（本地 AI 评论）..."
OLLAMA_INSTALLED=false
if command -v ollama &>/dev/null; then
    echo "  Ollama 已安装: $(which ollama)."
    OLLAMA_INSTALLED=true
else
    echo "  Ollama 未找到。"
    echo "  Ollama 提供 AI 生成的评论和歌词。不安装也能玩，只是用离线内容替代。"
    read -r -p "  安装 Ollama? (y/N) " REPLY
    if [[ "$REPLY" =~ ^[Yy]$ ]]; then
        curl -fsSL https://ollama.com/install.sh | sh
        OLLAMA_INSTALLED=true
        echo "  Ollama 安装完成."
    else
        echo "  跳过 Ollama。稍后可访问 https://ollama.com 安装。"
    fi
fi

# 5. 下载 Ollama 模型
if [[ "$OLLAMA_INSTALLED" == "true" ]]; then
    echo "[5/6] 下载 qwen2.5:3b 模型 (~2.5 GB)..."
    ollama pull qwen2.5:3b || echo "  [WARNING] 模型下载失败。AI 功能将使用离线模式。"
else
    echo "[5/6] 跳过 Ollama 模型下载（Ollama 未安装）."
fi

# 6. 写入环境变量
echo "[6/6] 配置环境变量..."

CONFIG_FILE="$HOME/.showmetherap_env"
cat > "$CONFIG_FILE" << ENVCONF
# Show Me The Rap — 环境配置
# 本文件由 setup.sh 自动生成

export SHOW_ME_THE_RAP_WHISPER_MODELS="\$HOME/whisper-models"
export SHOW_ME_THE_RAP_WHISPER_CLI="${WHISPER_CLI}"
export SHOW_ME_THE_RAP_OLLAMA_URL="http://127.0.0.1:11434/api/generate"
ENVCONF
echo "  配置写入: $CONFIG_FILE"

# 通过 launchctl 设置环境变量（Finder 启动也能继承）
launchctl setenv SHOW_ME_THE_RAP_WHISPER_MODELS "$WHISPER_MODEL_DIR"
launchctl setenv SHOW_ME_THE_RAP_WHISPER_CLI "$WHISPER_CLI"
launchctl setenv SHOW_ME_THE_RAP_OLLAMA_URL "http://127.0.0.1:11434/api/generate"

echo ""
echo "=============================================="
echo " 安装完成！"
echo ""
echo " 下一步："
echo "  1. 将 Show Me The Rap.app 拖入 /Applications"
echo "  2. 首次启动：右键点击 app → 打开"
echo "     (这会绕过未签名应用的 Gatekeeper 警告)"
echo "  3. 弹出麦克风权限请求时选择「允许」"
echo ""
if [[ "$OLLAMA_INSTALLED" == "true" ]]; then
    echo "  Ollama 安装完成。"
    echo "  确保 ollama 在后台运行：在终端执行 ollama serve"
else
    echo "  Ollama 未安装。AI 评论和歌词生成将使用离线内容。"
    echo "  想用 AI 功能：重新运行本脚本并选择安装 Ollama。"
fi
echo "=============================================="
