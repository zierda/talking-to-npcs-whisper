"""Second model: data_v1 + lines_v2.txt -> data_v2/, pick the best checkpoint, compare the models.
Lines that match a test question are never used for training.
Usage: python prepare_v2.py data | pick | compare"""
import csv, json, os, random, re, shutil, sys, time
HERE = os.path.dirname(os.path.abspath(__file__))
NAME = {"W": "Waiter", "H": "Host", "D": "Date"}
MODEL = "mlx-community/Qwen2.5-3B-Instruct-4bit"
EXTRA = [("Waiter", "Do you have garlic bread?"), ("Waiter", "Are you always this sarcastic?"), ("Waiter", "Can I get a milkshake?"),
         ("Waiter", "My soup is cold."), ("Waiter", "What would you order?"), ("Waiter", "Do you think she likes me?"),
         ("Host", "The door is stuck."), ("Host", "Where can I wash my hands?"), ("Host", "Can you give me some dating advice?"),
         ("Host", "Do you have a table near the bar?"), ("Host", "I forgot my umbrella."), ("Host", "How is the chef today?"),
         ("Date", "What do your cats eat?"), ("Date", "Did you sleep well?"), ("Date", "What is your favourite month?"),
         ("Date", "I like your hair."), ("Date", "Do you want some of my pizza?"), ("Date", "What do you do on Sundays?")]
cfg = json.load(open("data_v1/eval_prompts.json"))
SYS = cfg["system"]
TESTS = [tuple(x) for x in cfg["prompts"]] + EXTRA
norm = lambda s: re.sub(r"[^a-z ]", "", s.lower()).strip()

def data():
    new = []
    for l in open(os.path.join(HERE, "lines_v2.txt"), encoding="utf-8"):
        if l.strip():
            n, q, a = l.rstrip("\n").split("|"); new.append((NAME[n], q, a))
    old = {f: [json.loads(l) for l in open(f"data_v1/{f}.jsonl", encoding="utf-8")] for f in ("train", "valid")}
    seen = {(m["messages"][0]["content"], norm(m["messages"][1]["content"])) for f in old for m in old[f]}
    tests = {(n, norm(q)) for n, q in TESTS}
    rows = []
    for n, q, a in new:
        k = (SYS[n], norm(q))
        if (n, norm(q)) in tests or k in seen: continue
        seen.add(k)
        rows.append({"messages": [{"role": "system", "content": SYS[n]}, {"role": "user", "content": q}, {"role": "assistant", "content": a}]})
    random.Random(42).shuffle(rows)
    cut = len(rows) // 10
    train, valid = old["train"] + rows[cut:], old["valid"] + rows[:cut]
    random.Random(1).shuffle(train)
    os.makedirs("data_v2", exist_ok=True)
    for f, d in (("train", train), ("valid", valid)):
        with open(f"data_v2/{f}.jsonl", "w", encoding="utf-8") as o:
            for r in d: o.write(json.dumps(r, ensure_ascii=False) + "\n")
    print(f"Training: {len(train)} lines, validation: {len(valid)} lines")

def pick():
    t = re.sub(r"\x1b\[[0-9;]*m", "", open("train_log_v2.txt", encoding="utf-8", errors="ignore").read()).replace("\r", "\n")
    v = [(float(b), int(a)) for a, b in re.findall(r"^\s*(\d+)\s+val\s+([\d.]+)", t, re.M)]
    ok = [(l, i) for l, i in v if os.path.exists(f"adapters_v2/{i:07d}_adapters.safetensors")]
    print("Validation loss:", ", ".join(f"{i}: {l:.3f}" for l, i in v))
    if not ok: print("No checkpoint found, using the last step."); return
    l, i = min(ok)
    shutil.copy(f"adapters_v2/{i:07d}_adapters.safetensors", "adapters_v2/adapters.safetensors")
    print(f"Best step: {i} (val {l:.3f}), copied to adapters.safetensors.")

def compare():
    import gc
    import mlx.core as mx
    from mlx_lm import load, generate
    out = [[n, q] for n, q in TESTS]
    for base, ad in ((MODEL, None), (MODEL, "adapters_v2"), ("Qwen/Qwen2.5-1.5B-Instruct", "adapters_v1")):
        model, tok = load(base, adapter_path=ad); times = []
        for k, r in enumerate([["Date", "Hi"]] + out):
            p = tok.apply_chat_template([{"role": "system", "content": SYS[r[0]]}, {"role": "user", "content": r[1]}], add_generation_prompt=True, tokenize=False)
            t = time.perf_counter(); a = generate(model, tok, prompt=p, max_tokens=60).strip().replace("\n", " ")
            if k: r.append(a); times.append((time.perf_counter() - t) * 1000)
        print(f"{base} + {ad}: mean {sum(times)/len(times):.0f} ms")
        del model, tok; gc.collect(); mx.clear_cache()
    with open("eval_v2.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f); w.writerow(["character", "player", "3B original", "3B fine-tuned", "1.5B fine-tuned"]); w.writerows(out)
    print("Saved: eval_v2.csv")

if __name__ == "__main__": {"data": data, "pick": pick, "compare": compare}[sys.argv[1]]()
