# IDID Carnival 2 — Unity Frontend (Research)

Unity 6000.3.10f1 client for the research version of Carnival: 20 minigames in
5 stages with hybrid IRT adaptive difficulty on 15 of them. Forked from
TB-Carnival's `Frontend/` at `main` with the CentralAuth OAuth login, Unity
IAP/subscriptions, ranking, and issue-report surfaces removed, and the
parental-gate behaviour aligned with the intervention_game research version.

The Django backend lives in the sibling repo **IDIDCarnival2Backend**.

## Setup

1. Open the project root in Unity 6000.3.10f1 (URP).
2. Copy `env.txt.example` to `Assets/Resources/env.txt` and point
   `BACKEND_URL` at your backend (default local: `http://127.0.0.1:8002`).
3. See `MIGRATION-NOTES.md` for the one-time scene cleanup to finish in the
   editor (the Login scene still shows the commercial subscription UI).

## Identity

Participants sign in with a researcher-provisioned participant ID + date of
birth (`login.cs` → `POST /api/v1/auth/password-login/`, SimpleJWT
Bearer tokens with an 18-hour background refresh in `LevelManager`). There is
no self-registration and no password reset in-app.

## Parental gate

Two components, both using the intervention_game challenge (4 independent
random digits 0–9 shown as traditional Chinese financial numerals 零壹貳參肆伍陸柒捌玖,
transcribed to Arabic digits; re-challenged on every open; never persisted):

- `Assets/Levels/Menu_Login/parentalGate.cs` — gates the study-info /
  contact-us panels in the Login scene.
- `Assets/Common/Prefab/ParentalLock.prefab` + `Assets/Common/Script/ParentalLock.cs`
  — reusable lock for outbound links anywhere (`SetLink` + `OpenLink`, or the
  `onPassed` UnityEvent).

## Architecture notes

- `Assets/Api.cs` — the whole endpoint table (reads `Resources/env.txt`).
- `Assets/Common/Script/LevelManager.cs` — persistent session manager.
- `Assets/Common/Script/PlayerJson.cs` — `player.json` persistence + offline
  upload queue (`userData`/`userResult`/`saveMedia`).
- `Assets/Common/Script/LevelBehaviour.cs` — base class for all game scenes,
  including the adaptive session hooks.
- `Assets/Scripts/AdaptiveIRT/` — client-side IRT engine (model repository
  with SHA-256-verified downloads, theta estimator, within-level selection
  policy, 60 s sync service).

## Removed relative to TB-Carnival (commercial)

CentralAuth OAuth/PKCE + deep links, `IAPManager`/Unity Purchasing, the
Ranking and IssueReport scenes and endpoints, weekly-best-stars display, the
website profile/recommendation bridge.

## IRT Model Usage Explanation 

The project uses an **IRT-based adaptive item-selection model** rather than changing the game rules dynamically.

**How it works:**

1. Each task has calibrated items with a difficulty value, `beta`.
2. Each player has an ability estimate, `theta`, initially `0`.
3. The model predicts success using the Rasch/1PL formula:

   $$P(\text{correct})=\frac{1}{1+e^{-(\theta-\beta)}}$$

4. Before each question, `WithinLevelPolicy` selects an eligible item:
   - Normally, it chooses the item closest to the target success probability of **70%**.
   - After **2 consecutive wrong answers**, it selects an easier item and marks it as scaffolded.
   - After **3 consecutive correct answers**, it selects a harder challenge.
   - It prefers unseen items and normally caps exposure at **3 times**.
5. After an answer, `ThetaEstimator` recalculates `theta` using the player’s response history. It waits for at least **3 responses**, then applies a maximum-likelihood estimate bounded between `-4` and `4`.
6. The state is saved locally per user and ability group, including recent responses and item exposure. The server can periodically provide a newer model or override the player’s ability estimate.

The runtime does not invent new questions. Each game builds a fixed candidate schedule, and the adaptive bridge reorders the remaining rows. If no valid model or task is available, it falls back to the original deterministic order.

For example, in `Visual_Dot.cs:44-78`, the session creates a 20-question direction schedule, asks the adaptive system to reorder it, records each answer, and updates the ability estimate. However, the current bundled manifest appears not to contain calibrated `Visual_Dot` items, so that task currently falls back to its round-robin schedule. The core implementation is in `WithinLevelPolicy.cs:20-82`, `ThetaEstimator.cs:35-78`, and `AdaptiveIrtRuntimeBridge.cs:347-445`.
