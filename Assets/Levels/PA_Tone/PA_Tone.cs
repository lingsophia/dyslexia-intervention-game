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

public class PA_Tone : LevelBehaviour
{
  public AudioSource audioSource;
  public TextMeshProUGUI qNumText;
  public int totalScore = 0;
  public float totalTime = 0;
  public GameObject feedback;
  public Panel panel;
  private int qNum = 0;
  private int AnsIdx;
  public GameObject btn_1, btn_2, btn_1Highlight, btn_2Highlight, answerTitle;
  public CompleteModal modal;
  private string[][] QAList;
  public GameObject microphoneIcon, microphoneRedIcon;

  // Level Settings
  private List<AudioClip> clips = new List<AudioClip>();
  private float[] clipTime = new float[] { }; // to store clip durations per level
  private string soundPathR = "";
  private string S1 = "";
  private string imagePathR = "";
  private int lvl = 1;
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

    lvl = (LevelManager.Instance != null && LevelManager.Instance.level > 0) ? LevelManager.Instance.level + 1 : 1;

    // initialize gameName once
    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "PA_Tone";

    var found = new List<AudioClip>();
    soundPathR = $"{gameName}/audio";
    S1 = $"{gameName}/S1";
    found.AddRange(Resources.LoadAll<AudioClip>(soundPathR));
    found.AddRange(Resources.LoadAll<AudioClip>(S1));

    var distinctClips = found.Where(c => c != null).GroupBy(c => c.name).Select(g => g.First()).ToList();

    foreach (var clip in distinctClips)
      clips.Add(clip);
  }

  protected override void StartGame()
  {
    Debug.Log("PA_Tone StartGame");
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
    QAList = LoadMultiLevelQuestions(gameName, 1, 3, LevelManager.Instance.attempt + 1);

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
      SelectNextAdaptiveQuestion(adaptiveIrt, QAList, qNum, 1, 3, BuildAdaptiveItemId, gameName, GameName);

    yield return new WaitForSeconds(1f);

    string[] currentQuestion = QAList[qNum];
    setImage(btn_1.gameObject, currentQuestion[1]);
    setImage(btn_2.gameObject, currentQuestion[2]);

    qNumText.text = "第 " + (qNum + 1).ToString() + " / " + maxQuestions.ToString() + " 題";
    qNumText.gameObject.SetActive(true);
    yield return StartCoroutine(PlayQuestionAudio());
    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, true);
    start_timer = Time.time;
  }

  public void setImage(GameObject go, string imgName)
  {
    imagePathR = $"{gameName}/card";
    Sprite imgSprite = Resources.Load<Sprite>($"{imagePathR}/{imgName}");
    if (imgSprite != null)
    {
      var img = go.GetComponent<Image>();
      if (img != null)
      {
        img.sprite = imgSprite;
        img.color = new Color(img.color.r, img.color.g, img.color.b, 1f);
      }
      else
      {
        Debug.LogWarning($"No Image component on {go.name}");
      }
    }
    else
    {
      Debug.LogWarning($"Image {imgName} not found in path {imagePathR}");
    }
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
    GameObject currentSelectedButton = selectedBtn == "btn_1" ? btn_1 : btn_2;

    int selectedIdx = selectedBtn == "btn_1" ? 0 : 1;
    string selectedImgName = QAList[qNum][selectedIdx + 1];
    string correctImgName = QAList[qNum][3];

    bool isCorrect = string.Equals(selectedImgName, correctImgName, System.StringComparison.OrdinalIgnoreCase);

    feedback.SetActive(true);
    feedback.GetComponent<Feedback>().Show(isCorrect);
    totalScore += isCorrect ? 1 : 0;
    float time = Time.time - start_timer;
    totalTime += time;

    AddBackendResult(new JObject
        {
        { "userChoice", selectedImgName },
        { "correctChoice", correctImgName },
        { "score", isCorrect ? 1 : 0 },
        { "time", time },
        { "question", string.Join("|", QAList[qNum]) },
        });

    yield return new WaitForSeconds(1.5f);

    if (!isCorrect)
    {
      answerTitle.SetActive(true);
      yield return StartCoroutine(PlayQuestionAudio(false, selectedIdx == 0 ? btn_2Highlight : btn_1Highlight));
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

  private IEnumerator PlayQuestionAudio(bool isQuestionAudio = true, GameObject highlight = null)
  {
    AudioClip clip;
    if ((clip = string.IsNullOrEmpty(QAList[qNum][0]) ? null : clips.FirstOrDefault(c => c != null && c.name == QAList[qNum][0])) == null) { Debug.LogWarning($"PA_Tone: no audio for question audio"); yield break; }
    yield return StartCoroutine(LoadAudioR(clip, audioSource, isQuestionAudio, highlight));
  }

  public IEnumerator LoadAudioR(AudioClip audioClip, AudioSource audioSource, bool isQuestionAudio, GameObject highlight)
  {
    if (audioClip == null) { Debug.LogWarning("LoadAudioR: audioClip is null"); yield break; }

    float len = audioClip.length;

    yield return new WaitForSeconds(1f);
    Debug.Log($"PlayClip | audioClipLength: {len}");

    audioSource.clip = audioClip;
    audioSource.Play();
    microphoneIcon.SetActive(false);
    microphoneRedIcon.SetActive(true);
    if (!isQuestionAudio && highlight != null)
      highlight?.SetActive(true);

    yield return new WaitForSeconds(len);
    yield return StartCoroutine(StopAudio());
    microphoneIcon.SetActive(true);
    microphoneRedIcon.SetActive(false);
    if (!isQuestionAudio && highlight != null)
      highlight?.SetActive(false);
  }

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length < 3) return "";
    int rowLevel = (row.Length > 4 && int.TryParse(row[4], out int parsedLvl)) ? parsedLvl : 1;
    return $"{GameName}::MC::L{rowLevel}::{row[0]}::{row[1]}::{row[2]}";
  }
}
