using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using AdaptiveIRT;

[System.Serializable]
public class PlayerJson : MonoBehaviour
{
  public static PlayerJson Instance { get; private set; }
  public static string jsonPath => Path.Combine(Application.persistentDataPath, "player.json");

  private List<string> tempLevelMedia;

  private static string levelStr(int n)
  {
    string[] s = new string[n];
    Array.Fill(s, "0");
    return string.Join(",", s);
  }

  private Dictionary<string, string> _dict = new Dictionary<string, string>() { };
  private Dictionary<string, string> defaultDict = new Dictionary<string, string>() {
    // Device Info
    { "SystemInfo.deviceModel", "" },
    { "SystemInfo.operatingSystem", "" },
    { "SystemInfo.deviceUniqueIdentifier", "" },
    { "Application.version", "" },

    { "lastActive", "" },
    { "token", "" },
    { "refreshToken", "" },
    { "username", "" },
    { "email", "" },

    { "gameStage", "0,0,0,0" },
    { "stars", "0" },
    { "GR", "" },
    { "islands", "" },

    // Clothes settings
    { "hair", "hair5" },
    { "eyes", "eye1" },
    { "glasses", "none" },
    { "nose", "nose1" },
    { "mouth", "mouth1" },
    { "costume", "uniform_redTie" },
    { "pants", "IMG_0945" },
    { "suits", "none" },
    { "wearSuits", "false" },

    { "suitUnlocked", "" },
    { "LevelMedia", "" },

    // takenAward
    // { "awardTaken", "" },

    // Level Data is fetched from LevelData.json
    // Unlocked levels (unlocked - 1)

    // Other info
    // { "Login_Days", "" },
    // { "First_Login_Time", "" },
    // { "Last_Login_Time", "" },

    // { "Last_Pause_Time", "" },
    // { "Last_Pause_SQL", "" },
    // { "Last_Pause_Game_Data", "" },

    // { "Audio_To_Be_Uploaded", "" },
  };

  public string this[string key]
  {
    get
    {
      try { return _dict[key]; }
      catch { return null; }
    }
    set
    {
      _dict[key] = value;
      File.WriteAllText(jsonPath, ToJson());
    }
  }

  private Dictionary<string, string> _newDictionary;
  void Awake()
  {
    if (Instance == null)
      Instance = this;
    else if (Instance != this)
    {
      Destroy(this);
      return;
    }

    Init();
    DontDestroyOnLoad(this);
  }

  public void Init()
  {
    // TODO: check if username is the same, if not, clear data and pull from server,
    // if server is not available, create new data
    if (!File.Exists(jsonPath))
    {
      ClearDict();
      File.WriteAllText(jsonPath, ToJson());
      Debug.Log("Created player.json");
      return;
    }
    String jsonString = File.ReadAllText(jsonPath);
    ToDict(jsonString);

    // Hotfix: keep MA_Char progress length in sync with LevelData (add locked levels or trim extras)
    string[] gameLevels = _dict["MA_Char"].Split(",");
    while (gameLevels.Length > int.Parse(LevelManager.Instance.GetLevelData("MA_Char")["levels"].ToString()))
      gameLevels = gameLevels.Take(gameLevels.Length - 1).ToArray();

    int targetLevels = int.Parse(LevelManager.Instance.GetLevelData("MA_Char")["levels"].ToString());
    if (gameLevels.Length > targetLevels)
      gameLevels = gameLevels.Take(targetLevels).ToArray();
    else if (gameLevels.Length < targetLevels)
    {
      int toAdd = targetLevels - gameLevels.Length;
      // If the last level was completed (2), unlock the next one (1) and leave the rest locked (0).
      IEnumerable<string> extras = gameLevels.Length > 0 && gameLevels[^1] == "2"
        ? new[] { "1" }.Concat(Enumerable.Repeat("0", toAdd - 1))
        : Enumerable.Repeat("0", toAdd);
      gameLevels = gameLevels.Concat(extras).ToArray();
    }

    for (int i = 0; i < gameLevels.Length; i++)
    {
      if (gameLevels[i] == "2")
        _dict[$"MA_Char_{i}_Free"] = "1";
    }

    _dict["MA_Char"] = string.Join(",", gameLevels);

    if (_dict.ContainsKey("PA_Tone") && !string.IsNullOrEmpty(_dict["PA_Tone"]))
    {
      string[] paLevels = _dict["PA_Tone"].Split(",");
      if (paLevels.Length > 2) paLevels = paLevels.Take(2).ToArray();
      for (int i = 0; i < paLevels.Length; i++)
      {
        if (paLevels[i] == "2")
          _dict[$"PA_Tone_{i}_Free"] = "1";
      }
      _dict["PA_Tone"] = string.Join(",", paLevels);
    }

    if (_dict.ContainsKey("OR_Radical") && !string.IsNullOrEmpty(_dict["OR_Radical"]))
    {
      string[] orLevels = _dict["OR_Radical"].Split(",");
      for (int i = 0; i < orLevels.Length; i++)
      {
        if (orLevels[i] == "2")
          _dict[$"OR_Radical_{i}_Free"] = "1";
      }
      _dict["OR_Radical"] = string.Join(",", orLevels);
    }

    if (_dict.ContainsKey("OR_Sub") && !string.IsNullOrEmpty(_dict["OR_Sub"]) && _dict["OR_Sub"].Contains(","))
    {
      string[] subLevels = _dict["OR_Sub"].Split(",");
      if (subLevels.All(l => l == "2"))
      {
        _dict["OR_Sub"] = "2";
        _dict["OR_Sub_Free"] = "1";
      }
      else if (subLevels.Any(l => l == "1" || l == "2"))
      {
        _dict["OR_Sub"] = "1";
      }
      else
      {
        _dict["OR_Sub"] = "0";
      }
    }
  }

  public string ToJson()
  {
    // Update device info before converting to json
    _dict["SystemInfo.deviceModel"] = SystemInfo.deviceModel;
    _dict["SystemInfo.operatingSystem"] = SystemInfo.operatingSystem;
    _dict["SystemInfo.deviceUniqueIdentifier"] = SystemInfo.deviceUniqueIdentifier;
    _dict["Application.version"] = Application.version;
    return JToken.FromObject(_dict).ToString();
  }

  public void ToDict(string json)
  {
    foreach (var (key, value) in JsonConvert.DeserializeObject<Dictionary<string, string>>(json))
      _dict[key] = value;
  }

  public void ClearDict()
  {
    _dict = new Dictionary<string, string>(defaultDict);

    string insVidStr = "";
    LevelManager.levelData.SelectMany(stage => stage).ToList().ForEach(game =>
    {
      string scene = game["scene"];
      string levels = game["levels"];
      // freeMode games collapse to a single 0/1/2 state instead of a per-level list
      bool isFreeModeGame = game.TryGetValue("freeMode", out string freeModeFlag)
        && bool.TryParse(freeModeFlag, out bool parsedFreeMode)
        && parsedFreeMode;
      _dict[scene] = isFreeModeGame ? "0" : levelStr(int.Parse(levels));

      insVidStr += "0,";
      // Unlock the first level if not Record_RDN or Record_WR
      // if (scene.ToString() != "Record_RDN" && scene.ToString() != "Record_WR")
      //   _dict[scene] = _dict[scene].Remove(0, 1).Insert(0, "1");

    });
    _dict["Visual_Dot"] = _dict["Visual_Dot"].Remove(0, 1).Insert(0, "1");
    _dict["Pitch_Dis"] = _dict["Pitch_Dis"].Remove(0, 1).Insert(0, "1");
    _dict["Rhythm_Dis"] = _dict["Rhythm_Dis"].Remove(0, 1).Insert(0, "1");
    _dict["Rhythm_Rep"] = _dict["Rhythm_Rep"].Remove(0, 1).Insert(0, "1");
    _dict["PA_Onset"] = _dict["PA_Onset"].Remove(0, 1).Insert(0, "1");
    _dict["MA_Char"] = _dict["MA_Char"].Remove(0, 1).Insert(0, "1");
    insVidStr = insVidStr.TrimEnd(',');
    _dict["insVid"] = insVidStr;
    _dict["lastActive"] = DateTime.Now.ToString();
  }

#if UNITY_EDITOR
  [ContextMenu("Debug/Unlock All Games and Islands")]
  public void DebugUnlockAllGamesAndIslands()
  {
    if (!Application.isPlaying)
    {
      Debug.LogError("Unlock All Games and Islands can only be used in Play mode.", this);
      return;
    }

    foreach (Dictionary<string, string> game in LevelManager.levelData.SelectMany(stage => stage))
    {
      string scene = game["scene"];
      int levelCount = int.Parse(game["levels"]);
      bool isFreeModeGame = game.TryGetValue("freeMode", out string freeModeFlag)
        && bool.TryParse(freeModeFlag, out bool parsedFreeMode)
        && parsedFreeMode;

      if (isFreeModeGame)
      {
        this[scene] = "1";
        this[scene + "_Free"] = "1";
      }
      else
      {
        string[] currentLevels = (this[scene] ?? "").Split(',');
        bool isRecordingGame = scene == "Record_WR" || scene == "Record_RDN";
        string[] unlockedLevels = Enumerable.Range(0, levelCount)
          .Select(i => !isRecordingGame && i < currentLevels.Length && currentLevels[i] == "2" ? "2" : "1")
          .ToArray();
        this[scene] = string.Join(",", unlockedLevels);
        if (scene == "MA_Char" || scene == "PA_Tone" || scene == "OR_Radical")
        {
          for (int i = 0; i < levelCount; i++)
            this[$"{scene}_{i}_Free"] = "1";
        }
      }
    }

    string gameStages = this["gameStage"];
    string[] currentStages = string.IsNullOrEmpty(gameStages)
      ? new[] { "0", "0", "0", "0" }
      : gameStages.Split(',');
    this["gameStage"] = string.Join(",", currentStages.Select(status => status == "2" ? "2" : "1"));

    Debug.Log("Unlocked all games, game modes, levels, and islands.", this);
  }
#endif

  public void UploadLevelData()
  {
    if (!string.IsNullOrEmpty(this["LevelData"]))
    {
      List<JObject> levelData = JsonConvert.DeserializeObject<List<JObject>>(this["LevelData"]) ?? new List<JObject>();
      bool removedIncompleteLevel = false;
      // Ignore level data without result field, which means the level is not played at all
      for (int i = 0; i < levelData.Count; i++)
        if (levelData[i].ContainsKey("result"))
        {
          Debug.Log("Sending backend data...");
          StartCoroutine(SendUserResult(levelData[i]));
        }
        else
        {
          levelData.RemoveAt(i);
          removedIncompleteLevel = true;
          i--; // Adjust index after removal
        }

      if (removedIncompleteLevel)
        this["LevelData"] = JsonConvert.SerializeObject(levelData);
    }

    if (!string.IsNullOrEmpty(this["LevelMedia"]))
    {
      tempLevelMedia = this["LevelMedia"].Split('|').ToList();
      foreach (var media in tempLevelMedia)
      {
        var mediaInfo = media.Split(',');
        if (mediaInfo.Length == 3)
          SendSaveMediaRequest(mediaInfo[0], mediaInfo[1], mediaInfo[2]);
      }
    }

    if (LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName))
      StartCoroutine(WaitAndUpload());
  }
  private IEnumerator WaitAndUpload()
  {
    // Wait until menu complete uploading any local user result data
    yield return new WaitUntil(() =>
    {
      if (!_dict.ContainsKey("LevelData")) return true;
      string data = _dict["LevelData"];
      return string.IsNullOrEmpty(data) || data == "[{}]" || data == "[]";
    });

    yield return UploadPlayerPref();
  }

  public IEnumerator UploadPlayerPref()
  {
    Debug.Log("Uploading player preferences...");
    // Local data is empty, do not upload
    if (string.IsNullOrEmpty(_dict["username"])) yield break;

    _dict["lastActive"] = DateTime.Now.ToString();

    string url = Api.UserData;
    string jsonData = ToJson();

    WWWForm form = new WWWForm();
    form.AddField("jsonData", jsonData);

    UnityWebRequest www = UnityWebRequest.Post(url, form);
    Utils.ApplyAuthHeader(www);

    yield return www.SendWebRequest();

    if (www.result == UnityWebRequest.Result.Success)
      UnityEngine.Debug.Log("Player preferences uploaded successfully");
    else
      UnityEngine.Debug.LogError("Failed to upload player preferences: " + www.error);
  }


  private IEnumerator SendUserResult(JObject data)
  {
    string resultData = JsonConvert.SerializeObject(data);
    string url = Api.UserResult;

    using (UnityWebRequest www = new UnityWebRequest(url, "POST"))
    {
      byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(resultData));
      www.uploadHandler = new UploadHandlerRaw(bodyRaw);
      www.downloadHandler = new DownloadHandlerBuffer();
      www.SetRequestHeader("Content-Type", "application/json");

      Utils.ApplyAuthHeader(www);

      yield return www.SendWebRequest();

      if (www.result == UnityWebRequest.Result.Success)
      {
        try
        {
          JObject response = JObject.Parse(www.downloadHandler.text);
          JArray states = response["adaptiveStates"] as JArray;
          if (states != null)
          {
            foreach (JObject state in states.OfType<JObject>())
            {
              AdaptiveStateStore.ApplyServerTheta(
                state.Value<string>("modelVersion"),
                state.Value<string>("abilityGroup"),
                state.Value<float>("theta"),
                true);
            }
          }
        }
        catch (Exception error)
        {
          Debug.LogWarning("[AdaptiveIRT] UserResult saved but theta response could not be applied: " + error.Message);
        }
        List<JObject> levelData = JsonConvert.DeserializeObject<List<JObject>>(this["LevelData"]) ?? new List<JObject>();
        int uploadedIndex = levelData.FindIndex(level => JToken.DeepEquals(level, data));
        if (uploadedIndex >= 0)
        {
          levelData.RemoveAt(uploadedIndex);
          this["LevelData"] = JsonConvert.SerializeObject(levelData);
        }
        else
        {
          Debug.LogWarning("Uploaded level result was no longer present in local LevelData.");
        }
        this["lastActive"] = DateTime.Now.ToString();
        Debug.Log("Backend data success.");
      }
      else if (www.responseCode == 401 && LevelManager.Instance.gameName == "")
      {
        Debug.LogWarning("Backend data Fail.");
        LevelManager.Instance.GoToScene("Login");
      }
    }
  }

  public IEnumerator SendSaveMediaRequest(string fileName, string filePath, string gameName)
  {
    var levelManager = LevelManager.Instance;
    int level = levelManager != null ? levelManager.level : 0;
    string url = Api.SaveMedia + $"/{gameName}/L{level}";
    WWWForm form = new WWWForm();

    // Read the audio file bytes and add as binary data
    byte[] audioBytes = File.ReadAllBytes(filePath);
    form.AddBinaryData("media", audioBytes, fileName, "audio/wav");

    using (UnityWebRequest www = UnityWebRequest.Post(url, form))
    {
      Utils.ApplyAuthHeader(www);
      yield return www.SendWebRequest();

      if (www.result == UnityWebRequest.Result.Success)
      {
        Debug.Log("Save media successful: " + www.downloadHandler.text);
        // Delete the local audio file after successful upload
        if (File.Exists(filePath))
        {
          File.Delete(filePath);
          Debug.Log("Local audio file deleted: " + filePath);
        }

        if (tempLevelMedia == null)
          tempLevelMedia = string.IsNullOrEmpty(this["LevelMedia"]) ? new List<string>() : this["LevelMedia"].Split('|').ToList();

        tempLevelMedia.Remove(fileName + "," + filePath + ',' + gameName);
        this["LevelMedia"] = string.Join("|", tempLevelMedia);
      }
      else
      {
        bool inGame = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName);

        // Only force logout user when not in game
        if (www.responseCode == 401 && inGame)
        {
          string mediaInfo = fileName + "," + filePath + ',' + gameName;
          if (string.IsNullOrEmpty(this["LevelMedia"]))
            this["LevelMedia"] = mediaInfo;
          else
            this["LevelMedia"] += "|" + mediaInfo;
        }
        else
        {
          Debug.Log("Unauthorized access, returning to login scene");
          if (LevelManager.Instance != null)
            LevelManager.Instance.GoToScene("Login");
        }
      }
    }
  }
}
