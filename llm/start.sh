#!/bin/bash
# Starts the fine-tuned model (port 8089) and the menu search server (port 8088). Keep it open while the game runs.
cd "$(dirname "$0")" || exit 1
[ -f adapters_v2/adapters.safetensors ] || { echo "No adapter yet: run ./train_v2.sh first."; exit 1; }
python -m mlx_lm.server --model mlx-community/Qwen2.5-3B-Instruct-4bit --adapter-path adapters_v2 --host 127.0.0.1 --port 8089 & A=$!
python rag_server.py serve & B=$!
trap 'kill $A $B 2>/dev/null' EXIT
until curl -s -f -m 2 http://127.0.0.1:8088/health >/dev/null; do
  kill -0 $A 2>/dev/null && kill -0 $B 2>/dev/null || { echo "A server stopped, see the error above."; exit 1; }
  sleep 1
done
echo "READY. Press Play in Unity."
wait $B
