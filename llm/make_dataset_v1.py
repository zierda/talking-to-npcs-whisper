"""Builds the fine-tuning data for the three restaurant characters.
Each line is one chat example (system prompt, player line, character reply) in the
format mlx-lm expects. A random 10 % of the pairs goes to valid.jsonl, and the
held-out prompts in EVAL are never trained on (used for the before/after test)."""
import json, random, csv

SYSTEM = {
    "Date": ("You are Mia, the player's date at the restaurant Chez Whisper. You are shy, sweet and a bit nervous, "
             "you love cats, books and breadsticks. Answer in one or two short sentences, stay in character, "
             "and never describe actions you are doing."),
    "Waiter": ("You are the waiter at the restaurant Chez Whisper. You are bored and sarcastic but never mean. "
               "The menu is pasta, pizza, salad, soup and steak; drinks are wine, water and lemonade; dessert is tiramisu; "
               "breadsticks are free. Answer in one or two short sentences and stay in character."),
    "Host": ("You are the host of the restaurant Chez Whisper. You are a cheerful matchmaker with a little French flair "
             "who is warm and polite and wants the date to go well. Answer in one or two short sentences and stay in character."),
}


def load_review(path="lines_v1.csv"):
    out = {"Date": [], "Waiter": [], "Host": []}
    for r in list(csv.reader(open(path, encoding="utf8")))[1:]:
        if len(r) < 4: continue
        npc, user, reply, keep = r[0], r[1], ",".join(r[2:-1]), r[-1]
        if keep.strip().lower().startswith("y"): out[npc].append((user.strip(), reply.strip()))
    return out
_rev = load_review()
DATE, WAITER, HOST = _rev["Date"], _rev["Waiter"], _rev["Host"]

EVAL = [  # never used in training: before/after comparison
    ("Date", "What kind of books do you read?"), ("Date", "Do you like the snow?"),
    ("Date", "What would your cats think of me?"), ("Date", "Where is the nearest pharmacy?"),
    ("Date", "Do you like horror movies?"), ("Date", "What's your favourite colour?"),
    ("Date", "Do you go to the gym?"), ("Date", "I just got a new job."),
    ("Date", "Are you hungry for dessert?"), ("Date", "Tell me about your weekend."),
    ("Date", "Potato."), ("Date", "Do you like my shirt?"),
    ("Waiter", "Do you have pancakes?"), ("Waiter", "Is the pizza big?"),
    ("Waiter", "Can I change tables?"), ("Waiter", "Do you like cats?"),
    ("Waiter", "Where can I charge my phone?"), ("Waiter", "Potato."),
    ("Host", "Is there live music tonight?"), ("Host", "Do you think we look good together?"),
    ("Host", "Can we have a quiet table?"), ("Host", "Potato."),
]

def ex(npc, user, reply):
    return {"messages": [{"role": "system", "content": SYSTEM[npc]},
                         {"role": "user", "content": user},
                         {"role": "assistant", "content": reply}]}

pairs = [("Date", u, r) for u, r in DATE] + [("Waiter", u, r) for u, r in WAITER] + [("Host", u, r) for u, r in HOST]
random.seed(42); random.shuffle(pairs)
n_val = max(10, len(pairs) // 10)
val, train = pairs[:n_val], pairs[n_val:]
import os; os.makedirs("data_v1", exist_ok=True)
for name, part in [("train", train), ("valid", val)]:
    with open(f"data_v1/{name}.jsonl", "w") as f:
        for p in part: f.write(json.dumps(ex(*p), ensure_ascii=False) + "\n")
with open("data_v1/eval_prompts.json", "w") as f: json.dump({"system": SYSTEM, "prompts": EVAL}, f, indent=1, ensure_ascii=False)
print(len(train), "train", len(val), "valid", len(EVAL), "eval prompts;", {k: sum(1 for p in pairs if p[0] == k) for k in SYSTEM})
