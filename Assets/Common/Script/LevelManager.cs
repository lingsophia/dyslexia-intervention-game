using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine.Networking;
using System;
// This is to store data that persists between scenes, but not persists between sessions
public class LevelManager : MonoBehaviour
{
  public static LevelManager Instance;
  private static PlayerJson guest => PlayerJson.Instance;
  public string gameName, previousScene, completedGame = "";
  public static bool isNewSuit = false;
  // Level = -num: reattempt
  public int level = 0, stage = 0, completedStage = -1, attempt = 0;
  // True while playing a freeMode-flagged game's Free mode session (see Stage.cs/LevelBehaviour.cs)
  public bool isFreeMode = false;
  public bool gameStarted = false, transition = false;
  public static bool isLogout = false;  // Static so it survives singleton replacement
  public static List<List<Dictionary<string, string>>> levelData => JsonConvert.DeserializeObject<List<List<Dictionary<string, string>>>>(Resources.Load<TextAsset>("LevelData").text);

  // Token refresh tracking
  private float lastTokenRefreshTime = 0f;
  private const float TOKEN_REFRESH_INTERVAL = 64800f;  // 18 hours (in seconds) - refresh before 24 hour expiry
  private bool isRefreshingToken = false;

  private void Awake()
  {
    if (Instance != null)
    {
      Destroy(gameObject);
      return;
    }

    Instance = this;
    DontDestroyOnLoad(gameObject);
    QualitySettings.vSyncCount = 0;
    Application.targetFrameRate = 60;
    gameObject.AddComponent<PlayerJson>();

    gameName = SceneManager.GetActiveScene().name.Split('(')[0].Trim(); // For testing

    if (!Utils.loggedIn)
    {
      GoToScene("Login");
      return;
    }

    // Initialize token refresh timer
    lastTokenRefreshTime = Time.time;
  }

  private void Update()
  {
    // Automatically refresh token every 12 minutes to prevent expiration
    if (Utils.loggedIn && !string.IsNullOrEmpty(Utils.refreshToken) && !isRefreshingToken)
    {
      if (Time.time - lastTokenRefreshTime >= TOKEN_REFRESH_INTERVAL)
      {
        StartCoroutine(RefreshAccessTokenAsync());
      }
    }
  }

  private IEnumerator RefreshAccessTokenAsync()
  {
    isRefreshingToken = true;
    lastTokenRefreshTime = Time.time;

    string url = Api.TokenRefresh;
    UnityWebRequest www = UnityWebRequest.PostWwwForm(url, "");
    www.SetRequestHeader("Content-Type", "application/json");

    // Prepare refresh token request payload (a serializable class - JsonUtility
    // silently produces "{}" for anonymous types)
    string jsonPayload = JsonUtility.ToJson(new RefreshTokenRequest { refresh = Utils.refreshToken });
    www.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(jsonPayload));

    yield return www.SendWebRequest();

    if (www.result == UnityWebRequest.Result.Success)
    {
      try
      {
        Dictionary<string, object> response = JsonConvert.DeserializeObject<Dictionary<string, object>>(www.downloadHandler.text);
        if (response != null && response.ContainsKey("access"))
        {
          Utils.token = response["access"].ToString();
          if (response.ContainsKey("refresh"))
          {
            Utils.refreshToken = response["refresh"].ToString();
          }
          Debug.Log("Token refreshed successfully at " + System.DateTime.Now);
        }
      }
      catch (Exception e)
      {
        Debug.LogError("Failed to parse token refresh response: " + e.Message);
      }
    }
    else
    {
      Debug.LogWarning("Token refresh failed: " + www.error + ". Forcing logout.");
      // If refresh fails, force user back to login
      Logout();
    }

    isRefreshingToken = false;
  }

  public void SetLevel(string game, int newLevel = 0)
  {
    gameStarted = false;
    gameName = game;
    level = newLevel;
    isFreeMode = false;
    previousScene = SceneManager.GetActiveScene().name;
    // Special case for PA_Tone higher level (mechanism 0 -> PA_Tone, mechanism 1 -> PA_Tone(HigherLevel))
    if (gameName == "PA_Tone")
    {
      SceneManager.LoadScene(level >= 1 || level <= -2 ? "PA_Tone(HigherLevel)" : "PA_Tone");
      return;
    }
    SceneManager.LoadScene(gameName);
  }

  // Entry point for freeMode-flagged games' Free mode (see Stage.cs 2-button UI)
  public void SetFreeMode(string game, int newLevel = 0)
  {
    gameStarted = false;
    gameName = game;
    level = newLevel;
    isFreeMode = true;
    previousScene = SceneManager.GetActiveScene().name;
    if (gameName == "PA_Tone")
    {
      SceneManager.LoadScene(level >= 1 ? "PA_Tone(HigherLevel)" : "PA_Tone");
      return;
    }
    SceneManager.LoadScene(gameName);
  }

  public void GoToScene(string sceneName = "Login")
  {
    gameStarted = false;
    gameName = "";
    level = 0;
    isFreeMode = false;
    previousScene = "";
    SceneManager.LoadScene(sceneName);
  }

  public void Logout()
  {
    isLogout = true;
    StartCoroutine(LogoutFromBackend());
  }

  private IEnumerator LogoutFromBackend()
  {
    // Best-effort: blacklist the refresh token server-side, then always finish
    // with a local logout via the Login scene's sync flow.
    if (!string.IsNullOrEmpty(Utils.refreshToken))
    {
      WWWForm form = new WWWForm();
      form.AddField("refresh", Utils.refreshToken);

      using (UnityWebRequest www = UnityWebRequest.Post(Api.AuthLogout, form))
      {
        Utils.ApplyAuthHeader(www);
        yield return www.SendWebRequest();
        if (www.result != UnityWebRequest.Result.Success)
          Debug.LogWarning("Backend logout failed, proceeding with local logout: " + www.error);
      }
    }

    GoToScene("Login");
  }

  public void BackToMainMenu()
  {
    gameStarted = false;
    gameName = "";
    level = 0;

    GoToScene(previousScene != null && previousScene != "" ? previousScene : "IslandMenu");
  }

  public void StartGame()
  {
    gameStarted = true;
    LevelBehaviour levelBehaviour = FindFirstObjectByType<LevelBehaviour>();
    if (levelBehaviour) levelBehaviour.RecordStartTime();
  }

  public Dictionary<string, string> GetLevelData(string game = null)
  {
    try
    {
      Debug.Log("Getting level data for game: " + (game ?? gameName));
      return levelData.SelectMany(stage => stage).First(g => g["scene"] == (game ?? gameName));
    }
    catch (System.Exception e)
    {
      Debug.Log(e);
      return null;
    }
  }

  public IEnumerator getAttempt()
  {
    string url = Api.GetAttemptCount + $"/{gameName}";

    UnityWebRequest www = UnityWebRequest.Get(url);
    Utils.ApplyAuthHeader(www);

    yield return www.SendWebRequest();

    if (www.result == UnityWebRequest.Result.Success)
    {
      if (www.downloadHandler.text != "")
      {
        try
        {
          var data = JsonConvert.DeserializeObject<Dictionary<string, string>>(www.downloadHandler.text);
          UnityEngine.Debug.Log("Attempt count: " + data["attempt"]);
          attempt = int.Parse(data["attempt"]);
        }
        catch (Exception e)
        {
          // A 2xx status doesn't guarantee a JSON body (proxy/WAF error pages, misconfigured
          // backend URL). Don't let a malformed response abort the caller's coroutine.
          UnityEngine.Debug.LogError("Failed to parse attempt count response: " + e.Message);
        }
      }
    }
    else
      UnityEngine.Debug.LogError("Failed to get attempt count: " + www.error);
    yield return 0;
  }

  public void OpenUrl(string url)
  {
    Application.OpenURL(url);
  }
}