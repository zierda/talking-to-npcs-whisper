"""Compare the rule-based fuzzy intent parser with two learned/semantic alternatives
on the same Whisper transcripts. Thresholds are tuned on S01 (development speaker) and
reported on speaker2 + speaker3 (S02-S03, never used for tuning)."""
import json, re, time
import numpy as np, pandas as pd, spacy
from sklearn.feature_extraction.text import TfidfVectorizer
from sklearn.pipeline import make_union
from sklearn.linear_model import LogisticRegression

CONTR = {"what's": "what is", "where's": "where is", "who's": "who is", "how's": "how is", "that's": "that is",
         "there's": "there is", "it's": "it is", "let's": "let us", "i'm": "i am", "you're": "you are",
         "we're": "we are", "they're": "they are", "i've": "i have", "i'll": "i will", "you'll": "you will",
         "i'd": "i would", "we'd": "we would", "you'd": "you would", "they'd": "they would", "we'll": "we will",
         "we've": "we have", "they'll": "they will", "don't": "do not", "doesn't": "does not", "didn't": "did not",
         "can't": "cannot", "won't": "will not", "isn't": "is not", "aren't": "are not", "wasn't": "was not",
         "couldn't": "could not", "shouldn't": "should not", "wouldn't": "would not", "c'mon": "come on",
         "gonna": "going to", "wanna": "want to", "gotta": "got to"}
NUM = {w: str(i) for i, w in enumerate("zero one two three four five six seven eight nine ten".split())}

def norm(t):
    if not isinstance(t, str) or not t.strip(): return ""
    s = t.lower().replace("’", "'").replace("-", " ")
    s = re.sub(r"\[[^\]]*\]|\([^\)]*\)|\*[^\*]*\*", " ", s)
    s = re.sub(r"[^a-z0-9' ]+", " ", s); s = re.sub(r"\s+", " ", s).strip()
    out = []
    for w in s.split(" "):
        if w in CONTR: w = CONTR[w]
        else:
            w = w.strip("'")
            if w.endswith("'s"): w = w[:-2]
            w = NUM.get(w.replace("'", ""), w.replace("'", ""))
        if w: out.append(w)
    return " ".join(out)

cfg = json.load(open("intents.json"))
dlg = {"food": ["Yes", "No"], "dessert": ["Yes", "No"], "often": ["Yes", "No"], "pet": ["CatPerson", "DogPerson"],
       "dance": ["Yes", "No"], "night": ["Yes", "No"], "lovefirst": ["Yes", "No"], "seconddate": ["Yes", "No"],
       "order": ["Dish", "No"], "where": ["Place"]}
intents = cfg["intents"]; names = [i["name"] for i in intents]

def candidates(npc_field):
    npc, _, ctx = npc_field.partition("@")
    if ctx in dlg: return dlg[ctx]
    out = []
    for i in intents:
        if i.get("dialogueOnly"): continue
        n = i.get("npcs") or []
        if "*" in n or npc in n: out.append(i["name"])
    return out

X_tr, y_tr = [], []
for i in intents:
    for p in i["patterns"]:
        X_tr.append(norm(p)); y_tr.append(i["name"])

df = pd.read_csv("bench_20261209_071727.csv")
df["text"] = df.transcript.map(norm)
df["split"] = np.where(df.speaker == "S01", "dev", "test")
df["cands"] = df.npc.map(candidates)

# ---- Method B: TF-IDF (word + character n-grams) + logistic regression trained on the patterns
vec = make_union(TfidfVectorizer(analyzer="word", ngram_range=(1, 2), sublinear_tf=True),
                 TfidfVectorizer(analyzer="char_wb", ngram_range=(2, 4), sublinear_tf=True))
Xv = vec.fit_transform(X_tr)
clf = LogisticRegression(C=20, max_iter=5000).fit(Xv, y_tr)
cls = list(clf.classes_)

def lr_scores(texts):
    P = clf.predict_proba(vec.transform(texts))
    return [{c: P[k, j] for j, c in enumerate(cls)} for k in range(len(texts))]

# ---- Method C: pretrained word embeddings (spaCy en_core_web_md, 300-d), nearest pattern by cosine
nlp = spacy.load("en_core_web_md", disable=["parser", "ner", "tagger", "lemmatizer", "attribute_ruler"])
def emb(t):
    v = nlp(t).vector; n = np.linalg.norm(v); return v / n if n > 0 else v
pat_emb = np.stack([emb(t) for t in X_tr]); pat_lab = np.array(y_tr)

def emb_scores(texts):
    out = []
    for t in texts:
        if not t: out.append({}); continue
        s = pat_emb @ emb(t)
        d = {}
        for lab, v in zip(pat_lab, s): d[lab] = max(d.get(lab, -1), float(v))
        out.append(d)
    return out

def decide(scores, cands, tau, renorm):
    sc = {c: scores.get(c, 0.0) for c in cands}
    if not sc: return "Unknown"
    if renorm:
        z = sum(sc.values()) or 1.0; sc = {k: v / z for k, v in sc.items()}
    best = max(sc, key=sc.get)
    return best if sc[best] >= tau else "Unknown"

def metrics(d, pred):
    exp = d.expected_intent.values; p = np.asarray(pred)
    ins = exp != "Unknown"
    return dict(n=len(d), acc=(p == exp).mean(), in_scope=(p[ins] == exp[ins]).mean(),
                oos_reject=(p[~ins] == "Unknown").mean(), wrong_action=((p != exp) & (p != "Unknown")).sum())

t0 = time.perf_counter(); df["lr"] = lr_scores(df.text.tolist()); t_lr = (time.perf_counter() - t0) / len(df) * 1000
t0 = time.perf_counter(); df["em"] = emb_scores(df.text.tolist()); t_em = (time.perf_counter() - t0) / len(df) * 1000

methods = {"LR": ("lr", True, np.arange(0.20, 0.96, 0.01)), "EMB": ("em", False, np.arange(0.50, 0.99, 0.01))}
rows, taus = [], {}
for name, (col, rn, grid) in methods.items():
    dev = df[df.split == "dev"]
    best = max(grid, key=lambda t: (metrics(dev, [decide(s, c, t, rn) for s, c in zip(dev[col], dev.cands)])["acc"], -abs(t - 0.5)))
    taus[name] = round(float(best), 2)
    df["pred_" + name] = [decide(s, c, best, rn) for s, c in zip(df[col], df.cands)]
df["pred_FUZZY"] = df.predicted_intent

for model in ["ggml-tiny.en", "ggml-base.en", "ggml-small.en"]:
    for split in ["dev", "test"]:
        d = df[(df.model == model) & (df.split == split)]
        for m in ["FUZZY", "LR", "EMB"]:
            r = metrics(d, d["pred_" + m]); r.update(model=model, split=split, method=m); rows.append(r)
res = pd.DataFrame(rows)[["model", "split", "method", "n", "acc", "in_scope", "oos_reject", "wrong_action"]]
pd.set_option("display.width", 200)
print(res.round(3).to_string(index=False))
print("tau", taus, "ms/sentence LR %.2f EMB %.2f" % (t_lr, t_em))
# reference transcripts (perfect ASR) on test speakers, to separate NLU from ASR errors
d = df[(df.model == "ggml-small.en") & (df.split == "test")].copy(); d["text"] = d.reference.map(norm)
lr_ref = lr_scores(d.text.tolist()); em_ref = emb_scores(d.text.tolist())
for m, sc, rn in [("LR", lr_ref, True), ("EMB", em_ref, False)]:
    print("reference text", m, metrics(d, [decide(s, c, taus[m], rn) for s, c in zip(sc, d.cands)]))
res.to_csv("nlu_comparison.csv", index=False)
bad = df[(df.model == "ggml-small.en") & (df.split == "test")]
for m in ["FUZZY", "LR", "EMB"]:
    e = bad[bad["pred_" + m] != bad.expected_intent]
    print("\n", m, "errors:"); print(e[["npc", "expected_intent", "transcript", "pred_" + m]].to_string(index=False))

# ---- Hybrid: keep the rule-based decision; only when it says Unknown, accept a confident LR prediction
def hybrid(row, tau_h):
    if row.pred_FUZZY != "Unknown": return row.pred_FUZZY
    return decide(row.lr, row.cands, tau_h, True)
dev = df[df.split == "dev"]
grid = np.arange(0.50, 1.00, 0.01)
def dev_obj(t):
    p = [hybrid(r, t) for r in dev.itertuples()]; m = metrics(dev, p); return (m["acc"] - 0.01 * m["wrong_action"], t)
tau_h = max(grid, key=dev_obj)
df["pred_HYB"] = [hybrid(r, tau_h) for r in df.itertuples()]
print("\nHYBRID tau_h=%.2f" % tau_h)
rows = []
for model in ["ggml-tiny.en", "ggml-base.en", "ggml-small.en"]:
    for split in ["dev", "test"]:
        d = df[(df.model == model) & (df.split == split)]
        for m in ["FUZZY", "LR", "EMB", "HYB"]:
            r = metrics(d, d["pred_" + m]); r.update(model=model, split=split, method=m); rows.append(r)
res = pd.DataFrame(rows)[["model", "split", "method", "n", "acc", "in_scope", "oos_reject", "wrong_action"]]
print(res[res.split == "test"].round(3).to_string(index=False))
res.to_csv("nlu_comparison.csv", index=False)
d = df[(df.model == "ggml-small.en") & (df.split == "test")]
print(d[d.pred_HYB != d.expected_intent][["npc", "expected_intent", "transcript", "pred_HYB"]].to_string(index=False))
