# One-time cleanup to finish in the Unity editor

The code-level surgery from TB-Carnival is done, but Unity scenes are binary-ish
YAML best edited in the editor. Expect harmless "missing script" warnings until
these are done:

## Login scene (`Assets/Levels/Menu_Login/Login.unity`)

- `IAPManager.cs` was deleted: the scene and `Plan.prefab` / `Progress.prefab` /
  `welcomePanel.prefab` still reference it → remove the missing-script
  components and delete the subscription/plan/price UI (Plan.prefab,
  Progress.prefab, welcomePanel.prefab, Price.png, ticket.png etc. are now
  unused and can be deleted once nothing references them).
- `login.cs` no longer has `registerPanel` / `androidReg` fields or the
  `OnRegisterBtnClicked` / `OpenEULA` / `OpenPrivacyPolicy` /
  `OpenForgetPassword` / `OpenCreateAccount` methods: delete the
  register/"create account"/"forgot password" buttons (research participants
  are provisioned by researchers).
- Relabel the username field to 參加者編號 (participant ID) and the password
  field to 出生日期 (date of birth, YYYYMMDD).
- The parental gate + contact-us/PICS-PPS panels already exist here and keep
  working (`parentalGate.cs` kept its field and method names).

## Setting scene + Bottom_Btns prefab

- Buttons wired to `GoToScene("Ranking")` / `GoToScene("IssueReport")` now
  point at deleted scenes: remove those buttons (Setting.unity,
  `Assets/Common/Prefab/Bottom_Btns.prefab`).
- Any button wired to `LevelManager.OpenForgetPassword` (removed) should be
  deleted.

## Stage scene

- The per-level "本週 N" weekly-best-stars label no longer updates (endpoint
  removed); delete that label child from the level-button prefab if you don't
  want an empty slot.

## Project-wide

- Bundle ids are now `com.slrlab.ididcarnival2` (Android/iOS), product name
  "I-DID嘉年華2 (Research)", company "SLR Lab" — adjust in Player Settings if
  the study needs different ones, and set `bundleVersion` before the first
  build.
- `com.unity.purchasing` was removed from `Packages/manifest.json`; on first
  open Unity will re-resolve packages (delete `Library/` if stale references
  complain).
- The gitignored `Assets/Resources/env.txt` must be created from
  `env.txt.example` on every dev machine/build agent.
