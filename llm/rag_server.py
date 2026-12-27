"""Menu search (RAG) for the waiter, between Unity and the language model.

Unity --> this server (8088) --> mlx_lm.server (8089)
- Waiter: the player's question is embedded (all-MiniLM-L6-v2) and compared with 15 menu cards.
  The closest card is added to the system prompt as "Menu information: ...".
- Allergy questions never reach the language model: the answer is read from the cards.
- Date and Host lines pass through unchanged.
Usage: python rag_server.py test | serve
"""
import json, os, re, sys, time, urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import numpy as np

PORT, MODEL_URL = 8088, os.environ.get("MODEL_URL", "http://127.0.0.1:8089")
MIN_SCORE = 0.30      # below this no card fits (small talk)
LOG = "rag_log.jsonl"

CARDS = [
    ("pasta", "pasta, spaghetti", "Pasta. Spaghetti with tomato sauce, garlic, basil and parmesan. Price: 14 euros. Contains gluten and milk. No nuts. Not vegan."),
    ("pizza", "pizza", "Pizza. Thin crust with tomato sauce, mozzarella, mushrooms and olives. Price: 13 euros. Contains gluten and milk. No nuts. Not vegan."),
    ("salad", "salad", "Salad. Lettuce, cucumber, cherry tomatoes and walnuts with lemon dressing. Price: 10 euros. Contains nuts. Vegan and gluten-free."),
    ("soup", "soup", "Soup. Roasted tomato and carrot soup with onion and a little cream. Price: 8 euros. Contains milk. Gluten-free. Not vegan."),
    ("steak", "steak, meat, beef", "Steak. Grilled beef with roasted potatoes and rosemary butter. Price: 26 euros. Contains milk. Gluten-free. Not vegan."),
    ("tiramisu", "tiramisu, dessert, cake, ice cream", "Tiramisu. The only dessert. Sponge fingers, mascarpone, eggs and cocoa. Price: 7 euros. Contains gluten, milk and eggs. No nuts. Not vegan."),
    ("breadsticks", "breadsticks, breadstick, bread", "Breadsticks. Baked with olive oil and sea salt. Free with every meal. Contain gluten."),
    ("red_wine", "red wine, wine, glass of wine", "Red wine. Dry Merlot, served by the glass. Price: 9 euros per glass."),
    ("white_wine", "white wine, wine, glass of wine", "White wine. Light Chardonnay, served cold by the glass. Price: 6 euros per glass."),
    ("water", "water", "Water. Still or sparkling, in a small bottle. Price: 2 euros."),
    ("lemonade", "lemonade", "Lemonade. Homemade with lemon, mint and sugar. No alcohol. Price: 5 euros."),
    ("waiting", "waiting time, how long does the food take", "Waiting time. Food takes 10 to 15 minutes to arrive after ordering."),
    ("dish_of_day", "dish of the day, today's special", "Dish of the day. Today it is the pasta."),
    ("hours", "opening hours, open, close", "Opening hours. Open every day from 12:00 to 23:00. The kitchen takes last orders at 22:00."),
    ("payment", "payment, pay, bill", "Payment. Cash and credit cards are accepted. Service is included in the bill."),
]
FOOD = ("pasta", "pizza", "salad", "soup", "steak", "tiramisu", "breadsticks")
TEXT = {c: t for c, _, t in CARDS}
WORDS = {"pasta": "pasta|spaghetti", "pizza": "pizza", "salad": "salad", "soup": "soup", "steak": "steak|beef|meat",
         "tiramisu": "tiramisu|dessert|cake", "breadsticks": "bread ?sticks?|bread"}
ALLERGY = re.compile(r"allerg|intoleran|c(o)?eliac|\bnuts?\b|walnut|peanut|\bgluten|lactose|\bdairy", re.I)
ALLERGENS = {"nuts": r"nuts?\b|walnut|peanut", "gluten": r"gluten|c(o)?eliac", "milk": r"milk|lactose|dairy|cheese", "eggs": r"\beggs?\b"}


def has(card, allergen):
    m = re.search(r"Contains? ([^.]*)\.", TEXT[card])
    return bool(m and allergen in m.group(1))


NOT_ALLERGIC = re.compile(r"\b(?:not|never|no|(?:do|does|have|am|is|are)n['\u2019]?t)\b(?: \w+){0,2} (?:allergic|allerg(?:y|ies))\b", re.I)


def not_allergic(q):
    """True only for a clear "I am not allergic". Anything unclear stays with the allergy answer."""
    if not NOT_ALLERGIC.search(q) or re.search(r"\b(sure|know|think|maybe|but|only|just|except|if)\b", q, re.I):
        return False
    return not re.search(r"allerg|intoleran|c(o)?eliac", NOT_ALLERGIC.sub("", q), re.I)


def allergy_answer(q):
    """Fixed rule: read the card, never let the model decide. Returns (answer, card ids) or None."""
    if not ALLERGY.search(q):
        return None
    intro = "Good to know." if not_allergic(q) else "No jokes about allergies."
    dishes = [c for c in FOOD if re.search(r"\b(" + WORDS[c] + r")s?\b", q, re.I)]
    asked = [a for a, p in ALLERGENS.items() if re.search(p, q, re.I)]
    if dishes:
        parts = []
        for c in dishes[:2]:
            facts = [s for s in re.split(r"(?<=\.) ", TEXT[c]) if re.match(r"Contain|No nuts|Gluten-free|Vegan|Not vegan", s)]
            parts.append(f"{TEXT[c].split('.')[0]}: " + " ".join(facts))
        return intro + " The card says: " + " ".join(parts), dishes[:2]
    if intro == "Good to know.":
        return "Good to know. What can I get you?", []
    if asked:
        a = asked[0]
        bad = [c for c in FOOD if has(c, a)]
        return f"No jokes about allergies. On our cards, {a} {'are' if a.endswith('s') else 'is'} in the {', '.join(bad)}.", bad
    return "No jokes about allergies. Tell me the dish and I'll read you its card.", []


class Embedder:
    """all-MiniLM-L6-v2 in its small ONNX version."""
    def __init__(self):
        import onnxruntime as ort
        from huggingface_hub import hf_hub_download
        from tokenizers import Tokenizer
        repo = "sentence-transformers/all-MiniLM-L6-v2"
        self.tok = Tokenizer.from_file(hf_hub_download(repo, "tokenizer.json"))
        self.tok.enable_truncation(256); self.tok.enable_padding()
        self.net = ort.InferenceSession(hf_hub_download(repo, "onnx/model.onnx"), providers=["CPUExecutionProvider"])
        self.names = {i.name for i in self.net.get_inputs()}

    def __call__(self, texts):
        e = self.tok.encode_batch(list(texts))
        feed = {"input_ids": np.array([x.ids for x in e], "int64"), "attention_mask": np.array([x.attention_mask for x in e], "int64"),
                "token_type_ids": np.array([x.type_ids for x in e], "int64")}
        h = self.net.run(None, {k: v for k, v in feed.items() if k in self.names})[0]
        m = feed["attention_mask"][..., None].astype("float32")
        v = (h * m).sum(1) / m.sum(1)
        return (v / np.linalg.norm(v, axis=1, keepdims=True)).astype("float32")


class Search:
    def __init__(self, embed):
        self.embed = embed
        self.X = embed([f"{n}. {t}" for _, n, t in CARDS])
        try:
            import faiss
            self.index = faiss.IndexFlatIP(self.X.shape[1]); self.index.add(self.X)
        except ImportError:
            self.index = None

    def __call__(self, q):
        v = self.embed([q])
        if self.index is not None:
            s, i = self.index.search(v, 1); return CARDS[int(i[0][0])][0], float(s[0][0])
        s = (self.X @ v[0]); i = int(s.argmax()); return CARDS[i][0], float(s[i])


SEARCH = None


def handle(body):
    """Returns (body for the model or None, ready answer or None, info)."""
    msgs = body.get("messages") or []
    if len(msgs) < 2 or not msgs[0].get("content", "").startswith("You are the waiter"):
        return body, None, {}
    q = msgs[-1]["content"]
    fixed = allergy_answer(q)
    if fixed:
        return None, fixed[0], {"card": "allergy rule: " + ", ".join(fixed[1]), "score": 1.0}
    card, score = SEARCH(q)
    if score < MIN_SCORE:
        return body, None, {"card": "", "best": card, "score": round(score, 3)}
    msgs = [dict(m) for m in msgs]
    msgs[0]["content"] += "\nMenu information: " + TEXT[card]
    return {**body, "messages": msgs}, None, {"card": card, "score": round(score, 3)}


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *a): pass

    def send(self, code, data):
        self.send_response(code); self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data))); self.end_headers(); self.wfile.write(data)

    def do_GET(self):
        try:
            with urllib.request.urlopen(MODEL_URL + self.path, timeout=5) as r: self.send(r.status, r.read())
        except Exception as e: self.send(503, json.dumps({"error": str(e)}).encode())

    def do_POST(self):
        try:
            t = time.perf_counter()
            body = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))))
            new, ready, info = handle(body)
            rag_ms = (time.perf_counter() - t) * 1000
            if ready is not None:
                out = {"object": "chat.completion", "model": "card", "choices": [{"index": 0, "finish_reason": "stop", "message": {"role": "assistant", "content": ready}}]}
            else:
                req = urllib.request.Request(MODEL_URL + self.path, json.dumps(new).encode(), {"Content-Type": "application/json"})
                with urllib.request.urlopen(req, timeout=120) as r: out = json.loads(r.read())
            out["rag_card"] = info.get("card", "")
            q, a = body["messages"][-1]["content"], out["choices"][0]["message"]["content"]
            row = {"time": time.strftime("%H:%M:%S"), "question": q, **info, "rag_ms": round(rag_ms, 1), "total_ms": round((time.perf_counter() - t) * 1000), "answer": a}
            print(f"{q}  ->  [{info.get('card') or 'no card'}]  {a}", flush=True)
            with open(LOG, "a", encoding="utf-8") as f: f.write(json.dumps(row, ensure_ascii=False) + "\n")
            self.send(200, json.dumps(out).encode())
        except BrokenPipeError: pass
        except Exception as e:
            print("ERROR:", type(e).__name__, e, flush=True)
            try: self.send(502, json.dumps({"error": str(e)}).encode())
            except BrokenPipeError: pass


MENU_TESTS = [("How much is the steak?", "steak"), ("What is in the soup?", "soup"), ("What does the pizza cost?", "pizza"),
              ("Which ingredients are in the salad?", "salad"), ("What do you put in the spaghetti?", "pasta"), ("How much is a glass of red wine?", "red_wine"),
              ("How much is the dessert?", "tiramisu"), ("What do I get on the side with my steak?", "steak"), ("How late can we stay tonight?", "hours"),
              ("I only have cash with me, is that okay?", "payment")]
SMALL_TALK = ["Do you like cats?", "Do you like your job?", "Where can I charge my phone?", "My soup is cold.", "Are you always this sarcastic?",
              "Do you think she likes me?", "Can I change tables?", "Potato."]


def test():
    ok = 0
    for q, gold in MENU_TESTS:
        c, s = SEARCH(q); ok += c == gold
        print(f"{'OK ' if c == gold else 'BAD'} {s:.2f}  {q}  ->  {c}")
    print(f"Recall@1 = {ok}/{len(MENU_TESTS)}\nSmall talk (no card needed, threshold {MIN_SCORE}):")
    for q in SMALL_TALK:
        c, s = SEARCH(q); print(f"    {s:.2f}  {q}  ->  {c if s >= MIN_SCORE else 'no card'}")
    print("Allergy rule:", allergy_answer("I am allergic to nuts. Can I eat the salad?")[0])


if __name__ == "__main__":
    print("Loading menu search...", flush=True)
    SEARCH = Search(Embedder())
    print("FAISS:", "yes" if SEARCH.index is not None else "no, using numpy for the same search")
    if sys.argv[1:] == ["test"]: test()
    else: ThreadingHTTPServer(("127.0.0.1", PORT), Handler).serve_forever()
