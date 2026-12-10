# EvoLife — 15-minute course demo (plan + speaker script)

Audience: 3D AI programming course. **Demo only — no source code on screen.**
Format: one continuous live run of the standalone player, driven manually.

> **This replaces the earlier version of this document.** The guided five-chapter
> showcase and the policy-selection panel no longer exist. The app now boots
> straight into the live sandbox, and *you* drive the camera, the selection, and
> the experiment. Everything below assumes that.

---

## 0. Pre-flight (10 minutes before, not on stage)

1. Launch `Build\EvoLifeDemo.exe`. It opens **fullscreen at your display's native
   resolution** (2560×1440 on the presentation machine).
2. On the start screen set the seed. Use **62** — the numbers you quote at the end
   were measured on that seed.
3. Press **Start Simulation**. Confirm the world builds and animals appear.
4. Click a deer — the card on the left must expand with meters and a genome block.
5. Check the right rail shows `BIRTHS` and `DEATHS BY CAUSE`.
6. Press `F8` to reopen the start screen, and start again cleanly for the real run.
7. Notifications off, audio muted.

### Controls you must know cold

| Key | Does |
|---|---|
| `F1`–`F5` | overview · free camera · animal follow · herd follow · hunt camera |
| `W A S D` + right mouse | fly the free camera |
| left click | select an animal (expands the card) |
| `P` | pause / resume |
| `[` / `]` | jump to dusk / dawn |
| `H` | hide the HUD |
| `F8` | reopen the start screen |

`Enter` starts the simulation from the start screen. The keys are no longer
labelled on screen, so they only exist if you remember them.

**Restart drill:** `F8` → set seed → **Start Simulation**. That is the whole
recovery procedure. If the player dies entirely, relaunch the exe.

---

## 1. Timing plan

Total 15:00 — 13:15 of content, 1:45 of slack. Do not spend the slack early.

| Time | Beat | On screen | Under pressure |
|---|---|---|---|
| 0:00–1:00 | **Start screen** — one number makes the world | start screen | never cut |
| 1:00–3:00 | **Living ecosystem** — world, biomes, seasons | `F1` overview + rail | shorten to 1:00 |
| 3:00–6:00 | **One animal's mind** — the hybrid AI | `F3` follow + card | **never cut — this is the talk** |
| 6:00–7:45 | **Genome and inheritance** | card genome block | shorten to 1:00 |
| 7:45–10:30 | **Disturbance experiment** — wildfire → recovery | rail ENVIRONMENT | shorten to 1:30 |
| 10:30–12:00 | **Population balance + honest limits** | rail BIRTHS / DEATHS | never cut |
| 12:00–13:15 | **The 3D engineering** | free camera `F2` | **cut first** |
| 13:15–15:00 | Buffer / questions | overview | — |

**If you are 2 minutes behind at the genome beat:** drop the engineering beat and
cut the wildfire to "trigger it, one sentence, move on".

---

## 2. Speaker script

Bracketed lines are actions, not text to say.

---

### Beat 1 — Start screen (0:00–1:00)

[The start screen is up before you begin talking.]

> This is EvoLife — a 3D wildlife ecosystem in Unity. Everything you are about to
> see is one live simulation, not a recording.
>
> Look at what this screen asks for. One number.
>
> That number generates the entire world: the terrain, the four biomes, three
> hundred and twenty plants, seven water sources, and every animal — where it
> starts and what genes it carries. Nothing in the scene is placed by hand. The
> saved Unity scene contains twenty-two objects: a camera, a light, and some empty
> containers. Everything else is derived from the seed at runtime.
>
> That is what makes the project a laboratory rather than a level. I can restart
> and get the identical world back, which is the precondition for comparing
> anything to anything.

[Press **Start Simulation**.]

---

### Beat 2 — Living ecosystem (1:00–3:00)

[Press `F1` for the overview.]

> The world is about seventy-two units of playable radius, and it is not four
> coloured circles — it is four overlapping biomes. Forest to the north, wetland
> to the south-west, a rocky shelf to the south-east, grassland filling the rest.
>
> Those are not textures. Each biome has its own plant regeneration rate, its own
> density, its own temperature. A deer standing in the wetland is in a genuinely
> different situation from one on the rock.

[Point at the right rail.]

> The panel on the right is the instrument. Population by species, alive counts,
> carcasses. Below that, births and deaths — I'll come back to those.
>
> The season block is live. A full year is twenty minutes of real time, five
> minutes per season. Seasons are not cosmetic: they change how fast plants
> regrow, how much water recharges, how hungry a wolf has to be before it hunts,
> and in autumn and winter they switch on migration goals, so the herds actually
> move across the map.
>
> And the plants are consumable. Watch one shrink as a deer eats — it is the same
> object the whole time, its food value dropping and refilling in place. When it
> is stripped bare it waits before regrowing, so a herd cannot camp on one bush.

[Optional, if the clock is generous: press `[` for dusk to show the day/night cycle.]

---

### Beat 3 — One animal's mind (3:00–6:00) — **the core**

[Press `F3` to follow an animal, then click it to expand the card.]

> This is the part I actually care about. Everything in this card is what that one
> animal knows and what it decided.
>
> At the top, its biology — health, hunger, thirst, energy, age. These are the
> source of truth. Nothing in the AI writes to them directly. The AI can only
> *act*, and acting is what changes them.
>
> Below, its state: what it is doing, and what it wants. Right now it says
> **Walking → Drink**. That arrow is the whole architecture in one line.

> **The AI is a hybrid.** Two layers.
>
> The lower layer is a deterministic **ecological planner**. It answers the slow
> question: what should this animal be trying to do for the next several seconds?
> Forage. Drink. Regroup with the herd. Migrate. Feed on a carcass. Court a mate.
> That intent is chosen from needs, role, threat, group state, season and
> available resources. That is the "Drink" half of the line.
>
> The upper layer is a **recurrent neural policy**, trained with reinforcement
> learning through Unity ML-Agents. It takes tactical control exactly when tactics
> matter — fleeing, stalking, chasing, attacking. That is the "Walking" half:
> the actual path through the trees.
>
> Concretely, the network sees a seventy-two-value observation vector every step:
> its own vitals, its own genes, direction and distance to the nearest plant, the
> nearest water, the nearest deer, the nearest wolf — each with a separate flag
> for "is anything actually there", so that *nothing sensed* and *standing on it*
> are never confused. Plus its intent, its navigation goal, herd context,
> walkability, time of day, season, temperature and forage abundance.
>
> It outputs four things: forward speed, steering, effort — the sprint dial — and
> one discrete choice out of six: nothing, eat, drink, attack, rest, or request
> reproduction.
>
> And then the planner arbitrates. If the network asks for something that makes no
> sense — attacking out of range, eating with nothing in front of it — the action
> is discarded as a safe no-op.
>
> The card also tells you which brain is driving. It says **LearnedPpo** — the
> neural policy is in control of this animal right now.

[If a wolf is nearby, press `F5` for the hunt camera.]

> If a hunt starts, watch the phases — the pack searches, stalks, chases, attacks.
> Those phases are the planner. The path each wolf takes between the trees is the
> network.

---

### Beat 4 — Genome and inheritance (6:00–7:45)

[Stay on the card; point at the GENOME block.]

> Every animal carries nine named traits: movement speed, sprint speed, vision
> range, maximum energy, metabolism, body size, aggression, reproduction
> threshold, maximum age. This individual's values are here.

[Click a second animal to compare, or select an animal with Generation > 0.]

> When two eligible animals mate, the child genome comes from crossover of both
> parents plus mutation. Not a copy, not random. The card shows generation and
> parents, so you can see a lineage.
>
> Two details worth pointing out. First, the genes have consequences — a higher
> speed gene really does make the animal faster, a higher metabolism gene really
> does make it burn energy faster and need to eat more often. The genome decodes
> into capability multipliers that the body applies.
>
> Second, a deliberate restriction: **body size is visual only**. A bigger deer is
> drawn bigger, but it does not get a bigger collider, more speed, or longer
> senses. If appearance silently changed the physics, you could never tell whether
> a lineage was winning because of its genes or because of a rendering side
> effect.

---

### Beat 5 — Disturbance experiment (7:45–10:30)

> Now let me turn the demo into an experiment. Note the current numbers — prey,
> predators, births, deaths.

[In the rail: **ENVIRONMENT** → click a biome (say **Forest**) → click **Wildfire**.]

> I have just set fire to the forest.
>
> Watch the ground, and then watch the animals — because this is the point:
> **nobody told them there is a fire.** There is no "run away from fire" behaviour
> anywhere in this project. What they experience is that the food in their area
> got worse. Hunger rises, the planner switches their intent from resting or
> regrouping to foraging, and they leave. The dispersal is emergent, not scripted.
>
> The fire multiplies the remaining food in each plant by a fraction — it does not
> delete the plants. They are still there, just stripped, and they will regrow at
> the biome's own rate.

[Let it run. Then click **Food boom**.]

> Now the recovery. Watch the population respond.
>
> This is the shape of every ecology question worth asking: baseline,
> perturbation, recovery, measurement. On a fixed seed I can run the identical
> disturbance against a different configuration and compare fairly.

---

### Beat 6 — Population balance and honest limits (10:30–12:00)

[Point at `BIRTHS` and `DEATHS BY CAUSE` in the rail.]

> These two blocks are the population balance. Births per role on top, and below,
> every way an animal can die: predation, starvation, dehydration, old age,
> environmental.
>
> Note that they are always shown, including the zeros. A cause reading zero is a
> result — it tells you nothing is quietly starving. Hiding empty rows is how you
> end up not noticing that your ecosystem is being propped up by the wrong thing.
>
> One honest caveat on the births figure: it counts the founding generation, so it
> starts at the initial population rather than at zero and climbs from there.

> Now the measured results. These come from a calibrated run — seed sixty-two, two
> hundred simulated seconds, full density:
>
> - Prey eighty to eighty-two, predators twelve to thirteen. No collapse, no
>   explosion.
> - Five births, two predation deaths. **Zero** starvation, **zero** dehydration.
> - Forty pack hunts started, two succeeded. Most hunts fail — which is what
>   happens in the field.
> - Projected annual predation: about **fifteen percent** of the prey population.
>
> That last number is the one I am proud of, because it was not tuned to look
> nice. Published wolf–deer field studies put annual predation at roughly fifteen
> to twenty percent. The simulation lands at the bottom edge of the real measured
> range.
>
> Two things I have to be straight about. That measurement was taken with a
> population ceiling in place; the build you are watching runs uncapped, so the
> live numbers can drift away from the report. And **the neural policy is still
> labelled experimental** — it runs, the model ships inside the build, its hash is
> recorded, but the last long training run did not pass the ecosystem stability
> gates and I have not completed the locked ten-seed acceptance suite.
>
> So I am not telling you the learned policy beats the hand-written baseline. One
> good seed is calibration evidence. It is not proof of equilibrium.
>
> That distinction — between "my demo looked good" and "my system passed its
> acceptance criteria" — is the actual lesson of this project.

---

### Beat 7 — The 3D engineering (12:00–13:15) — *cut this first*

[Press `F2` and fly the camera.]

> Briefly on the 3D side, since that is what this course is about.
>
> Rendering is URP with hand-written stylized shaders — no photoreal ambition,
> deliberately. Vegetation is GPU-instanced. Animals are low-poly with animation
> driven by a few parameters — speed, turn rate, moving, plus activity and intent
> — and root motion switched off, because the simulation owns movement, not the
> animation clips.
>
> The structural rule that made this maintainable: on every creature, the
> simulation, the AI and the collider live on the root object, and the visible
> mesh is a child. I can swap the entire model without touching one line of
> behaviour.
>
> The interface is the same story — there is no UI in the scene at all. Every
> panel, button and bar is constructed in C# at runtime from one shared theme, and
> even the rounded corners are generated as a nine-sliced texture in code.
>
> Same discipline on the training side: the demo scene is not the training scene.
> Training runs in a minimal environment with the effects off, because demo
> numbers are not experiment results.

---

### Close (13:15)

> So: a 3D ecosystem generated from a single number, where the slow decisions are
> deterministic and inspectable, the fast decisions are learned, every animal will
> tell you which was which, and the whole thing is judged against field
> measurements rather than against how good it looks.
>
> Happy to take questions, or to fly the camera anywhere you want.

---

## 3. Questions to expect

| Question | Answer |
|---|---|
| **Why hybrid instead of end-to-end?** | End-to-end needs enormous training to discover long-horizon needs like "migrate in autumn". The planner supplies that structure correctly and for free; the network spends its capacity on tactics, where it wins. And the split stays inspectable. |
| **Why recurrent?** | Stalking, fleeing and hunt phases depend on what happened a moment ago, not only the current frame. |
| **Can you switch to the scripted baseline?** | Not from the UI any more — the entry screen resolves it automatically, using the learned policy when its models are ready and the deterministic planner when they are not. Both still exist in code and share the same observations and the same action executor. |
| **How long did training take?** | Roughly five to ten hours for the five-stage recurrent curriculum with four parallel environments. There is a thirty-minute quick profile, but that is a pipeline sanity check, not a policy. |
| **Is the baseline cheating?** | No. Both brains use the same observations, the same action executor and the same interaction APIs. Neither has a privileged eat, drink or attack path. |
| **How do plants work?** | Each plant is a persistent object with a food value that drops when eaten and refills in place at a rate set by biome and active events. It is never destroyed or respawned. Visual shrinking is cosmetic — only the mesh child scales. |
| **What limits the population?** | Nothing artificial any more. The ceiling has been removed, so population is bounded only by forage, water, predation and ageing. |
| **Where does the data go?** | A FastAPI service with SQLite: run records, population snapshots, per-creature lifetimes, generation summaries. Batched every five seconds, retained on failure, and off by default — the demo runs standalone. |
| **Is it deterministic?** | World *generation* is. The seed derives independent random streams per subsystem, so changing plant density cannot shift the genetics. Frame-for-frame determinism is not claimed — physics and float drift still diverge. |
| **Can I break it live?** | Yes. Add or remove animals, trigger world-wide events, pause, change time scale, or reset the world. |

---

## 4. Hard rules for the delivery

- **Never open the code editor.** If asked about implementation, describe it and
  offer the repository afterwards.
- **Never claim the learned policy beats the baseline.** Say "not yet
  demonstrated".
- **Do not present the report numbers as live readings.** They were measured with
  a population ceiling that this build no longer has.
- If the wildfire is slow to land visually, keep talking about the *mechanism* —
  the visual is not the evidence, the population delta is.
- If population runs away, use `−1` on prey or **Reset world**. Say what you are
  doing and why; an unbounded ecosystem overshooting is a real result, not a bug
  to hide.

---

## 5. If they ask you to open the Unity Editor

Assume someone will. The "no code on screen" rule still holds — the Editor is not
code, it is structure, and structure is the best answer you have.

### 5.1 Answer from Play mode

Two of the three most likely Editor questions look bad in Edit mode and excellent
in Play mode. Before the session, **enter Play mode once, let the world build, and
leave the Editor sitting there.**

### 5.2 Two traps

**Trap 1 — the demo scene is almost empty.** `EvoLifeDemo.unity` holds 22
GameObjects: a camera, a light, a ground collider and empty containers. No
terrain, no plants, no animals. Opened cold it looks like a broken project.

> "The scene is deliberately almost empty. The terrain, the biomes, the plants and
> every animal are built at runtime from the seed. That is exactly *why* one number
> reproduces the whole world. Watch the hierarchy fill up when I press Play."

**Trap 2 — the creature prefab looks unconfigured.** In Edit mode
`Herbivore.prefab` shows `Behavior Name: My Behavior`, observation size 1, no
model — flatly contradicting the seventy-two-value story.

> "Those are placeholders. The agent writes the real behavior name, observation
> size and action spec at initialization from the creature's role — which is why
> the same prefab serves both species, and why I cannot ship a prefab whose
> observation size disagrees with the trained model."

Then show the live values on a running deer in Play mode.

### 5.3 The safe five

| # | Show | Why it lands |
|---|---|---|
| 1 | Hierarchy filling up on Play | Procedural generation, visibly |
| 2 | `Herbivore.prefab` in Prefab Mode | Root = brain, `Visual/` = mesh |
| 3 | `EvoLife.AI.asmdef` in the Inspector | Module boundaries the compiler enforces |
| 4 | `EvoLifeHerbivore.onnx` in the Inspector | The actual network, with a hash |
| 5 | Test Runner, one green suite | ~370 tests — contracts, not pixels |

### 5.4 Question → where to click → what to say

| Question | Where | What to say |
|---|---|---|
| **"Show me the scene."** | `Scenes/EvoLifeDemo.unity` | See Trap 1, then press Play. |
| **"Where is the neural network?"** | `Resources/Presentation/Models/EvoLifeHerbivore.onnx` | "Two ONNX exports, one per role, inside Resources so the build runs inference with no Python." Then `model-manifest.json`: schema, observation size, SHA-256 per file. "That hash proves which weights are in the build." |
| **"Show me the ML-Agents component."** | Play mode → live deer → Behavior Parameters | See Trap 2. |
| **"How is the project organized?"** | `EvoLife.AI.asmdef` → references | "Thirteen assemblies, one per domain. This list *is* the dependency direction — AI physically cannot reference Analytics or UI. The compiler rejects it." |
| **"Do you have tests?"** | Window > General > Test Runner | Run **one** suite, e.g. `GeneticOperatorsTests`. Never all of them live. |
| **"Show me the reward function."** | Don't. Point at `CreatureObservationSchemaTests` | "The schema's ordering and size are locked by a contract test, so the observation layout cannot drift away from the trained model." |
| **"How does animation work?"** | `Animations/Imported/Deer.controller` → Animator | Parameters include `Speed`, `TurnRate`, `Moving`, `Activity`, `Intent`; root motion off. **Best version:** in Play mode watch `Intent` change live. |
| **"Why is the training scene different?"** | `Scenes/EvoLifeTraining.unity` | It has **one** GameObject. "That is the entire training environment. Demo visuals would just burn CPU, and demo numbers are not experiment results." |
| **"What's the frame rate?"** | Profiler — lead with the caveat | "Editor Play-mode numbers are not a measurement. A real profiling pass on the standalone build is on my remaining-work list, and I'd rather say that than quote a number I don't trust." |
| **"Show the Scene view while it runs."** | Play, then the Scene tab | **Volunteer this.** Flying through a running simulation is the one thing the standalone build cannot do. |

### 5.5 Never do this live

- **Don't edit a `.cs` file** — recompile plus domain reload is dead air.
- **Don't run the whole test suite.** One suite.
- **Don't run `EvoLife > Presentation > Repair Tracked Assets`.** It rewrites
  prefabs, scenes and materials and saves the asset database. It is a repair tool.
- **Don't quote Editor frame times** as a result.
- **Don't run the Editor and the standalone build at full density at once.**

### 5.6 If the Editor misbehaves

Say so, close it, go back to the build. "The Editor state isn't what I want to
show you — the shipped build is the honest artefact anyway, since that's what the
evaluation runs against." A presenter who abandons a broken detour in five seconds
reads as competent; one who fights it for two minutes does not.
