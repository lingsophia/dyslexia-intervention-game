# Game Mechanics and IRT Model Report

## Scope and sources

This report describes the game mechanics implemented in the Unity level controllers and the adaptive item-response-theory (IRT) client code. It focuses on player actions, response evaluation, feedback, and question selection; it is not a design specification for the wider research protocol. Mechanics that depend on scene wiring or helper components are called out as such.

## At a glance

The game set combines listening, phonological and morphological awareness, symbol and component manipulation, pitch/rhythm perception, recording, visual search, and working-memory sequence tasks. Most question-based games give immediate feedback and advance according to their own rules. They do not all have the same scoring or retry behavior.

Adaptive IRT is a separate layer over item selection. For tasks wired to it, the client can reorder the remaining items within the current level using a participant ability estimate (`theta`) and item difficulties (`beta`). It does not rewrite a game's interaction rules or generate new questions. Other games retain their normal fixed, shuffled, or game-specific adaptive schedules.

## Game mechanics

### Gameplay screenshots

Add one image per game under `Screenshots/Gameplay/`, using the filename shown in each caption. The image links below are ready to display the screenshots once those files are added. Use PNG, JPG, or another image format supported by the Markdown viewer.

#### Phonological awareness

![PA_Tone gameplay screenshot](Screenshots/Gameplay/PA_Tone.png)

![PA_Tone2 gameplay screenshot](Screenshots/Gameplay/PA_Tone2.png)

![PA_Onset gameplay screenshot](Screenshots/Gameplay/PA_Onset.png)

![PA_Rhyme gameplay screenshot](Screenshots/Gameplay/PA_Rhyme.png)

#### Morphological awareness, oral processing, and component ordering

![MA_Char gameplay screenshot 1](<Screenshots/Gameplay/MA_Char (1).png>)

![MA_Char gameplay screenshot 2](<Screenshots/Gameplay/MA_Char (2).png>)

![MA_Char gameplay screenshot 3](<Screenshots/Gameplay/MA_Char (3).png>)

![MA_SX gameplay screenshot 1](<Screenshots/Gameplay/MA_SX (1).png>)

![MA_SX gameplay screenshot 2](<Screenshots/Gameplay/MA_SX (2).png>)

![OPC_1_Drop gameplay screenshot](Screenshots/Gameplay/OPC_1_Drop.png)

![OPC_2_Pick gameplay screenshot](Screenshots/Gameplay/OPC_2_Pick.png)

![OR_Radical gameplay screenshot](Screenshots/Gameplay/OR_Radical.png)

![OR_Sub gameplay screenshot](Screenshots/Gameplay/OR_Sub.png)

![SX_Order gameplay screenshot](Screenshots/Gameplay/SX_Order.png)

#### Pitch and rhythm

![Pitch_Dis gameplay screenshot](Screenshots/Gameplay/Pitch_Dis.png)

![Pitch_Match gameplay screenshot](Screenshots/Gameplay/Pitch_Match.png)

![Rhythm_Dis gameplay screenshot](Screenshots/Gameplay/Rhythm_Dis.png)

![Rhythm_Rep gameplay screenshot](Screenshots/Gameplay/Rhythm_Rep.png)

#### Recording

![Record_RDN gameplay screenshot](Screenshots/Gameplay/Record_RDN.png)

![Record_WR gameplay screenshot](Screenshots/Gameplay/Record_WR.png)

#### Visual search and working memory

![Visual_Click gameplay screenshot 1](<Screenshots/Gameplay/Visual_Click (1).png>)

![Visual_Click gameplay screenshot 2](<Screenshots/Gameplay/Visual_Click (2).png>)

![Visual_Click gameplay screenshot 3](<Screenshots/Gameplay/Visual_Click (3).png>)

![Visual_Click gameplay screenshot 4](<Screenshots/Gameplay/Visual_Click (4).png>)

![Visual_Click gameplay screenshot 5](<Screenshots/Gameplay/Visual_Click (5).png>)

![Visual_Click gameplay screenshot 6](<Screenshots/Gameplay/Visual_Click (6).png>)

![Visual_Dot gameplay screenshot 1](Screenshots/Gameplay/Visual_Dot(1).png)

![Visual_Dot gameplay screenshot 2](Screenshots/Gameplay/Visual_Dot(2).png)

![WM_Auditory gameplay screenshot](Screenshots/Gameplay/WM_Auditory.png)

![WM_Visual gameplay screenshot 1](<Screenshots/Gameplay/WM_Visual (1).png>)

![WM_Visual gameplay screenshot 2](<Screenshots/Gameplay/WM_Visual (2).png>)

### Phonological awareness

| Game | Player interaction | Evaluation, feedback, and progression |
|---|---|---|
| **PA_Tone** | Hear a word and choose one of two pictured cards. | The selected image name is compared with the answer in the question row. Correct answers earn a point. A wrong answer receives feedback, then the prompt is replayed with the correct card highlighted. Content is selected by level and `a`/`b` variant; the controller does not explicitly shuffle questions. |
| **PA_Tone2** | Hear a three-clip sequence, then choose one of two pictured options. | The selected image name is checked against the row answer. Correct answers earn a point; on an incorrect answer, the prompt and correct option are replayed/shown. Uses the same level and `a`/`b` naming pattern as PA_Tone, with a different audio set. |
| **PA_Onset** | Hear a word and select one of two labeled choices. | The selected option is checked against the answer field; correct answers earn a point. Feedback is followed by audio from the question row. The onset interpretation is supported by the game name/data, but the controller itself does not explain the phonological construct. |
| **PA_Rhyme** | Hear a three-clip sequence, then choose between two options. | The script uses row data to determine the relevant sound difference and checks the selected option against the correct field. Correct answers earn a point; the sequence is replayed after responding. Data alternates between `orderAB` and `orderBA` according to attempt parity. |

### Morphological awareness, oral processing, and component ordering

| Game | Player interaction | Evaluation, feedback, and progression |
|---|---|---|
| **MA_Char** | Choose one of three options in response to a level-dependent instruction, such as finding a correct/different word, word class, or pronunciation. | The selected option is compared with the row answer. Correctness scores on the first attempt only. Level 2 supports retries after a wrong answer; other configured levels advance after the response. Options are permuted, with a special three-of-four choice pattern in levels 5–6. |
| **MA_SX** | Respond to know/don't-know prompts, then choose the missing word from three options. | The selected text must match the answer (or an eligible alternate answer); correct answers earn a point. Wrong answers are saved for review. Options are permuted; questions can be ordinary level items or saved wrong attempts. |
| **OPC_1_Drop** | Hear a prompt and select one of three text or image options. | A matching answer scores on the first correct attempt. A wrong answer leaves the same question active and replays the prompt. Questions and option positions are randomized. Despite the game name, this controller evaluates a selected option rather than a drag-and-drop placement. |
| **OPC_2_Pick** | View a question image, hear an audio prompt, then drag one of three image options to the interaction area and check. | The chosen image name is compared with the row's correct image. Only a first-attempt correct answer earns a point; a wrong answer replays the audio and leaves the question active. Questions/options are shuffled. Exact placement behavior also depends on the drag component and scene setup. |
| **OR_Radical** | Drag one of four image choices into a single answer slot for the displayed question, then check. | The slot image is checked against the row answer; a correct answer earns a point, while wrong items are saved for review. Option order is permuted. Level 1 uses a separate answer image; other levels place the answer component in the slot. |
| **OR_Sub** | Drag three component images into `a`, `b`, and `c` slots, then check. | All three slots must match their corresponding row fields to score a point. Incomplete answers are rejected with an instruction; wrong answers reveal the answer image and enter wrong-attempt review. The number of choices and image/button assignments vary by level. |
| **SX_Order** | Hear an optional prefix and shuffled word clips, then drag word tiles into answer slots to form a sequence. | A complete answer scores only if it exactly matches an allowed sequence in the row. Incomplete submissions show an instruction; wrong answers show/play a correct sequence. Tile order is randomized per question. |

### Pitch and rhythm

| Game | Player interaction | Evaluation, feedback, and progression |
|---|---|---|
| **Pitch_Dis** | Hear two notes and answer “same” or “different.” | The response is compared with the row answer; correct responses count toward the score and feedback is shown. Challenge mode has 23 questions. The item bank is grouped into four difficulty levels and shuffled; adaptive selection is also wired into this task. |
| **Pitch_Match** | Hear a target note three times, choose one of 12 note cups, hear the selected note, then confirm. | An exact match on confirmation earns a point. A wrong confirmation shows and plays the correct answer before advancing. The 12-note bank is shuffled; free mode starts another pass after each note has appeared once. |
| **Rhythm_Dis** | Hear two drum patterns and answer “same” or “different.” | The response is compared with the row label; correct answers count toward the score. Challenge mode has 23 questions. The pattern bank has four difficulty groups and is shuffled; adaptive selection is wired into this task. |
| **Rhythm_Rep** | Watch three practice playbacks of a rhythm, then tap along on the fourth. | A tap is counted as correct if it follows a triggered beat and has not been marked wrong. For adaptive response recording, a question is correct when at least half its scored taps are correct; the overall result uses correct taps divided by total beats. Challenge mode has 23 questions, with four difficulty groups and adaptive item selection. |

### Recording

| Game | Player interaction | Evaluation, feedback, and progression |
|---|---|---|
| **Record_RDN** | Record and submit two attempts for the displayed prompt. The player can submit or continue recording. | The controller records elapsed time and saves/uploads audio; it does not score response correctness. A `ManualUpdateQuestion` hook exists, but its scene wiring is outside the controller. |
| **Record_WR** | Browse a text-prompt carousel and record/submit each prompt; navigation can revisit prompts. | There is no correctness score. The controller records prompt/total time and completes after submissions progress past the prompt list. Prompt order is not randomized in the controller. |

### Visual search and working memory

| Game | Player interaction | Evaluation, feedback, and progression |
|---|---|---|
| **Visual_Click** | Find and click the requested symbol in a grid of apples. | A correct symbol advances the target. Wrong clicks show an error and add one penalty per consecutive wrong-answer streak. Symbol order and positions are randomized; later challenge tiers add color variation. The final score is total apples minus wrong-answer penalties. |
| **Visual_Dot** | Watch moving dots until a direction pattern appears, then choose its direction. | Early answers are rejected; failing to answer within six seconds counts as wrong. Correct answers raise motion-coherence difficulty and wrong answers lower it. Challenge mode has 20 trials; free mode uses a fixed direction sequence and retries missed items up to three times. This game uses its own game-specific difficulty adjustment, not the bundled IRT task list. |
| **WM_Auditory** | Listen to a sequence of spoken items, then click the matching items in order. | Correct clicks advance through the sequence. Wrong clicks keep the current target active; repeated errors can offer replay or, after replay, a skip. Sequence lengths grow from 3 to 9 items, twice at each length, with distinct sampled items. Final score is based on question count and skips rather than the per-click correctness count. |
| **WM_Visual** | Watch a sequence of mole holes, then click the holes in order. | Correct clicks advance the sequence; errors can offer replay or skip. Sequence lengths grow from 3 to 9, twice at each length; hole order and configured distractors are randomized. Like WM_Auditory, final score is based on question count and skips rather than per-click correctness. |

## IRT model: how it works

### Model and parameters

The bundled model identifies itself as `rasch_1pl` and supplies a difficulty (`beta`) for each calibrated item. It uses the Rasch/one-parameter logistic response curve:

```text
P(correct | theta, beta) = 1 / (1 + exp(-(theta - beta)))
```

- `theta` represents the participant's estimated ability for an ability group. The prior is `0`, and estimates are clamped to `[-4, 4]`.
- `beta` represents item difficulty. Larger beta means a lower predicted chance of a correct response at the same theta.
- The bundled target success probability is `0.70`; the export also lists an acceptable band of `[0.60, 0.80]`.
- Items include identifiers, level, ability group, domain, response count, and observed correct rate as well as beta. The runtime selection calculation uses theta and beta; it does not use response count or observed correct rate directly.

### Item selection within a level

Before showing an item, the runtime restricts candidates to the current task, level, and remaining row identifiers. The policy then applies these rules:

1. **Ordinary selection:** prefer an unseen eligible item whose predicted success probability is closest to 70%.
2. **After two consecutive wrong responses:** choose the currently easiest eligible item (the item with the highest predicted success probability) and mark the selection as scaffolded.
3. **After three consecutive correct responses:** prefer an unseen eligible item with the lowest predicted success probability, i.e. the hardest candidate.
4. **Exposure control:** normally exclude items already shown three times and prefer unseen items when possible. If the filtered candidate set would be empty, the policy falls back to the available items rather than stopping.

The scaffold/challenge decisions are still constrained to the current level's eligible items; the policy does not move the player to another level. If no calibrated items match the current level but candidate rows remain, it selects the first remaining row. If adaptive selection is unavailable or cannot be applied, game scripts generally continue their original ordering/scheduling.

### Updating theta

The estimator waits for at least three usable responses. It filters responses to the current task and items present in the model, then uses up to 50 locally stored recent responses per ability group. It performs up to 20 Newton updates to maximize the Rasch response likelihood with a Gaussian-style prior penalty around the baseline theta, clamping after each update to the model's allowed range. If a response was marked scaffolded, the estimator treats its item difficulty as `beta - 0.75`, reflecting the easier scaffold condition.

Response time is recorded, but the theta calculation does not use it. For tasks with repeat attempts, the bridge records the first attempt as the response that updates theta, while retaining attempt count and eventual correctness in the question-level result record.

The export's acceptable probability band is metadata; the current item-selection policy directly minimizes distance from the target probability and does not separately enforce the band.

### Persistence, model loading, and sync

- The model repository loads a validated on-device cached model first, otherwise the bundled `Resources/AdaptiveIRT/carnival_irt_20260730` asset.
- A downloaded model is installed only after SHA-256 verification and validation of schema version 2 and the expected task-key set.
- Participant theta, baseline theta, recent responses, and item exposure counts are saved locally, keyed to the signed-in username or a guest device identity and model version.
- A background service attempts model and server-theta synchronization when authenticated, on a 60-second interval. A server theta is not applied if local pending responses exist unless overwrite is explicitly requested.
- Adaptive question responses are also saved into the current level's backend result data with session/model identifiers, sequence index, item id, first-attempt correctness, attempt count, eventual correctness, scaffold status, and timestamp.

## Coverage and interpretation notes

The bundled model and repository declare 15 adaptive task keys: `MA_Char`, `MA_SX`, `OPC_1_Drop`, `OPC_2_Pick`, `OR_Radical`, `OR_Sub`, `PA_Onset`, `PA_Rhyme`, `PA_Tone`, `Pitch_Dis`, `Pitch_Match`, `Rhythm_Dis`, `Rhythm_Rep`, `SX_Order`, and `Visual_Click`. Adaptive use requires both a matching model task and a game-controller call into the runtime bridge; game-specific mechanics outside that list should not be described as IRT-driven merely because they change difficulty. For example, Visual_Dot adjusts its own motion coherence based on answers and is not a task in the bundled IRT scope.

The controller inventory includes two PA_Tone implementations (`PA_Tone` and `PA_Tone2`); they are described separately because they present different audio sequences. Recording games are included as games but do not score objective correctness, so they do not fit the same item-response interpretation as the calibrated scored tasks.

## Code and model references

- Game controllers:
  - Phonological awareness: [PA_Tone.cs](Assets/Levels/PA_Tone/PA_Tone.cs), [PA_Tone2.cs](Assets/Levels/PA_Tone/PA_Tone2.cs), [PA_Onset.cs](Assets/Levels/PA_Onset/PA_Onset.cs), [PA_Rhyme.cs](Assets/Levels/PA_Rhyme/PA_Rhyme.cs)
  - Morphological awareness, oral processing, and component ordering: [MA_Char.cs](Assets/Levels/MA_Char/MA_Char.cs), [MA_SX.cs](Assets/Levels/MA_SX/MA_SX.cs), [OPC_1_Drop.cs](Assets/Levels/OPC_1_Drop/OPC_1_Drop.cs), [OPC_2_Pick.cs](Assets/Levels/OPC_2_Pick/OPC_2_Pick.cs), [OR_Radical.cs](Assets/Levels/OR_Radical/OR_Radical.cs), [OR_Sub.cs](Assets/Levels/OR_Sub/OR_Sub.cs), [SX_Order.cs](Assets/Levels/SX_Order/SX_Order.cs)
  - Pitch and rhythm: [Pitch_Dis.cs](Assets/Levels/Pitch_Dis/Pitch_Dis.cs), [Pitch_Match.cs](Assets/Levels/Pitch_Match/Pitch_Match.cs), [Rhythm_Dis.cs](Assets/Levels/Rhythm_Dis/Rhythm_Dis.cs), [Rhythm_Rep.cs](Assets/Levels/Rhythm_Rep/Rhythm_Rep.cs)
  - Recording: [Record_RDN.cs](Assets/Levels/Record_RDN/Record_RDN.cs), [Record_WR.cs](Assets/Levels/Record_WR/Record_WR.cs)
  - Visual and working memory: [Visual_Click.cs](Assets/Levels/Visual_Click/Visual_Click.cs), [Visual_Dot.cs](Assets/Levels/Visual_Dot/Visual_Dot.cs), [WM_Auditory.cs](Assets/Levels/WM_Auditory/WM_Auditory.cs), [WM_Visual.cs](Assets/Levels/WM_Visual/WM_Visual.cs)
- Adaptive runtime: [IrtModel.cs](Assets/Scripts/AdaptiveIRT/IrtModel.cs), [ThetaEstimator.cs](Assets/Scripts/AdaptiveIRT/ThetaEstimator.cs), [WithinLevelPolicy.cs](Assets/Scripts/AdaptiveIRT/WithinLevelPolicy.cs), [AdaptiveIrtRuntimeBridge.cs](Assets/Scripts/AdaptiveIRT/AdaptiveIrtRuntimeBridge.cs), [AdaptiveModelRepository.cs](Assets/Scripts/AdaptiveIRT/AdaptiveModelRepository.cs), [AdaptiveStateStore.cs](Assets/Scripts/AdaptiveIRT/AdaptiveStateStore.cs), [AdaptiveSyncService.cs](Assets/Scripts/AdaptiveIRT/AdaptiveSyncService.cs)
- Bundled calibration export: [carnival_irt_20260730.json](Assets/Resources/AdaptiveIRT/carnival_irt_20260730.json)
- Shared level result/session persistence: [LevelBehaviour.cs](Assets/Common/Script/LevelBehaviour.cs)
- Project overview and high-level adaptive summary: [README.md](README.md)
