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

public class OPC_2_Pick : LevelBehaviour
{
  private const int IrtLevelCount = 3;
  private const int ChallengeQuestionCount = 23;
  private const float TargetSuccessProbability = 0.7f;

  public AudioSource audioSource;
  public GameObject OrangeAnimation;
  private string gameName = "OPC_2_Pick";
  private AdaptiveIrtRuntimeBridge adaptiveIrt;
  public UnityEngine.UI.Button Btn_1, Btn_2, Btn_3;
  public GameObject orange1, orange2, orange3;
  public GameObject QABox_B, QABox_L, QABox_R, QABox_T, correctAnswer, correctAnswerInAnimation;
  public TextMeshProUGUI qNumText;
  public GameObject bird, QABox;

  // timing/recording
  private List<AudioClip> clips = new List<AudioClip>();
  public static float start_timer = 0f;
  public int totalScore = 0;
  public float totalTime = 0;
  public static string RecordedTime = "";
  public GameObject feedback;
  private string imagePathR;
  private string[][] questionBank;
  private string[][] QAList;
  private HashSet<string> selectedQuestionIds = new HashSet<string>();
  private int qNum = 0;
  private int sessionQuestionCount;
  private bool isFreeMode;
  public GameObject currentActiveBox;
  public Button currentSelectedButton;
  private List<string> dragOperations = new List<string>(); // Track drag operations
  private bool isHandlingAnswer = false;
  private HashSet<int> attemptedQuestionIndices = new HashSet<int>();
  private int currentAttemptNumber = 0;
  public CompleteModal modal;

  protected override void Start()
  {
    base.Start();
    audioSource = gameObject.AddComponent<AudioSource>();

    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "OPC_2_Pick";

    clips = Resources.LoadAll<AudioClip>($"{gameName}/audio")
        .Where(c => c != null).GroupBy(c => c.name).Select(g => g.First()).ToList();
  }

  protected override void StartGame()
  {
    Debug.Log("OPC_2_Pick StartGame");
    SetBackendData(new JObject
    {
    { "completed", false },
    });
    StartCoroutine(InitAndStart());
  }

  private IEnumerator InitAndStart()
  {
    string gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "OPC_2_Pick";
    this.gameName = gameName;
    imagePathR = $"{gameName}/image";

    isFreeMode = LevelManager.Instance != null && LevelManager.Instance.isFreeMode;
    string[][] rows = JsonConvert.DeserializeObject<string[][]>(LoadJson($"{gameName}/Data"));
    if (rows == null
      || rows.Length == 0
      || rows.Length % IrtLevelCount != 0
      || rows.Any(row => row == null || row.Length < 8))
      throw new System.InvalidOperationException($"{gameName}/Data.json must contain three equally sized level banks with at least eight fields per row.");

    // Keep stable item IDs aligned with the existing model's original level and row numbering.
    int questionsPerLevel = rows.Length / IrtLevelCount;
    questionBank = new string[rows.Length][];
    for (int index = 0; index < rows.Length; index++)
    {
      int irtLevel = index / questionsPerLevel + 1;
      int itemNumber = index % questionsPerLevel + 1;
      questionBank[index] = rows[index].Concat(new[] { $"opc2_{irtLevel}_{itemNumber}" }).ToArray();
    }

    questionBank = Utils.Permutate(questionBank, 2, 3);
    ShuffleQuestionBank();
    sessionQuestionCount = isFreeMode ? questionBank.Length : Mathf.Min(ChallengeQuestionCount, questionBank.Length);
    QAList = new string[sessionQuestionCount][];
    selectedQuestionIds.Clear();
    adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);
    start_timer = Time.time;

    // Make buttons draggable
    foreach (var btn in new[] { Btn_1, Btn_2, Btn_3 })
    {
      if (btn != null && btn.gameObject.GetComponent<DraggableButtonOPC_2_Pick>() == null)
      {
        var db = btn.gameObject.AddComponent<DraggableButtonOPC_2_Pick>();
        db.parent = this;
      }
    }

    Debug.Log($"OPC_2_Pick loaded {questionBank.Length} questions from {gameName}/Data.json; session length={sessionQuestionCount}.");
    SetBackendData(new JObject
    {
      { "maxScore", sessionQuestionCount },
      { "mode", isFreeMode ? "free" : "challenge" }
    });

    // start first question
    StartCoroutine(updateQuestion());
    yield return null;
  }

  IEnumerator updateQuestion()
  {
    if (QAList == null || QAList.Length == 0)
    {
      Debug.Log("No more questions or no questions loaded.");
      yield break;
    }
    else if (!isFreeMode && qNum >= sessionQuestionCount)
    {
      Debug.Log("All questions completed.");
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
    else if (isFreeMode && qNum >= QAList.Length)
    {
      // Start a new free-mode pass only after every bank item has been used once.
      selectedQuestionIds.Clear();
      ShuffleQuestionBank();
      qNum = 0;
      attemptedQuestionIndices.Clear();
    }

    foreach (var orange in new[] { orange1, orange2, orange3 })
    {
      orange.SetActive(false);
    }

    SelectNextQuestion();

    yield return new WaitForSeconds(1f);

    // Reset selection for new question
    currentSelectedButton = null;
    correctAnswer.SetActive(false);
    dragOperations.Clear(); // Clear operations for new question
    currentAttemptNumber = 0;

    string[] cur = QAList[qNum];
    string position = cur[0];

    var positionBoxes = new Dictionary<string, GameObject>
        {
            {"B", QABox_B},
            {"L", QABox_L},
            {"R", QABox_R},
            {"T", QABox_T}
        };

    foreach (var kvp in positionBoxes)
    {
      kvp.Value.SetActive(kvp.Key == position);
      if (kvp.Key == position)
      {
        currentActiveBox = kvp.Value;
        setImage(currentActiveBox.transform.Find("Q")?.gameObject, cur[1]);
        var img = currentActiveBox.transform.Find("A")?.gameObject.GetComponent<Image>();
        img.sprite = null;
        img.color = new Color(1f, 1f, 1f, 0f);
        setImage(Btn_1.gameObject, cur[2]);
        setImage(Btn_2.gameObject, cur[3]);
        setImage(Btn_3.gameObject, cur[4]);
      }
    }

    foreach (var orange in new[] { orange1, orange2, orange3 })
    {
      orange.SetActive(true);
    }

    qNumText.text = "第 " + (qNum + 1).ToString() + " / " + sessionQuestionCount.ToString() + " 題";
    qNumText.gameObject.SetActive(true);

    // Disable draggable components before audio
    foreach (var btn in new[] { Btn_1, Btn_2, Btn_3 })
    {
      if (btn != null)
      {
        var drag = btn.gameObject.GetComponent<DraggableButtonOPC_2_Pick>();
        if (drag != null) drag.enabled = false;
      }
    }

    string audioName = cur[6];
    AudioClip clip = string.IsNullOrEmpty(audioName) ? null : clips.FirstOrDefault(c => c != null && c.name == audioName);
    yield return StartCoroutine(LoadAudioR(clip, audioSource));
    isHandlingAnswer = false;

    // Enable draggable components after audio
    foreach (var btn in new[] { Btn_1, Btn_2, Btn_3 })
    {
      if (btn != null)
      {
        var drag = btn.gameObject.GetComponent<DraggableButtonOPC_2_Pick>();
        if (drag != null) drag.enabled = true;
      }
    }

    start_timer = Time.time;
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
    bird.GetComponent<Animation>().enabled = true;
    bird.SetActive(false);
    bird.SetActive(true);
    yield return new WaitForSeconds(len);
    yield return StartCoroutine(StopAudio());
    bird.GetComponent<Animation>().enabled = false;
  }

  public void setImage(GameObject go, string imgName)
  {
    if (string.IsNullOrEmpty(imgName))
    {
      var img = go.GetComponent<Image>();
      if (img != null)
      {
        img.sprite = null;
        img.color = new Color(img.color.r, img.color.g, img.color.b, 0f);
      }
      return;
    }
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

  public void RecordDragOperation(string buttonName, string targetSlot, float dragStartTime)
  {
    float elapsedTime = dragStartTime - start_timer;
    string operation = $"{buttonName}->{targetSlot}@{elapsedTime:F2}s";
    dragOperations.Add(operation);
    Debug.Log($"Drag recorded: {operation}");
    List<GameObject> buttons = new List<GameObject> { Btn_1.gameObject, Btn_2.gameObject, Btn_3.gameObject };
    List<GameObject> orangeList = new List<GameObject> { orange1, orange2, orange3 };
    for (int i = 0; i < buttons.Count; i++)
    {
      if (buttons[i].GetComponent<Image>().sprite.name == buttonName)
      {
        orangeList[i].SetActive(false);
      }
      else
      {
        orangeList[i].SetActive(true);
      }
    }
  }

  public void checkAnswer()
  {
    if (isHandlingAnswer)
      return;
    isHandlingAnswer = true;

    if (currentSelectedButton == null)
    {
      Debug.Log("No option selected.");
      isHandlingAnswer = false;
      return;
    }
    if (!isFreeMode && qNum >= sessionQuestionCount)
    {
      StartCoroutine(updateQuestion());
      isHandlingAnswer = false;
      return;
    }

    string selectedImgName = currentSelectedButton.GetComponent<Image>().sprite.name;
    string correctImgName = QAList[qNum][5];

    bool isCorrect = string.Equals(selectedImgName, correctImgName, System.StringComparison.OrdinalIgnoreCase);
    bool isFirstAttempt = attemptedQuestionIndices.Add(qNum);
    currentAttemptNumber++;

    feedback.SetActive(true);
    feedback.GetComponent<Feedback>().Show(isCorrect);
    totalScore += (isCorrect && isFirstAttempt) ? 1 : 0;

    float time = Time.time - start_timer;
    totalTime += time;

    AddBackendResult(new JObject
        {
        { "userChoice", selectedImgName },
        { "correctChoice", correctImgName },
        { "score", isCorrect ? 1 : 0 },
        { "time", time },
        { "question", string.Join("|", QAList[qNum]) },
        { "choiceTrial", string.Join("|", dragOperations) }
        }, isCorrect);
    if (adaptiveIrt != null && !isFreeMode)
      adaptiveIrt.RecordAttempt(BuildAdaptiveItemId(QAList[qNum]), isCorrect ? 1 : -1, time, isFirstAttempt, currentAttemptNumber, GameName);

    StartCoroutine(PlayOrangeAnimation(isCorrect));
  }

  private void ShuffleQuestionBank()
  {
    questionBank = questionBank
      .OrderBy(_ => UnityEngine.Random.value)
      .ToArray();
  }

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length == 0) return "";
    return $"{GameName}::{row[row.Length - 1]}";
  }

  private void SelectNextQuestion()
  {
    if (qNum >= QAList.Length) return;

    float bestDistance = float.MaxValue;
    string selectedItemId = null;
    List<string[]> availableRows = questionBank
      .Where(row => !selectedQuestionIds.Contains(BuildAdaptiveItemId(row)))
      .ToList();

    if (availableRows.Count == 0)
    {
      throw new System.InvalidOperationException($"{gameName} has no unselected question remaining in Data.json.");
    }

    if (adaptiveIrt != null)
    {
      for (int level = 1; level <= IrtLevelCount; level++)
      {
        string[][] candidates = availableRows
          .Where(row => GetQuestionLevel(row) == level)
          .Select(row => row.ToArray())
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
          selectedItemId = decision.itemId;
        }
      }
    }

    if (string.IsNullOrEmpty(selectedItemId))
    {
      selectedItemId = BuildAdaptiveItemId(availableRows[UnityEngine.Random.Range(0, availableRows.Count)]);
    }

    string[] selectedRow = availableRows.FirstOrDefault(row => BuildAdaptiveItemId(row) == selectedItemId);
    if (selectedRow == null)
      throw new System.InvalidOperationException($"{gameName} selected an item that is not present in Data.json: {selectedItemId}");

    // Restrict the bridge to the selected item so it records responses against that item's actual model level.
    if (adaptiveIrt != null)
    {
      int selectedLevel = GetQuestionLevel(selectedRow);
      string[][] selectedLevelRows = availableRows
        .Where(row => GetQuestionLevel(row) == selectedLevel)
        .Select(row => row.ToArray())
        .ToArray();
      adaptiveIrt.ApplyToRows(
        gameName,
        selectedLevel,
        0,
        selectedLevelRows.Length,
        selectedLevelRows,
        BuildAdaptiveItemId,
        GameName);
    }

    QAList[qNum] = selectedRow.ToArray();
    selectedQuestionIds.Add(selectedItemId);
  }

  private int GetQuestionLevel(string[] row)
  {
    if (row == null || row.Length == 0) return -1;
    string[] itemIdParts = row[row.Length - 1].Split('_');
    return itemIdParts.Length > 2 && int.TryParse(itemIdParts[1], out int level)
      ? level
      : -1;
  }

  private IEnumerator PlayOrangeAnimation(bool isCorrect)
  {

    // Play orange animation
    if (OrangeAnimation != null)
    {
      OrangeAnimation.SetActive(true);
      var anim = OrangeAnimation.GetComponent<Animation>();
      if (anim != null)
      {
        QABox.SetActive(false);
        if (isCorrect)
        {
          correctAnswerInAnimation.GetComponent<Text>().text = QAList[qNum][7];
          setImage(currentActiveBox.transform.Find("A").gameObject, "");
          setImage(currentActiveBox.transform.Find("Q").gameObject, "");

          correctAnswer.GetComponent<Text>().text = QAList[qNum][7];
          correctAnswer.SetActive(true);

        }
        anim.Play(isCorrect ? "correctAnimation" : "wrongAnimation");
      }
    }

    yield return new WaitForSeconds(1f);

    QABox.SetActive(true);

    correctAnswerInAnimation.GetComponent<Text>().text = "";
    OrangeAnimation.SetActive(false);
    if (isCorrect)
    {
      qNum++;
      StartCoroutine(updateQuestion());
    }
    else
    {
      string audioName = QAList[qNum][6];
      AudioClip clip = string.IsNullOrEmpty(audioName) ? null : clips.FirstOrDefault(c => c != null && c.name == audioName);
      yield return StartCoroutine(LoadAudioR(clip, audioSource));
      isHandlingAnswer = false;
    }

  }
}
