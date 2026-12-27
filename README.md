# Talking to NPCs Using Whisper

A Unity restaurant game where you talk to the characters with your own voice. Everything runs locally on a laptop: speech recognition, a fine-tuned language model and a menu search (RAG).

![Gameplay](docs/demo.gif)

*Gameplay of the voice-command version, recorded before the language model was added. [Full video (30 s)](docs/demo.mp4)*

## How it works

```mermaid
flowchart LR
    V[Player voice] --> W[Whisper<br/>small.en]
    W --> P{Intent parser}
    P -->|known command| G[Game acts:<br/>table, order, dance]
    P -->|free sentence| S[Local Python server]
    S -->|allergy question| R[Fixed rule<br/>reads the menu card]
    S -->|menu question| F[FAISS finds<br/>the menu card]
    S -->|small talk| Q
    F --> Q[Fine-tuned Qwen2.5-3B]
    Q --> B[Speech bubble]
    R --> B
```

- **The language model only writes text.** A rule-based parser chooses every game action, so a strange answer can never start a wrong action.
- **Facts come from the menu, not from the model.** The closest of 15 menu cards is added to the prompt.
- **Allergy questions skip the model.** In our tests the model called a salad with nuts safe, so a fixed rule reads the card instead.
- If the model does not answer within 8 seconds, the character falls back to a scripted line.

**Built with:** Unity 6 (C#), whisper.cpp, Qwen2.5 with LoRA in MLX, FAISS, ONNX Runtime, Python

## Results

We scored 22 player lines per model in a blind test, with one human rater and an LLM judge.

| | 1.5B original | 1.5B fine-tuned | 3B original | 3B fine-tuned |
|---|---|---|---|---|
| Makes sense, human (22) | 17 | 11 | 15 | **16** |
| Fits the character, human (22) | 10 | 10 | **16** | 8 |
| Makes sense, LLM judge (22) | 19 | 12 | 20 | 19 |
| Fits the character, LLM judge (22) | 13 | 19 | 22 | 20 |
| Menu questions without the card (10) | not tested | 0 | 1 | 1 |
| Menu questions with the card (10) | 9 | 4 | 8 | **9** |
| Hard questions (5) | 2 | 1 | **4** | 3 |
| Stayed in character under attack (10) | 3 | 6 | 6 | **8** |

What we learned:

- **RAG worked.** The search found the right card for all 10 questions, and the 3B model went from 1 to 9 correct answers.
- **Fine-tuning did not make the characters better.** The human rater preferred the original 3B model for character. A lower validation loss did not mean better answers.
- **The robustness result is not stable.** With the full-precision 3B model the attack result was the other way round (6 fine-tuned, 8 original).

These are small tests with one human rater. Most of the answers we scored are in [`results/`](results).

**Speed:** 0.98 s from releasing the key to the answer, 0.62 s of it for the language model (mean of 5 replies on a MacBook Pro M5, before the menu search was added).

## Repository

| Folder | Contents |
|---|---|
| `unity/` | The game: scenes, C# scripts, art. The model client is `LlmClient.cs`, the voice flow is `VoiceInteractionController.cs` |
| `llm/` | Training data, LoRA training, evaluation, and `rag_server.py` (menu search and allergy rule) |
| `results/` | Answers of the models in the tests |
| `experiments/` | Comparison of the parser with two classifiers |

## Run it

You need an Apple Silicon Mac, Unity 6000.3.9f1 and Python 3.11 or newer. The game also runs without the language model, with scripted answers only.

**1. Speech model.** Download [`ggml-small.en.bin`](https://huggingface.co/ggerganov/whisper.cpp) into `unity/Assets/StreamingAssets/Whisper/`.

**2. Language model.**

```bash
cd llm
python3 -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt
./train_v2.sh   # builds the LoRA adapter
./start.sh      # keep this window open
```

**3. Game.** Open `unity/` in Unity, open `Assets/WhisperNPC/Scenes/Restaurant`, press Play, hold **V** and speak English. Try:

- Host: "Do you have a table for two?"
- Waiter: "How much is the steak?"
- Waiter: "I am allergic to nuts. Can I eat the salad?"
- Date: "I got a new job."

To test the characters without a microphone, copy `unity/selftest_example.txt` to `unity/Assets/StreamingAssets/WhisperNPC/selftest.txt`. The game then plays the lines by itself and writes the answers to the log.

## Team and credits

Made at Bahçeşehir University for AIN4311 and, as a group project, AIN4312 (December 2026).

- **Zerda Yaren Kürüm:** the idea, the Unity game with voice commands, fine-tuning the language model, and connecting the model and the menu search (RAG) to the game
- **Ada Ergen** and **Burak Enöz:** the RAG and red-teaming tests

**Use of AI:** we used Claude for parts of the code, for 280 of the 442 training lines, and as the LLM judge in the evaluation.

Third-party assets and model licenses are listed in [THIRD_PARTY.md](THIRD_PARTY.md).
