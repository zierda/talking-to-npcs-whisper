#!/bin/bash
# Fine-tunes Qwen2.5-3B-Instruct (4-bit) with LoRA on an Apple Silicon Mac. Run inside llm/ with the venv active.
set -eo pipefail
cd "$(dirname "$0")"
python prepare_v2.py data
python -m mlx_lm lora -c lora_v2.yaml --train --mask-prompt 2>&1 | tee train_log_v2.txt
python prepare_v2.py pick
