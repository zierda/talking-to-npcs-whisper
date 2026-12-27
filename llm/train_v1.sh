#!/bin/bash
# The first model: Qwen2.5-1.5B-Instruct with LoRA, 40 steps. Kept for the comparison in the README.
set -eo pipefail
cd "$(dirname "$0")"
python -m mlx_lm lora --model Qwen/Qwen2.5-1.5B-Instruct --train --data data_v1 --mask-prompt \
  --fine-tune-type lora --num-layers 16 --batch-size 4 --iters 40 --learning-rate 1e-4 \
  --steps-per-report 10 --steps-per-eval 10 --val-batches -1 --adapter-path adapters_v1 --seed 42
python eval_v1.py
