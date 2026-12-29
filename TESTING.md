# Carnival 2 Test Handbook

For testers verifying the two research-version repos locally:

- **IDIDCarnival2Backend** — Django 5.2 + DRF server (this repo)
- **IDIDCarnival2Unity** — Unity 6000.3.10f1 client (sibling repo)

**Current stage:** fresh fork from the commercial version. The backend runs fully and has an automated suite; the Unity client compiles with zero errors, but the Login scene still carries leftover commercial UI (expected "missing script" warnings — see the Unity repo's `MIGRATION-NOTES.md`). Your job in this pass: prove the core loop works end-to-end — **login → play → data lands in the backend → adaptive state updates** — and file every bug you find. Read "Known limitations" before filing anything.

Do the parts **in order**: A (backend) must be running before B (Unity), and C verifies the data B produced.

---

## 0. Tools you need

| Tool | Notes |
|---|---|
| Git | plus access to both GitHub repos (org `slrlab-tech`) |
| Python 3.11+ | 3.14 is what the suite was verified on |
| Unity Hub + **Unity 6000.3.10f1** | exact version; Hub → Installs → Install Editor → Archive. ~15 GB free disk. No Android/iOS modules needed for editor testing |
| curl | `curl.exe` ships with Windows 10/11 — type `curl.exe`, not `curl` (PowerShell aliases it) |
| Docker Desktop | optional, only for the production-like path A8 |

---

## Part A — Backend (~45 min)

### A1. Set up

```powershell
git clone https://github.com/slrlab-tech/IDIDCarnival2Backend
cd IDIDCarnival2Backend
py -3.11 -m venv .venv        # any 3.11+
.venv\Scripts\activate
pip install -r requirements.txt
copy .env.example .env
```

Quickest database (no Docker/Postgres needed): edit `.env` and set

```
DATABASE_URL=sqlite:///db.sqlite3
```

### A2. Migrate, superuser, adaptive model

```powershell
python manage.py migrate
python manage.py createsuperuser
python manage.py publish_adaptive_model adaptive_models/carnival_irt_20260730.json --activate-if-none
```

Expected: migration applies cleanly; the publish command reports the artifact `carnival_irt_20260730` stored/activated.

### A3. Automated tests

```powershell
python manage.py test backend
```

**Expected: 19 tests, OK.** Any failure is an automatic S2 bug — file it with the full output.

### A4. Run the server

```powershell
python manage.py runserver 8002
```

Leave this window running for everything below.

### A5. Admin sanity check

Open http://127.0.0.1:8002/admin/ and log in with the superuser. You should see: Users, **Participants**, User results, User json datas, Adaptive model artifacts (1 row, Active = yes), Adaptive learner states, Conflict data, Exception data. Nothing about OAuth, subscriptions, or organizations should exist.

### A6. Import the participant roster

Save this as `roster.csv`:

```
username,dob
5000101,20170203
5000102,20180505
```

Admin → Participants → **Import** → file format csv → preview shows both rows → Confirm.

- Verify: Users now contains `5000101` and `5000102`; Participants shows their DOBs.
- The DOB **is** the password. Re-importing the same file resets passwords back to the DOB (by design — verify once that it doesn't error).

### A7. API smoke tests

Run in a second PowerShell window. Replace `ACCESS` / `REFRESH` with values from step 2.

| # | Command | Expected |
|---|---|---|
| 1 | `curl.exe -s http://127.0.0.1:8002/api/v1/health` | `OK` |
| 2 | `curl.exe -s -X POST http://127.0.0.1:8002/api/v1/auth/password-login/ -d "username=5000101" -d "password=20170203"` | JSON with `access`, `refresh`, `user.username = 5000101` |
| 3 | Same as 2 but `-d "password=20000101"` | HTTP 401, `"code":"invalid_credentials"` |
| 4 | `curl.exe -s http://127.0.0.1:8002/api/v1/checkTokenValid/ -H "Authorization: Bearer ACCESS"` | `token_valid: true`, correct username |
| 5 | `curl.exe -s -X POST http://127.0.0.1:8002/api/v1/auth/refresh/ -H "Content-Type: application/json" -d "{\"refresh\":\"REFRESH\"}"` | new `access` + new `refresh`. Re-running with the OLD refresh must now fail 401 (rotation + blacklist) |
| 6 | `curl.exe -s http://127.0.0.1:8002/api/v1/userData -H "Authorization: Bearer ACCESS"` | `{"jsonData": null}` on a fresh participant |
| 7 | `curl.exe -s -X POST http://127.0.0.1:8002/api/v1/userResult -H "Authorization: Bearer ACCESS" -H "Content-Type: application/json" -d "{\"type\":\"Visual_Dot\",\"levelNum\":1,\"completed\":true,\"totalScore\":8,\"maxScore\":10,\"totalTime\":32.5,\"result\":\"[]\"}"` | `status: success`, an `id`, `duplicate: false`; row visible in admin → User results |
| 8 | `curl.exe -s http://127.0.0.1:8002/api/v1/adaptive/models/current -H "Authorization: Bearer ACCESS"` | `modelVersion: carnival_irt_20260730`, a 64-char sha256, a `downloadUrl` that serves the JSON |
| 9 | `curl.exe -s http://127.0.0.1:8002/api/v1/adaptive/state -H "Authorization: Bearer ACCESS"` | `states: []` before any adaptive play |
| 10 | Set `RESEARCH_EXPORT_TOKEN=research-secret` in `.env`, restart the server, then `curl.exe -s http://127.0.0.1:8002/api/v1/research/interventionRecords/5000101 -H "Authorization: Bearer research-secret"` | `records: []` for now. Same call with the participant's ACCESS token instead → HTTP 403 |
| 11 | `curl.exe -s -X POST http://127.0.0.1:8002/api/v1/auth/logout/ -H "Authorization: Bearer ACCESS" -d "refresh=REFRESH"` | `status: success`; that refresh token is dead afterwards |

### A8. Docker path (optional, production-like)

Requires Docker Desktop and the `.env` from A1.

```powershell
docker-compose up -d --build
docker-compose logs -f backend   # watch: waits for db, migrates, publishes adaptive model, starts gunicorn
curl.exe -s http://localhost:8002/api/v1/health
```

This runs real Postgres 15; data persists in the `ididcarnival2_postgres_data` volume.

---

## Part B — Unity client (~half a day incl. first import)

Backend from Part A must be running on port 8002 throughout.

### B1–B3. Set up

1. Install **Unity 6000.3.10f1** via Unity Hub (Installs → Install Editor → Archive).
2. `git clone https://github.com/slrlab-tech/IDIDCarnival2Unity` and open the **repo root** as a project. First import takes 30–60 min.
3. Copy `env.txt.example` (repo root) to `Assets/Resources/env.txt`:
   ```
   BACKEND_URL=http://127.0.0.1:8002
   AUTH_URL=
   ```

### B4. Console expectations

After import: **0 compile errors**. Expected (do NOT file): "missing script" warnings on Login-scene objects (deleted commercial IAP manager), a TMP Essentials import prompt (accept it). Anything else in red — file it.

### B5. Play-mode test matrix

Open `Assets/Levels/Menu_Login/Login.unity` and press Play. A "LOCAL" environment badge on screen is normal.

| ID | Test | Steps | Expected |
|---|---|---|---|
| U1 | Wrong DOB rejected | Login as `5000101` / `20000101` | Red error banner: "Participant ID or date of birth is incorrect." No scene change |
| U2 | Login works | `5000101` / `20170203` | Loading indicator → lands on IslandMenu |
| U3 | Parental gate | On the login screen, open the info/contact panel (the gated button). | Gate shows **4 Chinese financial numerals** (from 零壹貳參肆伍陸柒捌玖). Wrong digits → 「輸入不正確！」 **and a new challenge appears**. Correct digits → panel opens. Close and reopen → different digits every time. Challenges starting with 零 (e.g. 零柒參壹 → type `0731`) must occur sometimes and be accepted |
| U4 | Island menu | After login | 5 islands with progress circles, no console errors; tapping an island opens its stage page |
| U5 | Non-adaptive game | Play 螢火尋蹤 (Visual_Dot) level 1 to the end | Completes, star screen shows, back to menu works |
| U6 | Adaptive game + retry | Play 水果列隊 (Visual_Click) or 字海尋珠 (MA_Char) level 1. **Deliberately answer one question wrong first, then right on retry** | Game completes normally; the retry data is checked in C2 |
| U7 | Avatar | Open Change_Clothes, equip something, leave and return | Choice persists |
| U8 | Logout | Setting scene → logout | Returns to Login; logging back in restores progress. (Ranking / issue-report buttons here are dead — expected) |
| U9 | Offline queue | Stop the backend (Ctrl+C in its window). Play one level to completion. | No crash. `player.json` (path below) now has a queued `LevelData` entry. Restart the backend, return to IslandMenu (or re-login) → queue uploads, `LevelData` empties, the row appears in admin |
| U10 | Adaptive model sync | Stay logged in ~60 s | `AdaptiveIRT/current-model.json` appears under the persistent-data folder (path below) |
| U11 | Account switch | Logout → login `5000102` → logout → login `5000101` | 5000102 gets a fresh profile; 5000101's progress comes back (local backup/restore) |
| U12 | Voice recording | Play 火車試煉 (Record_WR); allow microphone | Recording works; a `.wav` lands under the backend's `media/` tree after upload |

**Paths**

- `player.json` and `AdaptiveIRT/`: `%USERPROFILE%\AppData\LocalLow\SLR Lab\I-DID嘉年華2 (Research)\`
- Unity editor log: `%LOCALAPPDATA%\Unity\Editor\Editor.log`

---

## Part C — Data verification (backend admin, after Part B)

| ID | Check | Expected |
|---|---|---|
| C1 | Admin → User results | One row per completed level; sensible `type`, `levelNum`, `totalScore`/`maxScore`; `attempt` increments when you replay the same game |
| C2 | The U6 row's `adaptive_responses` (detail page) | The retried question appears **once**, with `firstAttemptCorrect: false`, `attemptCount ≥ 2`, `eventualCorrect: true`; `sequenceIndex` runs 0,1,2,… with no gaps |
| C3 | Adaptive learner states | A row for the played ability group, `response_count > 0`; `theta` moves off 0.0 once ≥ 3 responses exist |
| C4 | User json datas | `jsonData` contains the participant's username and updated per-game star strings (e.g. `Visual_Dot_stars`) |
| C5 | Research export | Re-run A7 #10 → `records` now contains the item-level events you produced in U6 |
| C6 | Idempotency | Each `adaptive_session_id` appears on exactly one User results row, even after the U9 offline retry |

---

## Known limitations at this stage — do NOT file these

- "Missing script" warnings in the Login scene and on `Plan`/`Progress`/`welcomePanel` prefabs (commercial IAP UI awaiting deletion in-editor).
- Register / "create account" / "forgot password" buttons on the login screen do nothing or warn (methods removed; buttons await scene cleanup).
- Ranking and issue-report buttons in Setting / bottom bar are dead (scenes removed).
- The per-level 「本週 N」 weekly-stars label never fills in (endpoint removed).
- `AUTH_URL` in env.txt is unused.
- The LOCAL/PREVIEW environment badge shows whenever the backend isn't the production host.

---

## Filing bugs

One bug per report, always with repro steps. Include:

- **ID** — area + number, e.g. `B-03` (backend), `U-07` (Unity), `E-02` (end-to-end)
- **Severity** — S1 crash/data loss · S2 feature broken · S3 wrong behaviour · S4 cosmetic
- **Steps** — numbered, from a clean state
- **Expected / Actual** — one line each
- **Evidence** — screenshot, console output, or log excerpt (paths above), plus the backend terminal output if the bug touches the server
- **Environment** — repo + `git rev-parse --short HEAD`, Unity/Python version, OS

Anything that loses or corrupts participant data, however small it looks, is S1 — flag it immediately.
