using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using System;
using System.IO;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;

[Serializable]
public class BackendUserPayload
{
  public int id;
  public string username;
  public string email;
  public string display_name;
  public string avatar_url;
}

[Serializable]
public class AuthTokenResponse
{
  public string access;
  public string refresh;
  public BackendUserPayload user;
}

[Serializable]
public class TokenValidationResponse
{
  public string username;
  public string email;
  public bool token_valid;
}

[Serializable]
public class BackendLoginErrorResponse
{
  public string detail;
  public string code;
}

[Serializable]
public class RefreshTokenRequest
{
  public string refresh;
}

// Research-version login: participant ID + date of birth, provisioned by
// researchers on the backend. No self-registration, no OAuth, no payments.
public class login : MonoBehaviour
{
  private Vector3 originalPos;
  public TMPro.TMP_InputField username;
  public TMPro.TMP_InputField password;
  public GameObject errorBanner, loginBanner;
  public TMPro.TMP_Text error;
  public GameObject loadingIndicator;
  private static PlayerJson guest => PlayerJson.Instance;

  void Start()
  {
    originalPos = transform.GetComponent<RectTransform>().anchoredPosition;
    if (LevelManager.isLogout) StartCoroutine(SyncPlayerPref());
    else LoadToken();
  }

  private void LoadToken()
  {
    try
    {
      if (guest["token"] != null && !string.IsNullOrEmpty(guest["token"]))
      {
        string token = guest["token"];
        StartCoroutine(CheckTokenValid(token));
      }
    }
    catch (Exception e)
    {
      UnityEngine.Debug.LogError("Failed to load token: " + e.Message);
    }
  }

  private void SaveToken(string token, string refreshToken = null, string username = null, string email = null, bool syncBackend = true, bool loadSceneOnSuccess = true)
  {
    try
    {
      Utils.token = token;
      Utils.refreshToken = refreshToken;
      Utils.username = username;
      Utils.email = email;

      if (token != null)
      {
        LevelManager.isLogout = false;
        if (syncBackend) StartCoroutine(SyncAndLoadScene());
        else if (loadSceneOnSuccess) SceneManager.LoadScene("IslandMenu");
      }
    }
    catch (Exception e)
    {
      UnityEngine.Debug.LogError("Failed to save token: " + e.Message);
    }
  }

  // Update is called once per frame
  void Update()
  {
    if (password.isFocused || username.isFocused)
    {
      Canvas canvas = GetComponentInParent<Canvas>();
      if (canvas == null) return;

      RectTransform canvasRect = canvas.GetComponent<RectTransform>();

      transform.GetComponent<RectTransform>().anchoredPosition = new Vector3(originalPos.x, canvasRect.rect.height - 546, originalPos.z);
      error.text = "";
      errorBanner.SetActive(false);
      if (password.isFocused)
        password.transform.Find("Placeholder")?.gameObject.SetActive(false);
      else if (username.isFocused)
        username.transform.Find("Placeholder")?.gameObject.SetActive(false);
    }
    else
    {
      transform.GetComponent<RectTransform>().anchoredPosition = new Vector3(originalPos.x, originalPos.y, originalPos.z);
      username.transform.Find("Placeholder")?.gameObject.SetActive(string.IsNullOrEmpty(username.text));
      password.transform.Find("Placeholder")?.gameObject.SetActive(string.IsNullOrEmpty(password.text));
    }
  }

  public void Login()
  {
    if (string.IsNullOrWhiteSpace(username.text) || string.IsNullOrWhiteSpace(password.text))
    {
      error.text = "Please enter your participant ID and date of birth.";
      errorBanner.SetActive(true);
      return;
    }

    loadingIndicator.SetActive(true);

    StartCoroutine(AuthenticateWithPassword(username.text.Trim(), password.text));
  }

  public bool HandleBackendAuthSuccess(string responseText, bool syncBackend = true, bool loadSceneOnSuccess = true)
  {
    return TryHandleBackendAuthSuccess(responseText, syncBackend, loadSceneOnSuccess);
  }

  private bool TryHandleBackendAuthSuccess(string responseText, bool syncBackend = true, bool loadSceneOnSuccess = true)
  {
    try
    {
      AuthTokenResponse response = JsonUtility.FromJson<AuthTokenResponse>(responseText.Trim());
      string token = (response != null && !string.IsNullOrEmpty(response.access)) ? response.access : null;

      if (string.IsNullOrEmpty(token))
      {
        UnityEngine.Debug.LogError("No valid token received in response");
        error.text = "Login failed. Invalid response.";
        errorBanner.SetActive(true);
        return false;
      }

      string loginUsername = response != null && response.user != null && !string.IsNullOrEmpty(response.user.username)
        ? response.user.username
        : "";
      string loginEmail = response != null && response.user != null && !string.IsNullOrEmpty(response.user.email)
        ? response.user.email
        : "";

      Utils.username = loginUsername;
      Utils.email = loginEmail;
      Utils.loggedIn = true;
      Utils.token = token;
      Utils.refreshToken = response != null ? response.refresh : "";

      SaveToken(token, Utils.refreshToken, loginUsername, loginEmail, syncBackend, loadSceneOnSuccess);
      error.text = "";
      errorBanner.SetActive(false);
      return true;
    }
    catch (Exception e)
    {
      UnityEngine.Debug.LogError("Failed to parse auth response: " + e.Message);
      error.text = "Sign-in failed. Please try again.";
      errorBanner.SetActive(true);
      return false;
    }
  }

  private IEnumerator AuthenticateWithPassword(string participantId, string dob)
  {
    WWWForm form = new WWWForm();
    form.AddField("username", participantId);
    form.AddField("email", participantId); // Back-compat alias accepted by the backend
    form.AddField("password", dob);

    using (UnityWebRequest www = UnityWebRequest.Post(Api.PasswordLogin, form))
    {
      yield return www.SendWebRequest();
      SaveToken(null);

      if (www.result == UnityWebRequest.Result.Success)
      {
        TryHandleBackendAuthSuccess(www.downloadHandler.text);
        yield break;
      }

      UnityEngine.Debug.LogError("Password login failed: " + www.error);
      error.text = BuildPasswordLoginErrorMessage(www);
      errorBanner.SetActive(true);
      loadingIndicator.SetActive(false);
    }
  }

  private string BuildPasswordLoginErrorMessage(UnityWebRequest request)
  {
    try
    {
      BackendLoginErrorResponse errorResponse = JsonConvert.DeserializeObject<BackendLoginErrorResponse>(request.downloadHandler.text);
      if (errorResponse != null && !string.IsNullOrEmpty(errorResponse.detail))
      {
        return errorResponse.detail;
      }
    }
    catch (Exception e)
    {
      UnityEngine.Debug.LogWarning("Failed to parse password login error response: " + e.Message);
    }

    return (request.responseCode == 400 || request.responseCode == 401)
      ? "Participant ID or date of birth is incorrect."
      : "Login service unavailable. Please try again later.";
  }

  private IEnumerator CheckTokenValid(string token)
  {
    string url = Api.CheckTokenValid;
    UnityWebRequest www = UnityWebRequest.Get(url);
    Utils.ApplyAuthHeader(www, token);
    yield return www.SendWebRequest();

    if (www.result == UnityWebRequest.Result.Success)
    {
      try
      {
        TokenValidationResponse userInfo = JsonUtility.FromJson<TokenValidationResponse>(www.downloadHandler.text);
        Utils.loggedIn = true;

        SaveToken(token, guest["refreshToken"], userInfo?.username ?? "", userInfo?.email ?? "", false);
      }
      catch (Exception e)
      {
        UnityEngine.Debug.LogError("Failed to parse user info: " + e.Message);
      }
    }
    else
    {
      UnityEngine.Debug.LogError("Token validation failed: " + www.error);
      if (SceneManager.GetActiveScene().name == "Login")
      {
        error.text = "Session expired. Please log in again.";
        errorBanner.SetActive(true);
        // Clear invalid token from storage
        SaveToken(null);
        Utils.loggedIn = false;
      }
    }
  }

  private IEnumerator RefreshAccessToken(string refreshTokenValue)
  {
    string url = Api.TokenRefresh;
    UnityWebRequest www = UnityWebRequest.PostWwwForm(url, "");
    www.SetRequestHeader("Content-Type", "application/json");

    string jsonPayload = JsonUtility.ToJson(new RefreshTokenRequest { refresh = refreshTokenValue });
    www.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(jsonPayload));

    yield return www.SendWebRequest();

    if (www.result == UnityWebRequest.Result.Success)
    {
      try
      {
        AuthTokenResponse response = JsonUtility.FromJson<AuthTokenResponse>(www.downloadHandler.text);
        SaveToken(response.access, response.refresh, guest["username"] ?? "", guest["email"] ?? "", false, false);
        UnityEngine.Debug.Log("Token refreshed successfully");
      }
      catch (Exception e)
      {
        UnityEngine.Debug.LogError("Failed to parse token refresh response: " + e.Message);
        // If refresh fails, clear tokens and force re-login
        Utils.token = "";
        Utils.refreshToken = "";
        Utils.loggedIn = false;
      }
    }
    else
    {
      UnityEngine.Debug.LogError("Token refresh failed: " + www.error);
      // If refresh endpoint fails, clear tokens and force re-login
      Utils.token = "";
      Utils.refreshToken = "";
      Utils.loggedIn = false;
    }
  }

  private IEnumerator SyncAndLoadScene()
  {
    UnityEngine.Debug.Log("Starting sync and load scene process");
    loginBanner.SetActive(true);
    yield return SyncPlayerPref();
    loginBanner.SetActive(false);
    SceneManager.LoadScene("IslandMenu");
  }

  private IEnumerator SyncPlayerPref()
  {
    // Wait until menu complete uploading any local user result data
    guest.UploadLevelData();
    float timeout = 5f;
    float timer = 0f;
    yield return new WaitUntil(() =>
    {
      timer += Time.deltaTime;
      string data = guest["LevelData"];
      return timer >= timeout || string.IsNullOrEmpty(data) || data == "[{}]" || data == "[]";
    });

    string url = Api.UserData;
    using (UnityWebRequest www = UnityWebRequest.Get(url))
    {
      Utils.ApplyAuthHeader(www);
      yield return www.SendWebRequest();

      if (www.result == UnityWebRequest.Result.Success)
      {
        UnityEngine.Debug.Log("isLogout: " + LevelManager.isLogout);
        if (LevelManager.isLogout)
        {
          LevelManager.isLogout = false;
          guest["token"] = "";
          guest["refreshToken"] = "";
          if (!string.IsNullOrEmpty(guest["username"])) yield return guest.UploadPlayerPref();
          Utils.token = "";
          Utils.refreshToken = "";
          Utils.username = "";
          Utils.email = "";
          Utils.loggedIn = false;
        }
        else
        {
          Dictionary<string, string> backendData = ParseBackendPlayerPref(www.downloadHandler.text);
          UnityEngine.Debug.Log("Backend player preference data retrieved: " + (backendData != null ? JsonConvert.SerializeObject(backendData) : "null"));
          if (backendData == null)
            HandleNoBackendPlayerPref();
          else
            HandlePlayerPrefResponse(backendData);

          SyncGuestAuthFields();
        }
      }
    }
  }

  private Dictionary<string, string> ParseBackendPlayerPref(string responseText)
  {
    try
    {
      var response = JsonConvert.DeserializeObject<Dictionary<string, string>>(responseText);
      if (response == null || !response.ContainsKey("jsonData") || string.IsNullOrEmpty(response["jsonData"]) || response["jsonData"] == "null")
        return null;

      var data = JsonConvert.DeserializeObject<Dictionary<string, string>>(response["jsonData"]);
      if (data == null || !data.ContainsKey("username") || string.IsNullOrEmpty(data["username"]))
        return null;

      return data;
    }
    catch (Exception e)
    {
      UnityEngine.Debug.LogError("Failed to parse player preference response: " + e.Message);
      return null;
    }
  }

  private void SyncGuestAuthFields()
  {
    guest["token"] = Utils.token ?? "";
    guest["refreshToken"] = Utils.refreshToken ?? "";
    guest["username"] = Utils.username ?? "";
    guest["email"] = Utils.email ?? "";
  }


  private void ResetMainPlayerFile()
  {
    if (File.Exists(PlayerJson.jsonPath))
      File.Delete(PlayerJson.jsonPath);

    guest.ClearDict();
    guest.Init();
  }

  private void CreateFreshProfileForCurrentUser()
  {
    if (File.Exists(PlayerJson.jsonPath))
      File.Delete(PlayerJson.jsonPath);

    guest.ClearDict();
    guest["username"] = Utils.username ?? "";
    guest["email"] = Utils.email ?? "";
    guest["token"] = Utils.token ?? "";
    guest["refreshToken"] = Utils.refreshToken ?? "";
    guest["lastActive"] = DateTime.Now.ToString();
  }

  private void HandleNoBackendPlayerPref()
  {
    bool sameUser = !string.IsNullOrEmpty(guest["username"]) && guest["username"] == Utils.username;
    // No backend profile exists for this account. Keep same-user local data, otherwise isolate old user data.
    if (sameUser)
    {
      StartCoroutine(guest.UploadPlayerPref());
      return;
    }

    // local user belongs to a different account than the current logging-in user
    // backup local data and reset
    if (!string.IsNullOrEmpty(guest["username"]))
    {
      if (!File.Exists(PlayerJson.jsonPath)) return;

      string backupPath = Path.Combine(Application.persistentDataPath, $"player_{guest["username"]}.json");
      File.Copy(PlayerJson.jsonPath, backupPath, true);
    }

    ResetMainPlayerFile();

    // Check if local has backup for the logging-in user
    string userFilePath = Path.Combine(Application.persistentDataPath, $"player_{Utils.username}.json");
    if (File.Exists(userFilePath))
    {
      // Restore local data
      File.Copy(userFilePath, PlayerJson.jsonPath, true);
      File.Delete(userFilePath);
      guest.Init();
    }
    else
    {
      CreateFreshProfileForCurrentUser();
    }

    StartCoroutine(guest.UploadPlayerPref());
  }

  private bool IsBackendNewer(Dictionary<string, string> data)
  {
    if (data == null || !data.ContainsKey("lastActive") || string.IsNullOrEmpty(data["lastActive"])) return false;

    DateTime backendLastActive;
    if (!DateTime.TryParse(data["lastActive"], out backendLastActive)) return false;

    DateTime localLastActive;
    if (!DateTime.TryParse(guest["lastActive"], out localLastActive)) return true;

    return backendLastActive > localLastActive;
  }

  private void HandlePlayerPrefResponse(Dictionary<string, string> data)
  {
    bool sameUser = !string.IsNullOrEmpty(guest["username"]) && guest["username"] == Utils.username;
    UnityEngine.Debug.Log("Handling player preference response, sameUser: " + sameUser);
    if (sameUser)
    {
      HandleJsonSync(data);
      return;
    }
    else
    {
      // Diff user, move current local data to backup
      if (!string.IsNullOrEmpty(guest["username"]))
      {
        string newFilePath = Path.Combine(Application.persistentDataPath, $"player_{guest["username"]}.json");
        if (!File.Exists(newFilePath))
          File.Copy(PlayerJson.jsonPath, newFilePath, true);
      }

      // Check backup first
      string userFilePath = Path.Combine(Application.persistentDataPath, $"player_{data["username"]}.json");
      if (File.Exists(userFilePath))
      {
        // restore backup
        File.Copy(userFilePath, PlayerJson.jsonPath, true);
        File.Delete(userFilePath);
        guest.Init();

        HandleJsonSync(data);
        return;
      }
      else
      {
        // no backup, just use backend data
        DownloadBackendPref(data);
        return;
      }
    }
  }

  private void HandleJsonSync(Dictionary<string, string> data)
  {
    // if backend is newer, update local with backend
    if (IsBackendNewer(data))
      DownloadBackendPref(data);
    // same last active time, do nothing to avoid unnecessary upload
    else if (data.ContainsKey("lastActive") && data["lastActive"] == guest["lastActive"]) { }
    // local data is newer, upload local data
    else StartCoroutine(guest.UploadPlayerPref());
  }

  private void DownloadBackendPref(Dictionary<string, string> data)
  {
    guest.ClearDict();
    foreach (var kvp in data) guest[kvp.Key] = kvp.Value;
    guest.Init();
  }
}
