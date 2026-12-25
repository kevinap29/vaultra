#!/usr/bin/env bash
set -euo pipefail

# Provision quantized INT8 BAAI/bge-small-en-v1.5 ONNX model + BERT vocab.txt
# Model: https://huggingface.co/Qdrant/bge-small-en-v1.5-onnx-q (model_optimized.onnx)
# Vocab: https://huggingface.co/BAAI/bge-small-en-v1.5 (vocab.txt)
# Usage:
#   ./download-onnx-model.sh [TARGET_DIR] [--force|-f]
#   ./download-onnx-model.sh [--force|-f] [TARGET_DIR]

DEFAULT_TARGET_DIR="${TARGET_DIR:-./models/bge-small-en-v1.5-onnx-q}"
MODEL_URL="${MODEL_URL:-https://huggingface.co/Qdrant/bge-small-en-v1.5-onnx-q/resolve/main/model_optimized.onnx}"
VOCAB_URL="${VOCAB_URL:-https://huggingface.co/BAAI/bge-small-en-v1.5/resolve/main/vocab.txt}"
EXPECTED_MODEL_SHA256="${EXPECTED_MODEL_SHA256:-51f1bd0addd6e859e42c2c8021a5e5461385bb676a649f4b269aa445449f2431}"
EXPECTED_VOCAB_SHA256="${EXPECTED_VOCAB_SHA256:-07eced375cec144d27c900241f3e339478dec958f92fddbc551f295c992038a3}"

TARGET_DIR="$DEFAULT_TARGET_DIR"
TARGET_DIR_SET="false"
FORCE_DOWNLOAD="false"

usage() {
  cat <<EOF
Usage: $(basename "$0") [OPTIONS] [TARGET_DIR]

Download quantized INT8 ONNX model (model_optimized.onnx) and vocab.txt.

Options:
  -f, --force   Re-download files even if they already exist and meet minimum size
  -h, --help    Show this help message and exit

Environment variables:
  TARGET_DIR             Override default target directory
  MODEL_URL              Override model download URL (must be https://)
  VOCAB_URL              Override vocab download URL (must be https://)
  EXPECTED_MODEL_SHA256  Expected 64-hex SHA-256 digest for model_optimized.onnx (fail-closed)
  EXPECTED_VOCAB_SHA256  Expected 64-hex SHA-256 digest for vocab.txt (fail-closed)

Default TARGET_DIR: ${DEFAULT_TARGET_DIR}
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    -f|--force)
      FORCE_DOWNLOAD="true"
      shift
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    --)
      shift
      if [[ $# -gt 0 && "$TARGET_DIR_SET" == "false" ]]; then
        TARGET_DIR="$1"
        TARGET_DIR_SET="true"
        shift
      fi
      if [[ $# -gt 0 ]]; then
        echo "[error] Unexpected extra argument: $1" >&2
        usage >&2
        exit 1
      fi
      ;;
    -*)
      echo "[error] Unknown option: $1" >&2
      usage >&2
      exit 1
      ;;
    *)
      if [[ "$TARGET_DIR_SET" == "true" ]]; then
        echo "[error] Unexpected extra positional argument: $1" >&2
        usage >&2
        exit 1
      fi
      TARGET_DIR="$1"
      TARGET_DIR_SET="true"
      shift
      ;;
  esac
done

mkdir -p "$TARGET_DIR"

download_file() {
  local url="$1"
  local filename="$2"
  local min_bytes="$3"
  local expected_sha="${4,,}"
  local dest="${TARGET_DIR}/${filename}"
  local tmp="${dest}.tmp"

  if [[ "$url" != https://* ]]; then
    echo "[error] Refusing non-HTTPS URL for ${filename}: ${url}" >&2
    exit 1
  fi

  if [[ ! "$expected_sha" =~ ^[0-9a-f]{64}$ ]]; then
    echo "[error] Invalid expected SHA-256 digest for ${filename}: '${expected_sha}' (must be 64 hex chars)." >&2
    exit 1
  fi

  if [[ "$FORCE_DOWNLOAD" != "true" && -s "$dest" ]]; then
    local existing_size existing_sha
    existing_size=$(wc -c < "$dest")
    existing_sha=$(sha256sum "$dest" | awk '{print tolower($1)}')
    if (( existing_size >= min_bytes )) && [[ "$existing_sha" == "$expected_sha" ]]; then
      echo "[skip] ${filename} already exists and matches pinned sha256 (${existing_size} bytes)."
      return 0
    fi
    echo "[error] Existing ${filename} failed integrity check (size=${existing_size}, sha256=${existing_sha}, expected=${expected_sha}). Re-run with --force to replace." >&2
    exit 1
  fi

  echo "[download] ${url} -> ${dest}"
  rm -f "$tmp"
  curl -fsSL \
    --proto '=https' \
    --tlsv1.2 \
    --retry 3 \
    --retry-delay 2 \
    --connect-timeout 15 \
    --max-time 300 \
    -o "$tmp" \
    "$url"

  if [[ ! -s "$tmp" ]]; then
    rm -f "$tmp"
    echo "[error] Downloaded ${filename} is missing or empty." >&2
    exit 1
  fi

  local actual_size
  actual_size=$(wc -c < "$tmp")
  if (( actual_size < min_bytes )); then
    rm -f "$tmp"
    echo "[error] Downloaded ${filename} is unexpectedly small (${actual_size} bytes < ${min_bytes})." >&2
    exit 1
  fi

  local digest
  digest=$(sha256sum "$tmp" | awk '{print tolower($1)}')
  if [[ "$digest" != "$expected_sha" ]]; then
    rm -f "$tmp"
    echo "[error] SHA-256 mismatch for ${filename}: got ${digest}, expected ${expected_sha}." >&2
    exit 1
  fi

  mv -f "$tmp" "$dest"
  chmod 0644 "$dest"
  echo "[ok] ${filename} (${actual_size} bytes, sha256:${digest} verified)"
}

# model_optimized.onnx (~33 MB INT8 quantized) and vocab.txt (~230 KB)
download_file "$MODEL_URL" "model_optimized.onnx" 10000000 "$EXPECTED_MODEL_SHA256"
download_file "$VOCAB_URL" "vocab.txt" 100000 "$EXPECTED_VOCAB_SHA256"

echo "[done] ONNX embedding model ready in: ${TARGET_DIR}"
