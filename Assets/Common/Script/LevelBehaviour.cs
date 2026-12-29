using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Networking;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.IO;
using System.Linq;
public class LevelBehaviour : MonoBehaviour
{
  public float levelStartTime;
  private bool isStartCalled = false;
  private bool backendDataInitialized = false;
  private const int FreeModeQuestionLimit = 20;
  private int freeModeQuestionCount = 0;
  private bool freeModeMilestoneShown = false;
  private static PlayerJson guest => PlayerJson.Instance;

  private string resolvedGameName;

  // Task identity for the current level, owned by LevelManager. Levels should read
  // this instead of re-declaring their own name constant.
  // Resolved once and cached: LevelManager clears gameName when leaving a level, and
  // adaptive item ids must stay stable for the whole lifetime of the scene.
  protected string GameName
  {
    get
    {
      if (string.IsNullOrEmpty(resolvedGameName))
      {
        resolvedGameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName)
          ? LevelManager.Instance.gameName
          // Fallback for playing a level scene directly, e.g. "PA_Tone(HigherLevel)" -> "PA_Tone"
          : SceneManager.GetActiveScene().name.Split('(')[0].Trim();
      }
      return resolvedGameName;
    }
  }

  protected virtual void Start()
  {
    isStartCalled = true;
    // LevelManager should always exist in level scenes
    // If not, return to main menu
    if (LevelManager.Instance == null)
    {
      Debug.LogWarning("LevelManager not found in scene, returning to main menu");
      SceneManager.LoadScene("IslandMenu");
      return;
    }

    // Seed random based on how many times the player has played the level to ensure different random each time
    string gameName = LevelManager.Instance.gameName;
    if (string.IsNullOrEmpty(gameName)) return; // Not in game

    int level = LevelManager.Instance.level;

    if (string.IsNullOrEmpty(guest[gameName + "_seed"])) guest[gameName + "_seed"] = "0";
    List<string> seedStr = guest[gameName + "_seed"].Split(',').ToList();

    while (seedStr.Count <= level) seedStr.Add("0");

    // Add level to seed to ensure different randomization across levels
    UnityEngine.Random.InitState(int.Parse(seedStr[level] + level * 10000));
    seedStr[level] = (int.Parse(seedStr[level]) + 1).ToString();

    guest[gameName + "_seed"] = string.Join(",", seedStr);
  }

  public void RecordStartTime()
  {
    // This start time only records when the level can be played,
    // the actual time used in game is stored in ans
    levelStartTime = Time.time;
    Debug.Log("LevelBehaviour: Recorded Start Time, you can use this or assign your own start time in child class");
    if (!isStartCalled) Debug.LogWarning("LevelBehaviour Start() is not called, if child class overrides Start(), make sure to call base.Start().");

    if (LevelManager.Instance == null) return;
    if (guest["WrongAttemptData"] == null)
      guest["WrongAttemptData"] = "{}";

    InitBackendData();

    StartGame();
  }
  // To be overridden by child classes to implement start game logic
  protected virtual void StartGame()
  {
    Debug.LogWarning("StartGame() not implemented in child class of LevelBehaviour");
  }

  protected string LoadJson(string path)
  {
    TextAsset jsonTextFile = Resources.Load<TextAsset>(path);
    if (jsonTextFile == null)
    {
      Debug.LogWarning("Failed to load JSON file: " + path);
      return null;
    }

    return jsonTextFile.text;
  }

  public void SendBackendData()
  {
    SendBackendData(true);
  }

  public void SendBackendData(bool unlockNextLevel)
  {
    guest.UploadLevelData();

    if (unlockNextLevel)
      UnlockNextLevel();
  }

  public void ExitLevelToStage(string exitReason = "quit")
  {
    SetBackendData(new JObject
    {
      { "completed", false },
      { "exitReason", exitReason },
      { "totalTime", levelStartTime > 0f ? Time.time - levelStartTime : 0f }
    });

    EnsureCurrentLevelDataHasResult();
    SendBackendData(false);

    if (LevelManager.Instance != null)
      LevelManager.Instance.GoToScene("Stage");
  }

  public void AddBackendResult(JObject data, bool countsAsFreeModeQuestion = true)
  {
    EnsureBackendDataInitialized();
    var levelData = GetBackendLevelData();
    if (levelData.Count == 0)
    {
      Debug.LogError("Cannot add a backend result because current level data is unavailable.");
      return;
    }

    if (!levelData[levelData.Count - 1].ContainsKey("result"))
      levelData[levelData.Count - 1]["result"] = new JArray();
    ((JArray)levelData[levelData.Count - 1]["result"]).Add(JObject.FromObject(data));

    SaveBackendLevelData(levelData);
    if (countsAsFreeModeQuestion)
      RecordFreeModeQuestion();
  }

  protected void RecordFreeModeQuestion()
  {
    if (freeModeMilestoneShown
      || LevelManager.Instance == null
      || !LevelManager.Instance.isFreeMode)
      return;

    freeModeQuestionCount++;
    if (freeModeQuestionCount >= FreeModeQuestionLimit)
    {
      freeModeMilestoneShown = true;
      Invoke(nameof(ShowFreeModeCompletion), 0f);
    }
  }

  private void ShowFreeModeCompletion()
  {
    Panel panel = FindFirstObjectByType<Panel>();
    if (panel == null)
    {
      Debug.LogError("Cannot show the free-mode completion prompt because the Panel prefab is missing from the scene.");
      return;
    }

    panel.ResetPanel();
    panel.SetText("新的游戲已解鎖，要玩嗎？");
    panel.SetGreenBtn("是", () =>
    {
      panel.ClosePanel();
      UnlockNextGameAfterFreeMilestone();
      LevelManager.Instance.GoToScene("Stage");
    });
    panel.SetRedBtn("否", () =>
    {
      panel.ClosePanel();
    });
    panel.DisableBG();
    panel.OpenPanel();
  }

  private void UnlockNextGameAfterFreeMilestone()
  {
    string gameName = LevelManager.Instance.gameName;
    int stage = LevelManager.Instance.stage;

    string nextGameName = GetNextGameName(gameName);
    if (nextGameName != "fin")
    {
      string[] nextGameLevels = (guest[nextGameName] ?? "0").Split(',');
      nextGameLevels[0] = nextGameLevels[0] == "0" ? "1" : nextGameLevels[0];
      guest[nextGameName] = string.Join(",", nextGameLevels);
    }

    if (IsStageCompleted(stage))
      UnlockRecordingGames(stage);

    guest.UploadLevelData();
  }

  public void InitAdaptiveSession(
    string sessionId,
    string modelVersion)
  {
    EnsureBackendDataInitialized();
    var levelData = GetBackendLevelData();
    JObject current = levelData[levelData.Count - 1];
    current["adaptive"] = new JObject
    {
      ["schemaVersion"] = 1,
      ["sessionId"] = sessionId,
      ["modelVersion"] = modelVersion,
      ["responses"] = new JArray()
    };
    SaveBackendLevelData(levelData);
  }

  public void SaveAdaptiveQuestionResponse(int sequenceIndex, JObject response)
  {
    EnsureBackendDataInitialized();
    var levelData = GetBackendLevelData();
    JObject current = levelData[levelData.Count - 1];
    JObject adaptive = current["adaptive"] as JObject;
    JArray responses = adaptive?["responses"] as JArray;
    if (responses == null || sequenceIndex < 0)
    {
      return;
    }
    if (sequenceIndex < responses.Count)
    {
      responses[sequenceIndex] = response;
    }
    else if (sequenceIndex == responses.Count)
    {
      responses.Add(response);
    }
    else
    {
      Debug.LogWarning("[AdaptiveIRT] Refusing a non-contiguous adaptive response sequence.");
      return;
    }
    SaveBackendLevelData(levelData);
  }

  public void AddWrongAttempt(string[][] wrongAttemptList)
  {
    if (wrongAttemptList == null || wrongAttemptList.Length == 0) return;
    string key = $"{LevelManager.Instance.gameName}|{LevelManager.Instance.level + 1}";
    var wrongAttemptDict = JsonConvert.DeserializeObject<Dictionary<string, JArray>>(guest["WrongAttemptData"]);
    wrongAttemptDict[key] = new JArray(wrongAttemptList.Select(a => new JArray(a ?? Array.Empty<string>())));
    guest["WrongAttemptData"] = JsonConvert.SerializeObject(wrongAttemptDict);
    UnityEngine.Debug.Log($"WrongAttemptData content: {guest["WrongAttemptData"]}");
  }

  public void AddWrongAttempt(JArray wrongAttemptList)
  {
    if (wrongAttemptList == null || wrongAttemptList.Count == 0) return;
    string key = $"{LevelManager.Instance.gameName}|{LevelManager.Instance.level + 1}";
    var wrongAttemptDict = JsonConvert.DeserializeObject<Dictionary<string, JArray>>(guest["WrongAttemptData"]);
    wrongAttemptDict[key] = new JArray(wrongAttemptList);
    guest["WrongAttemptData"] = JsonConvert.SerializeObject(wrongAttemptDict);
    UnityEngine.Debug.Log($"WrongAttemptData content: {guest["WrongAttemptData"]}");
  }

  public void RemoveWrongAttempt()
  {
    string key = $"{LevelManager.Instance.gameName}|{-LevelManager.Instance.level}";
    var wrongAttemptDict = JsonConvert.DeserializeObject<Dictionary<string, JArray>>(guest["WrongAttemptData"]);
    if (wrongAttemptDict.ContainsKey(key))
    {
      wrongAttemptDict.Remove(key);
      guest["WrongAttemptData"] = JsonConvert.SerializeObject(wrongAttemptDict);
      UnityEngine.Debug.Log($"Removed wrong attempt for key: {key}. WrongAttemptData content: {guest["WrongAttemptData"]}");
    }
  }

  public void InitBackendData()
  {
    EnsureBackendDataInitialized();
  }

  public void SetBackendData(JObject data)
  {
    EnsureBackendDataInitialized();
    var levelData = GetBackendLevelData();

    foreach (var kvp in data)
      levelData[levelData.Count - 1][kvp.Key] = kvp.Value;
    SaveBackendLevelData(levelData);
  }

  private void EnsureCurrentLevelDataHasResult()
  {
    EnsureBackendDataInitialized();
    var levelData = GetBackendLevelData();
    if (!levelData[levelData.Count - 1].ContainsKey("result"))
      levelData[levelData.Count - 1]["result"] = new JArray();

    SaveBackendLevelData(levelData);
  }

  private void EnsureBackendDataInitialized()
  {
    if (LevelManager.Instance == null)
    {
      Debug.LogError("Cannot initialize backend level data because LevelManager is missing.");
      return;
    }

    var levelData = GetBackendLevelData();
    int levelNum = LevelManager.Instance.level < 0 ? LevelManager.Instance.level : LevelManager.Instance.level + 1;
    if (backendDataInitialized
      && levelData.Count > 0
      && levelData[levelData.Count - 1].Value<string>("type") == LevelManager.Instance.gameName
      && levelData[levelData.Count - 1].Value<int?>("levelNum") == levelNum)
      return;

    levelData.Add(new JObject
    {
      ["type"] = LevelManager.Instance.gameName,
      ["levelNum"] = levelNum
    });

    SaveBackendLevelData(levelData);
    backendDataInitialized = true;
  }

  private List<JObject> GetBackendLevelData()
  {
    if (string.IsNullOrEmpty(guest["LevelData"])) guest["LevelData"] = "[]";
    return JsonConvert.DeserializeObject<List<JObject>>(guest["LevelData"]) ?? new List<JObject>();
  }

  private void SaveBackendLevelData(List<JObject> levelData)
  {
    guest["LevelData"] = JsonConvert.SerializeObject(levelData);
  }

  protected void SaveMedia(List<AudioClip> recordings, string fileName, string filePath)
  {
    AudioClip recording;
    // Combine recordings if there are multiple attempts
    if (recordings.Count > 1)
    {
      int totalSamples = recordings.Sum(c => c.samples);
      AudioClip combinedClip = AudioClip.Create("CombinedRecording", totalSamples, recordings[0].channels, recordings[0].frequency, false);
      float[] combinedData = new float[totalSamples * recordings[0].channels];
      int offset = 0;
      foreach (var clip in recordings)
      {
        float[] clipData = new float[clip.samples * clip.channels];
        clip.GetData(clipData, 0);
        System.Array.Copy(clipData, 0, combinedData, offset, clipData.Length);
        offset += clipData.Length;
      }
      combinedClip.SetData(combinedData, 0);
      recording = combinedClip;

      recordings.Clear();
    }
    else recording = recordings[0];

    SavWav.Save(fileName, recording);
  }

  protected void SendSaveMediaRequest(string fileName, string filePath, string gameName)
  {
    StartCoroutine(guest.SendSaveMediaRequest(fileName, filePath, gameName));
  }

  private void UnlockNextLevel()
  {
    string gameName = LevelManager.Instance.gameName;
    int stage = LevelManager.Instance.stage;
    int currentLevel = LevelManager.Instance.level;
    var currLevelData = LevelManager.Instance.GetLevelData();
    bool isFreeModeGame = currLevelData != null
      && currLevelData.TryGetValue("freeMode", out string freeModeFlag)
      && bool.TryParse(freeModeFlag, out bool parsedFreeMode)
      && parsedFreeMode;

    bool isFirstTimePlaying;
    if (isFreeModeGame)
    {
      if (LevelManager.Instance.isFreeMode)
        return;

      // freeMode games use a single 0/1/2 state instead of a per-level list, plus a
      // lazily-grown attempts counter. Passing unlocks Free mode; accepting the
      // twentieth-question prompt unlocks the next game.
      isFirstTimePlaying = guest[gameName] == "1";

      string attemptsKey = gameName + "_Attempts";
      if (string.IsNullOrEmpty(guest[attemptsKey])) guest[attemptsKey] = "0";
      int attempts = int.Parse(guest[attemptsKey]) + 1;
      guest[attemptsKey] = attempts.ToString();

      var levelData = GetBackendLevelData();
      JObject current = levelData[levelData.Count - 1];
      float totalScore = current["totalScore"]?.Value<float>() ?? 0f;
      float maxScore = current["maxScore"]?.Value<float>() ?? 0f;
      float accuracy = maxScore > 0f ? totalScore / maxScore : 0f;
      bool passed = gameName == "WM_Visual" ? attempts >= 3 : (accuracy >= 0.9f || attempts >= 3);

      if (!passed)
      {
        guest[gameName] = "1";
        return;
      }

      guest[gameName] = "2";
      guest[gameName + "_Free"] = "1";

      UnlockGameReward(currLevelData, isFirstTimePlaying);
      guest.UploadLevelData();
      return;
    }
    else
    {
      string[] gameLevels = guest[gameName].Split(",");
      isFirstTimePlaying = gameLevels[currentLevel] == "1";

      if (gameName == "MA_Char" || gameName == "OR_Radical")
      {
        string attemptsKey = $"{gameName}_{currentLevel}_Attempts";
        if (string.IsNullOrEmpty(guest[attemptsKey])) guest[attemptsKey] = "0";
        int attempts = int.Parse(guest[attemptsKey]) + 1;
        guest[attemptsKey] = attempts.ToString();

        var levelData = GetBackendLevelData();
        JObject current = levelData.Count > 0 ? levelData[levelData.Count - 1] : null;
        float totalScore = current?["totalScore"]?.Value<float>() ?? 0f;
        float maxScore = current?["maxScore"]?.Value<float>() ?? 0f;
        float accuracy = maxScore > 0f ? totalScore / maxScore : 0f;
        bool passed = accuracy >= 0.9f || attempts >= 3;

        if (!passed)
        {
          guest.UploadLevelData();
          return;
        }

        guest[$"{gameName}_{currentLevel}_Free"] = "1";
      }

      if (gameName == "PA_Tone")
      {
        var levelData = GetBackendLevelData();
        JObject current = levelData.Count > 0 ? levelData[levelData.Count - 1] : null;
        float totalScore = current?["totalScore"]?.Value<float>() ?? 0f;
        float maxScore = current?["maxScore"]?.Value<float>() ?? 0f;
        float accuracy = maxScore > 0f ? totalScore / maxScore : 0f;
        bool passed = accuracy >= 0.9f;

        if (!passed)
        {
          guest.UploadLevelData();
          return;
        }

        guest[$"{gameName}_{currentLevel}_Free"] = "1";
      }

      gameLevels[currentLevel] = "2"; // Mark current level as completed
      guest[gameName] = string.Join(",", gameLevels);

      if (gameName == "Record_WR" || gameName == "Record_RDN")
      {
        if (guest["Record_WR"].Split(",")[stage - 1] == "2" && guest["Record_RDN"].Split(",")[stage - 1] == "2")
        {
          // Whole stage completed
          guest["gameStage"] = string.Join(",", guest["gameStage"].Split(',').Select((s, i) => i == stage - 1 ? "2" : s == "-1" ? "0" : s));
          if (isFirstTimePlaying) LevelManager.Instance.completedStage = stage;
        }
        return;
      }

      while (gameLevels.Length < int.Parse(currLevelData["levels"].ToString()))
        gameLevels = gameLevels.Concat(new[] { "0" }).ToArray();

      if (currentLevel + 1 < gameLevels.Length) // Unlock next level in the same stage
      {
        gameLevels[currentLevel + 1] = gameLevels[currentLevel + 1] == "0" ? "1" : gameLevels[currentLevel + 1];
        guest[gameName] = string.Join(",", gameLevels);
        return;
      }
    }

    // A game is complete after its last regular level or a passed Challenge session.
    UnlockGameReward(currLevelData, isFirstTimePlaying);
    // Check if all levels in the stage are completed to unlock next stage
    string nextGameName = GetNextGameName(gameName);
    if (nextGameName != "fin")
    {
      string[] nextGameLevels = guest[nextGameName].Split(",");
      // Only unlock if locked; do not regress unlocked (1) or completed (2) progress.
      nextGameLevels[0] = nextGameLevels[0] == "0" ? "1" : nextGameLevels[0];
      guest[nextGameName] = string.Join(",", nextGameLevels);
    }

    if (IsStageCompleted(stage))
      UnlockRecordingGames(stage);
  }

  private bool IsStageCompleted(int stage)
  {
    foreach (var game in LevelManager.levelData[stage - 1])
    {
      string scene = game["scene"];
      if (guest[scene].Split(',').Any(level => level != "2"))
        return false;

    }

    return true;
  }

  private void UnlockRecordingGames(int stage)
  {
    guest["Record_WR"] = string.Join(",", guest["Record_WR"].Split(',').Select((level, index) =>
      index == stage - 1 && level == "0" ? "1" : level));
    guest["Record_RDN"] = string.Join(",", guest["Record_RDN"].Split(',').Select((level, index) =>
      index == stage - 1 && level == "0" ? "1" : level));
  }

  private void UnlockGameReward(Dictionary<string, string> gameData, bool isFirstTimePlaying)
  {
    string clothes = gameData["clothes"];
    string userClothes = guest["suitUnlocked"];
    if (string.IsNullOrEmpty(userClothes))
      guest["suitUnlocked"] = clothes;
    else if (!userClothes.Contains(clothes))
    {
      var clothesList = userClothes.Split(',').ToList();
      int insertIndex = clothesList.IndexOf(guest["suits"]) + 1;
      clothesList.Insert(insertIndex, clothes);
      guest["suitUnlocked"] = string.Join(",", clothesList);
    }

    if (isFirstTimePlaying)
      LevelManager.Instance.completedGame = gameData["name"];
  }

  private string GetNextGameName(string gameName)
  {
    return gameName switch
    {
      "Visual_Dot" => "Visual_Click",
      "Visual_Click" => "WM_Visual",
      "Pitch_Dis" => "Rhythm_Dis",
      "Rhythm_Dis" => "Pitch_Match",
      "Pitch_Match" => "Rhythm_Rep",
      "Rhythm_Rep" => "WM_Auditory",
      "PA_Onset" => "OR_Radical",
      "OR_Radical" => "PA_Rhyme",
      "PA_Rhyme" => "OR_Sub",
      "OR_Sub" => "PA_Tone",
      "MA_Char" => "OPC_1_Drop",
      "OPC_1_Drop" => "MA_SX",
      "MA_SX" => "OPC_2_Pick",
      "OPC_2_Pick" => "SX_Order",
      _ => "fin"
    };
  }

  protected string[][] LoadMultiLevelQuestions(string gameName, int startLevel, int endLevel, int attempt)
  {
    string ab_ = attempt % 2 == 0 ? "b" : "a";
    List<string[]> allQuestions = new List<string[]>();
    for (int l = startLevel; l <= endLevel; l++)
    {
      string[][] levelQuestions = Utils.LoadQuestions($"{gameName}/L{l}{ab_}");
      if (levelQuestions != null)
      {
        foreach (var q in levelQuestions)
        {
          allQuestions.Add(new string[] { q[0], q[1], q[2], q[3], l.ToString() });
        }
      }
    }
    return allQuestions.ToArray();
  }

  protected void SelectNextAdaptiveQuestion(
    AdaptiveIRT.AdaptiveIrtRuntimeBridge adaptiveIrt,
    string[][] qaList,
    int qNum,
    int startLevel,
    int endLevel,
    Func<string[], string> buildItemId,
    string gameName,
    string logOwner,
    float targetProbability = 0.75f)
  {
    if (adaptiveIrt == null || qaList == null || qNum < 0 || qNum >= qaList.Length) return;

    float bestDistance = float.MaxValue;
    int selectedLevel = startLevel;
    string selectedItemId = null;

    for (int l = startLevel; l <= endLevel; l++)
    {
      List<string[]> remainingForLevel = new List<string[]>();
      for (int i = qNum; i < qaList.Length; i++)
      {
        if (int.TryParse(qaList[i][4], out int rowLvl) && rowLvl == l)
          remainingForLevel.Add(qaList[i]);
      }
      if (remainingForLevel.Count == 0) continue;

      string[][] rowsArr = remainingForLevel.ToArray();
      AdaptiveIRT.AdaptiveItemDecision decision = adaptiveIrt.ApplyToRows(
        gameName,
        l,
        0,
        rowsArr.Length,
        rowsArr,
        buildItemId,
        logOwner);

      if (decision != null && !string.IsNullOrEmpty(decision.itemId))
      {
        float distance = Mathf.Abs(decision.predictedSuccess - targetProbability);
        if (distance < bestDistance)
        {
          bestDistance = distance;
          selectedLevel = l;
          selectedItemId = decision.itemId;
        }
      }
    }

    if (!string.IsNullOrEmpty(selectedItemId))
    {
      for (int i = qNum; i < qaList.Length; i++)
      {
        if (buildItemId(qaList[i]) == selectedItemId)
        {
          string[] tmp = qaList[qNum];
          qaList[qNum] = qaList[i];
          qaList[i] = tmp;
          break;
        }
      }

      List<string[]> remainingSelectedLevel = new List<string[]>();
      for (int i = qNum; i < qaList.Length; i++)
      {
        if (int.TryParse(qaList[i][4], out int rowLvl) && rowLvl == selectedLevel)
          remainingSelectedLevel.Add(qaList[i]);
      }
      if (remainingSelectedLevel.Count > 0)
      {
        adaptiveIrt.ApplyToRows(
          gameName,
          selectedLevel,
          0,
          remainingSelectedLevel.Count,
          remainingSelectedLevel.ToArray(),
          buildItemId,
          logOwner);
      }
    }
  }
}