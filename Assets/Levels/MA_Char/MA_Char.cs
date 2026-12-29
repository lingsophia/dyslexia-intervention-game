using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using AdaptiveIRT;

public class MA_Char : LevelBehaviour
{
  public AudioSource audioSource;
  public TextMeshProUGUI qNumText;
  public TextMeshProUGUI instructionText;
  public TextMeshProUGUI questionText;
  public int totalScore = 0;
  public float totalTime = 0;
  public GameObject feedback, answerTitle;
  public Panel panel;
  public GameObject btn_1, btn_2, btn_3;
  public CompleteModal modal;

  private int qNum = 0;
  private string[][] QAList;
  private GameObject[] buttons;
  private bool isHandlingAnswer = false;

  private List<AudioClip> clips = new List<AudioClip>();
  private List<AudioClip> feedbackClips = new List<AudioClip>();
  private int lvl = 1;
  private string gameName = "MA_Char";
  private AdaptiveIrtRuntimeBridge adaptiveIrt;

  private float start_timer = 0f;
  private string[] choiceTrial = new string[] { };
  private int attempt;
  private bool isFirstTry = true;
  private int currentAttemptNumber = 0;
  private bool isFreeMode = false;

  private HashSet<int> attemptedQuestionIndices = new HashSet<int>();

  private struct LevelSettings
  {
    public bool playOptAudio, reattempt, feedback, showQuestionText, showOptText;
    public string levelInstruction;
  }

  private static readonly LevelSettings[] levelSettings = new LevelSettings[]
  {
        new LevelSettings { playOptAudio = true, reattempt = false, feedback = true, showQuestionText = true, showOptText = true, levelInstruction = "正確字詞" },
        new LevelSettings { playOptAudio = true, reattempt = true, feedback = true, showQuestionText = false, showOptText = false, levelInstruction = "不同字詞" },
        new LevelSettings { playOptAudio = true, reattempt = false, feedback = true, showQuestionText = true, showOptText = true, levelInstruction = "不同詞類" },
        new LevelSettings { playOptAudio = false, reattempt = false, feedback = true, showQuestionText = true, showOptText = true, levelInstruction = "不同發音" }
  };
  int[][] c = new int[][] {
        new int[] {0, /*1,*/ 2, 3, 0},
        new int[] {/*0,*/ 1, 2, 3, 1},
        new int[] {0, 1, 2, /*3,*/ 2},
        new int[] {0, 1, /*2,*/ 3, 3},
    };

  private LevelSettings CurrentLevel => levelSettings[lvl - 1];

  protected override void Start()
  {
    base.Start();
    audioSource = gameObject.AddComponent<AudioSource>();
    buttons = new[] { btn_1, btn_2, btn_3 };

    lvl = (LevelManager.Instance != null && LevelManager.Instance.level > 0) ? LevelManager.Instance.level + 1 : 1;
    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "MA_Char";

    // L1-L3 have option audio; L4 has no option audio.
    int optionAudioLvl = (lvl == 4) ? 3 : lvl;
    clips = Resources.LoadAll<AudioClip>($"{gameName}/L{optionAudioLvl}")
        .Where(c => c != null).GroupBy(c => c.name).Select(g => g.First()).ToList();

    string feedbackFolder = (lvl == 3) ? "L3_Feedback"
        : (lvl == 4) ? "L4_Feedback"
        : null;
    if (feedbackFolder != null)
    {
      feedbackClips = Resources.LoadAll<AudioClip>($"{gameName}/{feedbackFolder}")
          .Where(c => c != null).GroupBy(c => c.name).Select(g => g.First()).ToList();
    }
  }

  protected override void StartGame()
  {
    Debug.Log("MA_Char StartGame");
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
    attempt = LevelManager.Instance.attempt + 1;
    string vFile = (lvl == 4) ? $"{gameName}/V5" : $"{gameName}/V{lvl}";
    QAList = Utils.LoadQuestions(vFile, randomization: false);
    if (lvl == 4)
    {
      QAList = Get3out4(QAList);
    }
    if (isFreeMode && QAList != null)
    {
      QAList = QAList.OrderBy(_ => UnityEngine.Random.value).ToArray();
    }
    QAList = Utils.Permutate(QAList, 2, 3);
    if (!isFreeMode && LevelManager.Instance != null && LevelManager.Instance.level >= 0)
      adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);
    instructionText.text = CurrentLevel.levelInstruction;
    start_timer = Time.time;

    Debug.Log(string.Join("\n", QAList.Select((v, i) => $"{i}:\t" + string.Join("\t", v)).ToArray()));
    SetBackendData(new JObject { { "maxScore", QAList != null ? QAList.Length : 0 } });
    StartCoroutine(updateQuestion());
    yield return null;
  }

  IEnumerator updateQuestion()
  {
    isFirstTry = true;
    currentAttemptNumber = 0;
    Utils.SetButtonsEnabled(buttons, false);
    if (QAList == null || QAList.Length == 0)
    {
      Debug.Log("No more questions or no questions loaded.");
      yield break;
    }
    if (qNum >= QAList.Length)
    {
      Debug.Log("All questions completed.");
      modal.ShowText((float)totalScore / (QAList != null ? QAList.Length : 1));
      SetBackendData(new JObject
            {
                { "completed", true },
                { "totalScore", totalScore },
                { "maxScore", QAList != null ? QAList.Length : 0 },
                { "totalTime", totalTime }
            });
      SendBackendData(!isFreeMode);
      yield break;
    }

    if (adaptiveIrt != null && !isFreeMode) adaptiveIrt.ApplyToRows(gameName, lvl, qNum, QAList.Length, QAList, BuildAdaptiveItemId, GameName);

    yield return new WaitForSeconds(1f);
    string[] cur = QAList[qNum];
    Utils.SetOptionTexts(buttons, cur, false);

    // Get the non-correct word's pos in cur[5]
    int pos = 1 - cur[5].IndexOf(cur[1]);

    for (int i = 0; i < buttons.Length; i++)
    {
      Transform pearl = buttons[i].transform.Find("Pearl");
      pearl.gameObject.SetActive(false);
      pearl.SetAsLastSibling();
      RectTransform rectTransform = pearl.GetComponent<RectTransform>();
      rectTransform.anchoredPosition = new Vector2(Mathf.Abs(rectTransform.anchoredPosition.x) * (pos == 1 ? -1 : 1), rectTransform.anchoredPosition.y);
    }

    questionText.gameObject.SetActive(CurrentLevel.showQuestionText);
    questionText.text = cur[1];

    qNumText.text = $"第 {qNum + 1} / {QAList.Length} 題";
    if (CurrentLevel.playOptAudio)
      yield return StartCoroutine(PlayQuestionAudio(cur, 3));
    Utils.SetOptionTexts(buttons, cur, CurrentLevel.showOptText);
    Utils.SetButtonsEnabled(buttons, true);
    start_timer = Time.time;
  }

  private IEnumerator PlayQuestionAudio(string[] cur, int count)
  {
    for (int pc = 0; pc < count; pc++)
    {
      string audioName = (cur.Length > pc + 2) ? cur[pc + 2] : null;
      AudioClip clip = string.IsNullOrEmpty(audioName) ? null : clips.FirstOrDefault(c => c != null && c.name == audioName);
      if (clip == null) { Debug.LogWarning($"MA_Char: no audio for playCount {pc}"); continue; }
      yield return StartCoroutine(LoadAudioR(clip, audioSource, pc));
    }
  }

  public void checkAnswer(string selectedBtn)
  {
    if (isHandlingAnswer) return;
    isHandlingAnswer = true;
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

    Utils.SetButtonsEnabled(buttons, false);

    string[] cur = QAList[qNum];
    int selectedIdx = selectedBtn == "btn_1" ? 0 : selectedBtn == "btn_2" ? 1 : 2;
    GameObject selected = buttons[selectedIdx];

    string selectedOptText = cur[2 + selectedIdx];
    string correctOptText = cur[5];

    bool correct = selectedOptText == correctOptText;
    bool isFirstAttempt = attemptedQuestionIndices.Add(qNum);
    currentAttemptNumber++;
    selected.transform.Find(correct ? "correctAnimation" : "wrongAnimation").gameObject.SetActive(true);
    choiceTrial = choiceTrial.Append(selectedOptText).ToArray();
    feedback.SetActive(true);
    feedback.GetComponent<Feedback>().Show(correct);
    totalScore += (correct && isFirstAttempt) ? 1 : 0;

    float time = Time.time - start_timer;
    totalTime += time;

    AddBackendResult(new JObject
        {
        { "userChoice", selectedOptText },
        { "correctChoice", correctOptText },
        { "score", correct ? 1 : 0 },
        { "time", time },
        { "question", string.Join("|", QAList[qNum]) },
        { "choiceTrial", string.Join("|", choiceTrial) }
        });
    if (adaptiveIrt != null && !isFreeMode) adaptiveIrt.RecordAttempt(BuildAdaptiveItemId(QAList[qNum]), correct ? 1 : -1, time, isFirstAttempt, currentAttemptNumber, GameName);



    yield return new WaitForSeconds(1f);
    selected.transform.Find("correctAnimation").gameObject.SetActive(false);
    selected.transform.Find("wrongAnimation").gameObject.SetActive(false);

    // Show Pearl for level 2
    if (lvl == 2)
      foreach (var button in buttons)
        button.transform.Find("Pearl").gameObject.SetActive(true);

    if (correct || !CurrentLevel.reattempt)
    {
      questionText.gameObject.SetActive(true);
      Utils.SetOptionTexts(buttons, cur, true);

      if (CurrentLevel.feedback)
      {
        answerTitle.SetActive(true);
        int playCount = cur[2] == correctOptText ? 0 : (cur[3] == correctOptText) ? 1 : 2;
        int qIdNum = ParseQuestionNumber(cur[0]);
        if (lvl == 3)
        {
          yield return StartCoroutine(PlayFeedbackPair($"MA_Char_L3_{qIdNum:D2}", correct, playCount));
        }
        else if (lvl == 4)
        {
          // Match Get3out4: letter is the original 4-option slot kept as correct (A-D).
          char letter = (char)('A' + c[(qNum + attempt) % 4][3]);
          yield return StartCoroutine(PlayFeedbackPair($"MA_Char_L4_{qIdNum:D2}{letter}", correct, playCount));
        }
        else
        {
          if (lvl == 2)
            foreach (var button in buttons)
              button.transform.Find("optionText").SetAsLastSibling();
          AudioClip clip = string.IsNullOrEmpty(correctOptText) ? null : clips.FirstOrDefault(c => c != null && c.name == correctOptText);
          if (clip == null) { Debug.LogWarning($"MA_Char: no audio for answer audio"); yield return PLayShellFeedback(1f, playCount); }
          else yield return StartCoroutine(LoadAudioR(clip, audioSource, playCount, isAnswerAudio: true));
        }
        answerTitle.SetActive(false);
      }

      qNum++;
      isHandlingAnswer = false;

      StartCoroutine(updateQuestion());
    }
    else
    {
      if ((lvl == 2) && isFirstTry) // For level 2
      {
        isFirstTry = false;
        for (int pc = 0; pc < 3; pc++)
        {
          string audioName = (cur.Length > pc + 2) ? cur[pc + 2] : null;
          AudioClip clip = string.IsNullOrEmpty(audioName) ? null : clips.FirstOrDefault(c => c != null && c.name == audioName);
          if (clip == null) { Debug.LogWarning($"MA_Char: no audio for playCount {pc}"); continue; }
          yield return StartCoroutine(LoadAudioR(clip, audioSource, pc, true));
        }
      }
      yield return new WaitForSeconds(1f);
      isHandlingAnswer = false;
      Utils.SetButtonsEnabled(buttons, true);
    }
  }

  private int ParseQuestionNumber(string questionId)
  {
    if (string.IsNullOrEmpty(questionId)) return 0;
    string[] parts = questionId.Split('_');
    int.TryParse(parts[parts.Length - 1], out int qIdNum);
    return qIdNum;
  }

  private IEnumerator PlayFeedbackPair(string baseName, bool correct, int playCount)
  {
    AudioClip mainClip = feedbackClips.FirstOrDefault(c => c != null && c.name == baseName);
    AudioClip detailClip = feedbackClips.FirstOrDefault(c => c != null && c.name == $"{baseName}_Feedback");

    if (!correct)
    {
      if (mainClip != null)
        yield return StartCoroutine(LoadAudioR(mainClip, audioSource, playCount, isAnswerAudio: true));
      else
        Debug.LogWarning($"MA_Char: no feedback audio {baseName}");
    }

    if (detailClip != null)
      yield return StartCoroutine(LoadAudioR(detailClip, audioSource, playCount, isAnswerAudio: true));
    else
      Debug.LogWarning($"MA_Char: no feedback detail audio {baseName}_Feedback");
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

  public IEnumerator LoadAudioR(AudioClip audioClip, AudioSource audioSource, int playCount = -1, bool isAnswerAudio = false)
  {
    if (audioClip == null) { Debug.LogWarning("LoadAudioR: audioClip is null"); yield break; }

    float len = audioClip.length;

    yield return new WaitForSeconds(1f);

    GameObject btn = playCount >= 0 && playCount < buttons.Length ? buttons[playCount] : null;

    audioSource.clip = audioClip;
    audioSource.Play();
    yield return StartCoroutine(PLayShellFeedback(len, playCount));
    yield return StartCoroutine(StopAudio());
    btn.transform.Find("optionText").gameObject.SetActive(isAnswerAudio || CurrentLevel.showOptText);
  }

  private IEnumerator PLayShellFeedback(float len, int playCount = -1)
  {
    GameObject btn = playCount >= 0 && playCount < buttons.Length ? buttons[playCount] : null;
    GameObject animObj = btn?.transform.Find("NoAnimation")?.gameObject;
    Animation anim = animObj.GetComponent<Animation>();
    if (animObj != null && anim != null)
    {
      animObj.SetActive(false);
      anim.enabled = true;
      animObj.SetActive(true);
    }
    yield return new WaitForSeconds(len);
    anim.enabled = false;
  }

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length == 0) return "";
    return $"{GameName}::{row[0]}";
  }

  public string[][] Get3out4(string[][] curA_2)
  {
    string[][] mcList = curA_2;

    for (int i = 0; i < curA_2.Length; i++)
    {
      string[] L0 = curA_2[i].SubArray(2, 4);
      // UnityEngine.Debug.Log((i + attempt) % 4);
      L0 = L0.Select((x, k) => L0[c[(i + attempt) % 4][k]]).ToArray();
      // Debug.Log(string.Join("/", L0));

      for (int j = 2; j < 6; j++)
      {
        mcList[i][j] = L0[j - 2];
      }
    }
    return mcList;
  }
}
