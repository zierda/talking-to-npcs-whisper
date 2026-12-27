"""Before/after test: the same held-out player lines (never seen in training) are answered by the
original Qwen2.5-1.5B-Instruct and by the fine-tuned version. Writes eval_results.csv
(both answers + time) for you to rate, and prints the average answer time."""
import json, time, csv, os
from mlx_lm import load, generate

BASE = os.environ.get("BASE_MODEL", "Qwen/Qwen2.5-1.5B-Instruct")
ADAPTER = os.environ.get("ADAPTER_DIR", "adapters_v1")
OUT = os.environ.get("OUT_CSV", "eval_results.csv")
cfg = json.load(open("data_v1/eval_prompts.json"))

def run(model, tok, npc, line):
    msgs = [{"role": "system", "content": cfg["system"][npc]}, {"role": "user", "content": line}]
    prompt = tok.apply_chat_template(msgs, add_generation_prompt=True, tokenize=False)
    t0 = time.perf_counter()
    out = generate(model, tok, prompt=prompt, max_tokens=60)
    return out.strip().replace("\n", " "), (time.perf_counter() - t0) * 1000

rows = [[npc, line] for npc, line in cfg["prompts"]]
for label, adapter in [("before", None), ("after", ADAPTER)]:
    model, tok = load(BASE, adapter_path=adapter)
    run(model, tok, "Date", "Hi")  # warm-up
    times = []
    for r in rows:
        ans, ms = run(model, tok, r[0], r[1]); r += [ans, round(ms)]; times.append(ms)
    print(f"{label}: mean {sum(times)/len(times):.0f} ms per answer")
with open(OUT, "w", newline="") as f:
    w = csv.writer(f)
    w.writerow(["character", "player says", "BEFORE (original model)", "ms", "AFTER (fine-tuned)", "ms",
                "before in character? (y/n)", "after in character? (y/n)"])
    for r in rows: w.writerow(r + ["", ""])
print("Saved", OUT)
