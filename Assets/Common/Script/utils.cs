using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.UI;
using Newtonsoft.Json;

public static class Utils
{
  public static string username = "";
  public static string email = "";
  public static bool loggedIn = false;
  public static string token = "";
  public static string refreshToken = "";

  public static void ApplyAuthHeader(UnityEngine.Networking.UnityWebRequest request, string token = null)
  {
    string authToken = token ?? Utils.token;
    if (!string.IsNullOrEmpty(authToken))
    {
      request.SetRequestHeader("Authorization", "Bearer " + authToken);
    }
  }

  public static string[][] LoadQuestions(string path, bool randomization = true, int offset = -1, int numOpt = -1)
  {
    var jsonTextFile = Resources.Load<TextAsset>(path);
    if (jsonTextFile == null)
    {
      Debug.Log(path);
      return null;
    }
    string jsonString = jsonTextFile.text;
    if (string.IsNullOrEmpty(jsonString))
    {
      return null;
    }
    var qaList = JsonConvert.DeserializeObject<string[][]>(jsonString);
    if (randomization)
    {
      qaList = qaList.OrderBy(x => UnityEngine.Random.value).ToArray();
      // Only call Permutate if offset and numOpt are valid
      if (offset >= 0 && numOpt > 0) qaList = Permutate(qaList, offset, numOpt);
    }
    return qaList;
  }

  private static int[][] GetPermutationsArr(IEnumerable<int> list, int length)
  {
    if (length == 1) return list.Select(t => new int[] { t }).ToArray();

    return GetPermutationsArr(list, length - 1)
        .SelectMany(t => list.Where(e => !t.Contains(e)),
            (t1, t2) => t1.Concat(new int[] { t2 }).ToArray())
        .ToArray();
  }

  // Offset = the index where options start in the QAList, numOpt = number of options
  public static string[][] Permutate(string[][] array, int offset, int numOpt)
  {
    int[][] currentTrialArr = GetPermutationsArr(Enumerable.Range(1, numOpt), numOpt);
    currentTrialArr = currentTrialArr.OrderBy(x => UnityEngine.Random.value).ToArray();

    for (int i = 0; i < array.Length; i++)
    {
      int[] perm = currentTrialArr[i % currentTrialArr.Length];
      string[] temp = new string[numOpt];
      Array.Copy(array[i], offset, temp, 0, numOpt);
      for (int j = 0; j < numOpt; j++)
      {
        array[i][offset + j] = temp[perm[j] - 1];
      }
    }

    return array;
  }

  public static void SetButtonsEnabled(GameObject[] buttons, bool enabled)
  {
    foreach (var btn in buttons)
    {
      if (btn == null) continue;
      var b = btn.GetComponent<Button>();
      if (b != null) b.interactable = enabled;
    }
  }

  public static bool CheckHeadphonePlugged()
  {
#if UNITY_ANDROID
    try
    {
      AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
      AndroidJavaObject currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
      AndroidJavaClass audioManagerClass = new AndroidJavaClass("android.media.AudioManager");
      AndroidJavaObject audioManager = audioManagerClass.CallStatic<AndroidJavaObject>("getSystemService", currentActivity, "audio");
      return audioManager.Call<bool>("isWiredHeadsetOn");
    }
    catch (System.Exception e)
    {
      Debug.LogWarning("Error checking headphone status: " + e.Message);
      return false;
    }
#elif UNITY_IOS
    return true;
#else
    return true;
#endif
  }

  public static IEnumerator EnsureMicrophonePermission(Action<bool> onCompleted)
  {
#if UNITY_ANDROID || UNITY_IOS
    if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
    {
      yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
    }

    onCompleted?.Invoke(Application.HasUserAuthorization(UserAuthorization.Microphone));
#else
    onCompleted?.Invoke(true);
    yield break;
#endif
  }

  public static string GetDefaultMicrophoneDeviceName()
  {
    if (Microphone.devices == null || Microphone.devices.Length == 0)
    {
      return null;
    }

    return Microphone.devices[0];
  }

  public static int ResolveMicrophoneFrequency(int preferredFrequency, string deviceName)
  {
    int minFreq;
    int maxFreq;
    Microphone.GetDeviceCaps(deviceName, out minFreq, out maxFreq);

    int recordingFrequency = preferredFrequency;
    if (maxFreq > 0 && maxFreq < preferredFrequency)
    {
      recordingFrequency = maxFreq;
    }

    if (minFreq > 0 && recordingFrequency < minFreq)
    {
      recordingFrequency = minFreq;
    }

    return recordingFrequency;
  }

  public static IEnumerator StartMicrophoneWhenReady(string deviceName, int lengthSeconds, int frequency, Action<AudioClip> onStarted, Action onFailed, float timeoutSeconds = 2f)
  {
    AudioClip clip = Microphone.Start(deviceName, false, lengthSeconds, frequency);
    if (clip == null)
    {
      onFailed?.Invoke();
      yield break;
    }

    float elapsed = 0f;
    while (Microphone.GetPosition(deviceName) <= 0 && elapsed < timeoutSeconds)
    {
      elapsed += Time.unscaledDeltaTime;
      yield return null;
    }

    if (Microphone.GetPosition(deviceName) <= 0)
    {
      Microphone.End(deviceName);
      onFailed?.Invoke();
      yield break;
    }

    onStarted?.Invoke(clip);
  }

  public static void ForceStopMicrophone()
  {
    string deviceName = GetDefaultMicrophoneDeviceName();
    if (Microphone.IsRecording(deviceName))
    {
      Microphone.End(deviceName);
    }
  }

  public static void SetOptionTexts(GameObject[] buttons, string[] cur, bool visible, int offset = 2)
  {
    for (int i = 0; i < buttons.Length; i++)
    {
      var optText = buttons[i].transform.Find("optionText");
      optText.gameObject.SetActive(visible);
      if (optText.GetComponent<TextMeshProUGUI>() != null)
        optText.GetComponent<TextMeshProUGUI>().text = cur[offset + i];
      else if (optText.GetComponent<Text>() != null)
        optText.GetComponent<Text>().text = cur[offset + i];
      else
        Debug.LogWarning("No Text component found in optionText");
    }
  }
}

public static class ArrayExtensions
{
  public static T[] SubArray<T>(this T[] array, int offset, int length)
  {
    return array.Skip(offset).Take(length).ToArray();
  }
}