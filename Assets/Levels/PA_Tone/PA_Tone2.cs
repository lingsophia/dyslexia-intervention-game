using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using AdaptiveIRT;

public class PA_Tone2 : LevelBehaviour
{
  public AudioSource audioSource;
  public TextMeshProUGUI qNumText;
  public int totalScore = 0;
  public float totalTime = 0;
  public GameObject feedback;
  public Panel panel;
  private int qNum = 0;
  private int AnsIdx;
  public GameObject btn_1, btn_2, answerTitle, sqlSpeaking1, sqlSpeaking2;
  public CompleteModal modal;
  private string[][] QAList;
  public GameObject microphoneIcon, microphoneRedIcon;

  // Level Settings
  private List<AudioClip> clips = new List<AudioClip>();
  private float[] clipTime = new float[] { }; // to store clip durations per level
  private string soundPathR = "";
  private string S2 = "";
  private int lvl = 4;
  private string questionPathR = "";

  // Backend Answer Data
  private float start_timer = 0f;
  private float audioCompleteTime;

  // single cached game name
  private string gameName = "PA_Tone";
  private AdaptiveIrtRuntimeBridge adaptiveIrt;
  private bool isHandlingAnswer = false;
  private bool isFreeMode = false;

  protected override void Start()
  {
    base.Start();
    audioSource = gameObject.AddComponent<AudioSource>();

    lvl = (LevelManager.Instance != null && LevelManager.Instance.level > 0) ? LevelManager.Instance.level + 1 : 4;

    // initialize gameName once
    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "PA_Tone";

    var found = new List<AudioClip>();
    soundPathR = $"{gameName}/audio";
    S2 = $"{gameName}/S2";
    found.AddRange(Resources.LoadAll<AudioClip>(soundPathR));
    found.AddRange(Resources.LoadAll<AudioClip>(S2));

    var distinctClips = found.Where(c => c != null).GroupBy(c => c.name).Select(g => g.First()).ToList();

    foreach (var clip in distinctClips)
      clips.Add(clip);
  }

  protected override void StartGame()
  {
    Debug.Log("PA_Tone2 StartGame");
    isFreeMode = LevelManager.Instance != null && LevelManager.Instance.isFreeMode;
    SetBackendData(new JObject
        {
        { "completed", false },
        { "mode", isFreeMode ? "free" : "challenge" }
        });
    StartCoroutine(InitAndStart());
  }

  private IEnumerator InitAndStart()
  {
    yield return LevelManager.Instance.getAttempt();
    QAList = LoadMultiLevelQuestions(gameName, 4, 6, LevelManager.Instance.attempt + 1);

    if (LevelManager.Instance != null && LevelManager.Instance.level >= 0 && !isFreeMode)
      adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);
    if (isFreeMode && QAList != null)
      QAList = QAList.OrderBy(_ => UnityEngine.Random.value).ToArray();
    start_timer = Time.time;

    int maxQuestions = isFreeMode ? (QAList != null ? QAList.Length : 0) : Mathf.Min(20, QAList != null ? QAList.Length : 0);
    SetBackendData(new JObject { { "maxScore", maxQuestions } });

    StartCoroutine(updateQuestion());
    yield return null;
  }

  IEnumerator updateQuestion()
  {
    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, false);
    if (QAList == null || QAList.Length == 0)
    {
      Debug.Log("No more questions or no questions loaded.");
      yield break;
    }
    int maxQuestions = isFreeMode ? (QAList != null ? QAList.Length : 0) : Mathf.Min(20, QAList != null ? QAList.Length : 0);
    if (isFreeMode && qNum >= QAList.Length)
    {
      qNum = 0;
      QAList = QAList.OrderBy(_ => UnityEngine.Random.value).ToArray();
    }
    else if (!isFreeMode && qNum >= maxQuestions)
    {
      Debug.Log("All questions completed.");
      modal.ShowText((float)totalScore / (maxQuestions > 0 ? maxQuestions : 1));
      SetBackendData(new JObject
            {
                { "completed", true },
                { "totalScore", totalScore },
                { "maxScore", maxQuestions },
                { "totalTime", totalTime }
            });
      SendBackendData(!isFreeMode);
      yield break;
    }

    if (adaptiveIrt != null && !isFreeMode)
      SelectNextAdaptiveQuestion(adaptiveIrt, QAList, qNum, 4, 6, BuildAdaptiveItemId, gameName, GameName);

    yield return new WaitForSeconds(1f);

    string[] currentQuestion = QAList[qNum];

    qNumText.text = "第 " + (qNum + 1).ToString() + " / " + maxQuestions.ToString() + " 題";
    qNumText.gameObject.SetActive(true);
    for (int playCount = 0; playCount < 3; playCount++)
    {
      bool isSquirrel1 = playCount != 1;
      yield return StartCoroutine(PlayQuestionAudio(currentQuestion[playCount], isSquirrel1));
    }
    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, true);
    start_timer = Time.time;
  }

  public void checkAnswer(string selectedBtn)
  {
    if (isHandlingAnswer) return;
    isHandlingAnswer = true;
    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, false);
    StartCoroutine(HandleAnswerAndProceed(selectedBtn));
  }

  private IEnumerator HandleAnswerAndProceed(string selectedBtn)
  {
    if (qNum >= QAList.Length)
    {
      isHandlingAnswer = false;
      StartCoroutine(updateQuestion());
      yield break;
    }

    int selectedIdx = selectedBtn == "btn_1" ? 0 : 2;
    string selectedSoundName = QAList[qNum][selectedIdx];
    string correctSoundName = QAList[qNum][3];

    bool isCorrect = string.Equals(selectedSoundName, correctSoundName, System.StringComparison.OrdinalIgnoreCase);

    feedback.SetActive(true);
    feedback.GetComponent<Feedback>().Show(isCorrect);
    totalScore += isCorrect ? 1 : 0;
    float time = Time.time - start_timer;
    totalTime += time;

    AddBackendResult(new JObject
        {
        { "userChoice", selectedSoundName },
        { "correctChoice", correctSoundName },
        { "score", isCorrect ? 1 : 0 },
        { "time", time },
        { "question", string.Join("|", QAList[qNum]) },
        });

    yield return new WaitForSeconds(1.5f);

    if (!isCorrect)
    {
      answerTitle.SetActive(true);
      int correctIdx = string.Equals(QAList[qNum][0], correctSoundName, System.StringComparison.OrdinalIgnoreCase) ? 0 : 2;
      bool isSquirrel1 = correctIdx == 0;
      yield return StartCoroutine(PlayQuestionAudio(correctSoundName, isSquirrel1));
      answerTitle.SetActive(false);
    }

    if (adaptiveIrt != null && !isFreeMode) adaptiveIrt.RecordResponse(BuildAdaptiveItemId(QAList[qNum]), isCorrect ? 1 : -1, time, GameName);
    qNum++;
    isHandlingAnswer = false;

    StartCoroutine(updateQuestion());
  }

  private IEnumerator StopAudio()
  {
    // Fade out audio to reduce popping sound (Unity bug)
    audioCompleteTime = Time.time;
    for (float v = 0.2f; v >= 0.01f; v -= 0.01f)
    {
      audioSource.volume = v;
      yield return new WaitForSeconds(0.005f);
    }
    yield return new WaitForSeconds(0.1f);
    audioSource.Stop();
    audioSource.volume = 1f; // Reset volume
  }

  private IEnumerator PlayQuestionAudio(string questionAudio, bool isSquirrel1)
  {
    AudioClip clip;
    if ((clip = string.IsNullOrEmpty(questionAudio) ? null : clips.FirstOrDefault(c => c != null && c.name == questionAudio)) == null) { Debug.LogWarning($"PA_Tone2: no audio for {questionAudio}"); yield break; }
    yield return StartCoroutine(LoadAudioR(clip, audioSource, isSquirrel1));
  }

  public IEnumerator LoadAudioR(AudioClip audioClip, AudioSource audioSource, bool isSquirrel1)
  {
    if (audioClip == null) { Debug.LogWarning("LoadAudioR: audioClip is null"); yield break; }

    float len = audioClip.length;

    yield return new WaitForSeconds(0.5f);
    Debug.Log($"PlayClip | audioClipLength: {len}");

    audioSource.clip = audioClip;
    audioSource.Play();
    microphoneIcon.SetActive(false);
    microphoneRedIcon.SetActive(true);
    if (isSquirrel1)
    {
      sqlSpeaking1?.SetActive(true);
      sqlSpeaking2?.SetActive(false);
    }
    else
    {
      sqlSpeaking1?.SetActive(false);
      sqlSpeaking2?.SetActive(true);
    }

    yield return new WaitForSeconds(len);
    yield return StartCoroutine(StopAudio());
    microphoneIcon.SetActive(true);
    microphoneRedIcon.SetActive(false);
    if (isSquirrel1)
    {
      sqlSpeaking1?.SetActive(false);
    }
    else
    {
      sqlSpeaking2?.SetActive(false);
    }
  }

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length < 3) return "";
    int rowLevel = (row.Length > 4 && int.TryParse(row[4], out int parsedLvl)) ? parsedLvl : 4;
    return $"{GameName}::AXB::L{rowLevel}::{row[0]}::{row[1]}::{row[2]}";
  }
}
