using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using AdaptiveIRT;

public class MA_SX : LevelBehaviour
{
  private const int DifficultyCount = 2;
  private const int ChallengeQuestionCount = 23;
  private const float TargetSuccessProbability = 0.7f;

  public AudioSource audioSource;
  private List<AudioClip> clips = new List<AudioClip>();
  public TextMeshProUGUI qNumText;
  public GameObject questionText;
  public int totalScore = 0;
  public float totalTime = 0;
  private int knowDontKnowCount = 0;
  public GameObject feedback;
  public GameObject testPart;
  public GameObject knowSelection;
  public Panel panel;
  public GameObject btn_1, btn_2, btn_3, answerTitle;
  public CompleteModal modal;

  private int qNum = 0;
  private int sessionQuestionCount;
  private string[][] QAList;
  private string[][] wrongAttemptList;
  private GameObject[] buttons;

  private int lvl = 1;
  private string gameName = "MA_SX";
  private AdaptiveIrtRuntimeBridge adaptiveIrt;
  private bool isFreeMode;
  private bool isHandlingAnswer = false;
  private bool isHandlingKnowDontKnow = false;

  private float start_timer = 0f;
  private static PlayerJson guest => PlayerJson.Instance;


  protected override void Start()
  {
    base.Start();
    buttons = new[] { btn_1, btn_2, btn_3 };

    lvl = (LevelManager.Instance != null && LevelManager.Instance.level > 0) ? LevelManager.Instance.level + 1 : 1;
    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "MA_SX";

    audioSource = gameObject.AddComponent<AudioSource>();
    clips = Resources.LoadAll<AudioClip>($"{gameName}/Audio")
        .Where(c => c != null).GroupBy(c => c.name).Select(g => g.First()).ToList();
  }

  protected override void StartGame()
  {
    Debug.Log("MA_SX StartGame");
    isFreeMode = LevelManager.Instance.isFreeMode;
    SetBackendData(new JObject
        {
        { "completed", false },
        });
    StartCoroutine(InitAndStart());
  }

  private IEnumerator InitAndStart()
  {

    if (LevelManager.Instance.level < 0)
    {
      var wrongAttemptDict = JsonConvert.DeserializeObject<Dictionary<string, JArray>>(guest["WrongAttemptData"]);
      var key = "MA_SX|" + (-LevelManager.Instance.level).ToString();
      if (wrongAttemptDict.ContainsKey(key))
      {
        // Convert JArray to string[][]
        QAList = wrongAttemptDict[key]
          .Select(row => row.Type == JTokenType.Array
            ? ((JArray)row).Select(cell => cell.Type == JTokenType.String ? (string)cell : cell.ToString()).ToArray()
            : new string[] { row.ToString() })
          .ToArray();
      }
      else
      {
        QAList = new string[0][];
      }
    }
    else
    {
      string[][] allQuestions = JsonConvert.DeserializeObject<string[][]>(LoadJson($"{gameName}/Data"));
      if (allQuestions == null
        || allQuestions.Length == 0
        || allQuestions.Any(row => row == null || row.Length < 6 || string.IsNullOrEmpty(row[0])))
        throw new System.InvalidOperationException($"{gameName}/Data.json must contain question rows with an ID and answer fields.");

      // Challenge mode draws from both level banks; the ID retains each item's IRT level.
      QAList = allQuestions
        .OrderBy(_ => UnityEngine.Random.value)
        .ToArray();
      if (QAList.Length < ChallengeQuestionCount)
        throw new System.InvalidOperationException($"{gameName}/Data.json must contain at least {ChallengeQuestionCount} questions for challenge mode.");
    }
    QAList = Utils.Permutate(QAList, 2, 3);
    if (LevelManager.Instance.level >= 0 && !isFreeMode)
      adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);
    sessionQuestionCount = isFreeMode
      ? QAList.Length
      : LevelManager.Instance.level < 0
      ? QAList.Length
      : Mathf.Min(ChallengeQuestionCount, QAList.Length);
    start_timer = Time.time;

    Debug.Log(string.Join("\n", QAList.Select((v, i) => $"{i}:\t" + string.Join("\t", v)).ToArray()));
    SetBackendData(new JObject { { "maxScore", sessionQuestionCount } });
    StartCoroutine(updateQuestion());
    yield return null;
  }

  IEnumerator updateQuestion()
  {
    isHandlingKnowDontKnow = true; // prevent user clicking before playing audio
    Utils.SetButtonsEnabled(buttons, false);
    if (QAList == null || QAList.Length == 0)
    {
      Debug.Log("No more questions or no questions loaded.");
      yield break;
    }
    if (isFreeMode && qNum >= sessionQuestionCount)
    {
      qNum = 0;
      QAList = QAList.OrderBy(_ => UnityEngine.Random.value).ToArray();
    }
    if (qNum >= sessionQuestionCount)
    {
      Debug.Log("All questions completed.");
      if (wrongAttemptList != null && wrongAttemptList.Length > 0)
      {
        AddWrongAttempt(wrongAttemptList);
      }
      else
      {
        RemoveWrongAttempt();
      }
      modal.ShowText((float)totalScore / sessionQuestionCount);
      SetBackendData(new JObject
            {
                { "completed", true },
                { "totalScore", totalScore },
                { "maxScore", sessionQuestionCount },
                { "totalTime", totalTime }
            });
      SendBackendData();
      yield break;
    }

    yield return new WaitForSeconds(1f);
    SelectNextAdaptiveQuestion();
    string[] cur = QAList[qNum];

    // questionText.text = cur[1];
    string[] text = cur[1].Replace("______", "_").Split(new string[] { "_" }, System.StringSplitOptions.None);
    UnityEngine.Debug.Log($"Question text parts: {string.Join("|", text)}");
    questionText.transform.Find("TextBeforeUnderScore").GetComponent<TextMeshProUGUI>().text = text[0];
    questionText.transform.Find("TextAfterUnderScore").GetComponent<TextMeshProUGUI>().text = text.Length > 1 ? text[1] : "";

    // Adjust widths based on text lengths
    var beforeRect = questionText.transform.Find("TextBeforeUnderScore").GetComponent<RectTransform>();
    beforeRect.sizeDelta = new Vector2(text[0].Length * 100, beforeRect.sizeDelta.y);

    var afterRect = questionText.transform.Find("TextAfterUnderScore").GetComponent<RectTransform>();
    if (text.Length > 1)
    {
      afterRect.sizeDelta = new Vector2(text[1].Length * 100, afterRect.sizeDelta.y);
    }
    testPart.SetActive(false);
    knowSelection.SetActive(true);

    Utils.SetOptionTexts(buttons, cur, true);

    qNumText.text = $"第 {qNum + 1} / {sessionQuestionCount} 題";
    testPart.SetActive(false);
    btn_1.gameObject.SetActive(true);
    btn_2.gameObject.SetActive(false);
    btn_3.gameObject.SetActive(false);
    knowSelection.SetActive(true);
    knowDontKnowCount = 0;
    string audioName = cur[2];
    AudioClip clip = string.IsNullOrEmpty(audioName) ? null : clips.FirstOrDefault(c => c != null && c.name == audioName);

    yield return StartCoroutine(LoadAudioR(clip, audioSource));
    isHandlingKnowDontKnow = false;
    yield return new WaitForSeconds(0.5f);
    start_timer = Time.time;
  }

  public void checkKnowDontKnow(bool know)
  {
    if (isHandlingKnowDontKnow || qNum >= sessionQuestionCount)
    {
      return;
    }

    StartCoroutine(CheckKnowDontKnowCoroutine(know));
  }

  private IEnumerator CheckKnowDontKnowCoroutine(bool know)
  {
    isHandlingKnowDontKnow = true;
    knowSelection.SetActive(false);
    string userChoice = know ? "識" : "唔識";
    for (int i = 0; i < buttons.Length; i++)
    {
      buttons[i].gameObject.SetActive(knowDontKnowCount < 2 && knowDontKnowCount + 1 == i);
    }
    knowSelection.SetActive(knowDontKnowCount < 2);
    testPart.SetActive(knowDontKnowCount >= 2);
    if (knowDontKnowCount < 2)
    {
      yield return StartCoroutine(PlayAudioByName(QAList[qNum][3 + knowDontKnowCount]));
    }
    else
    {
      yield return StartCoroutine(PresentTestPart(QAList[qNum]));
    }
    knowDontKnowCount++;
    isHandlingKnowDontKnow = false;
  }

  private IEnumerator PresentTestPart(string[] cur)
  {
    Utils.SetButtonsEnabled(buttons, false);
    Utils.SetOptionTexts(buttons, cur, true);

    for (int i = 0; i < buttons.Length; i++)
    {
      buttons[i].gameObject.SetActive(false);
    }

    yield return StartCoroutine(PlayAudioByName(cur[1], waitAfter: 1f));

    for (int i = 0; i < buttons.Length; i++)
    {
      buttons[i].gameObject.SetActive(true);
      buttons[i].gameObject.GetComponent<Image>().color = Color.white;
      yield return StartCoroutine(PlayAudioByName(cur[2 + i], waitAfter: i < buttons.Length - 1 ? 0.5f : 0f));
      buttons[i].gameObject.GetComponent<Image>().color = Color.grey;
    }

    for (int i = 0; i < buttons.Length; i++)
      buttons[i].gameObject.GetComponent<Image>().color = Color.white;
    Utils.SetButtonsEnabled(buttons, true);
    start_timer = Time.time;
  }

  private IEnumerator PlayAudioByName(string audioName, float waitAfter = 0.5f)
  {
    AudioClip clip = string.IsNullOrEmpty(audioName) ? null : clips.FirstOrDefault(c => c != null && c.name == audioName);
    yield return StartCoroutine(LoadAudioR(clip, audioSource));

    if (waitAfter > 0f)
    {
      yield return new WaitForSeconds(waitAfter);
    }
  }

  private IEnumerator StopAudio()
  {
    for (float v = 0.2f; v >= 0.01f; v -= 0.01f)
    {
      audioSource.volume = v;
      yield return new WaitForSeconds(0.005f);
    }
    yield return new WaitForSeconds(0.1f);
    audioSource.Stop();
    audioSource.volume = 1f;
  }

  public IEnumerator LoadAudioR(AudioClip audioClip, AudioSource audioSource)
  {
    if (audioClip == null) { Debug.LogWarning("LoadAudioR: audioClip is null"); yield break; }

    float len = audioClip.length;

    yield return new WaitForSeconds(1f);
    Debug.Log($"PlayClip | audioClipLength: {len}");

    audioSource.clip = audioClip;
    audioSource.Play();
    yield return new WaitForSeconds(len);
    yield return StartCoroutine(StopAudio());
  }

  public void checkAnswer(string selectedBtn)
  {
    if (isHandlingAnswer) return;
    isHandlingAnswer = true;
    StartCoroutine(CheckAnswerCoroutine(selectedBtn));
  }

  private IEnumerator CheckAnswerCoroutine(string selectedBtn)
  {
    if (qNum >= sessionQuestionCount)
    {
      isHandlingAnswer = false;
      StartCoroutine(updateQuestion());
      yield break;
    }

    string[] cur = QAList[qNum];
    int selectedIdx = selectedBtn == "btn_1" ? 0 : selectedBtn == "btn_2" ? 1 : 2;

    string selectedOptText = cur[2 + selectedIdx];
    string correctOptText = cur[5];
    bool correct = selectedOptText == correctOptText;

    // Special case with 2 ans
    if (cur.Length > 6 && !correct)
    {
      correctOptText = cur[6];
      correct = selectedOptText == correctOptText;
      if (!correct) correctOptText = cur[5]; // reset to original correct answer for feedback display
    }

    feedback.SetActive(true);
    feedback.GetComponent<Feedback>().Show(correct);
    totalScore += correct ? 1 : 0;

    float time = Time.time - start_timer;
    totalTime += time;

    yield return new WaitForSeconds(1.5f);
    if (!correct)
    {
      if (LevelManager.Instance.level >= 0)
      {
        if (wrongAttemptList == null)
          wrongAttemptList = new string[0][];
        var wrongList = wrongAttemptList.ToList();
        wrongList.Add(QAList[qNum]);
        wrongAttemptList = wrongList.ToArray();
      }
    }
    answerTitle.SetActive(true);
    questionText.transform.Find("UnderScore").Find("CorrectText").GetComponent<TextMeshProUGUI>().text = correctOptText;
    questionText.transform.Find("UnderScore").Find("CorrectText").gameObject.SetActive(true);
    string audioName = QAList[qNum][1].Replace("______", correctOptText).Trim();
    AudioClip clip = string.IsNullOrEmpty(audioName) ? null : clips.FirstOrDefault(c => c != null && c.name == audioName);
    yield return StartCoroutine(LoadAudioR(clip, audioSource));
    questionText.transform.Find("UnderScore").Find("CorrectText").gameObject.SetActive(false);
    answerTitle.SetActive(false);

    AddBackendResult(new JObject
        {
        { "userChoice", selectedOptText },
        { "correctChoice", correctOptText },
        { "score", correct ? 1 : 0 },
        { "time", time },
        { "question", string.Join("|", QAList[qNum]) },
        });

    if (adaptiveIrt != null) adaptiveIrt.RecordResponse(BuildAdaptiveItemId(QAList[qNum]), correct ? 1 : -1, time, GameName);
    qNum++;
    isHandlingAnswer = false;
    StartCoroutine(updateQuestion());
  }
  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length == 0) return "";
    return $"{GameName}::{row[0]}";
  }

  private void SelectNextAdaptiveQuestion()
  {
    if (adaptiveIrt == null) return;

    float bestDistance = float.MaxValue;
    int selectedLevel = GetQuestionLevel(QAList[qNum]);
    for (int level = 1; level <= DifficultyCount; level++)
    {
      string[][] candidates = QAList
        .Skip(qNum)
        .Where(row => GetQuestionLevel(row) == level)
        .ToArray();
      if (candidates.Length == 0) continue;

      AdaptiveItemDecision decision = adaptiveIrt.ApplyToRows(
        gameName,
        level,
        0,
        candidates.Length,
        candidates,
        BuildAdaptiveItemId,
        GameName);
      if (decision == null || string.IsNullOrEmpty(decision.itemId)) continue;

      float distance = Mathf.Abs(decision.predictedSuccess - TargetSuccessProbability);
      if (distance < bestDistance)
      {
        bestDistance = distance;
        selectedLevel = level;
      }
    }

    // Reapply to the shared remaining bank to move the selected item into qNum and retain its level for response scoring.
    adaptiveIrt.ApplyToRows(
      gameName,
      selectedLevel,
      qNum,
      sessionQuestionCount,
      QAList,
      BuildAdaptiveItemId,
      GameName);
  }

  private int GetQuestionLevel(string[] row)
  {
    if (row == null || row.Length == 0) return -1;
    string[] idParts = row[0].Split('_');
    return idParts.Length > 2 && int.TryParse(idParts[2], out int questionLevel)
      ? questionLevel
      : -1;
  }
}
