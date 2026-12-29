using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using AdaptiveIRT;

public class OR_Sub : LevelBehaviour
{
  public UnityEngine.UI.Button Btn_1, Btn_2, Btn_3, Btn_4;
  public GameObject LR5, LR2, LR3, TB2, TB3, TB4, answerTitle;
  public TextMeshProUGUI qNumText;
  public TextMeshProUGUI instructionText;
  public Image correctText;
  public int totalScore = 0;
  public float totalTime = 0;

  // timing/recording
  public static float start_timer = 0f;
  public static string RecordedTime = "";
  public GameObject feedback;
  private string[][] QAList;
  private string[][] wrongAttemptList;
  private int qNum = 0;
  public GameObject currentActiveBox;
  public Button currentSelectedButton;
  private string assignOrder = ""; // added: records Btn_1..Btn_4 assignment order (name or "empty")
  private List<string> dragOperations = new List<string>(); // Track drag operations
  public CompleteModal modal;
  private bool isHandlingAnswer = false;
  private const int DifficultyCount = 2;
  private const int ChallengeQuestionCount = 23;
  private const float TargetSuccessProbability = 0.7f;

  private int sessionQuestionCount;
  private bool isFreeMode;
  private string gameName = "OR_Sub";
  private AdaptiveIrtRuntimeBridge adaptiveIrt;
  public int numOptions = 0; // Number of options in current question
  private static PlayerJson guest => PlayerJson.Instance;

  protected override void StartGame()
  {
    Debug.Log("OR_Sub StartGame");
    SetBackendData(new JObject
        {
        { "completed", false },
        });
    StartCoroutine(InitAndStart());
  }

  private IEnumerator InitAndStart()
  {
    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "OR_Sub";
    isFreeMode = LevelManager.Instance != null && LevelManager.Instance.isFreeMode;
    if (LevelManager.Instance != null && LevelManager.Instance.level < 0)
    {

      var wrongAttemptDict = JsonConvert.DeserializeObject<Dictionary<string, JArray>>(guest["WrongAttemptData"]);
      var key = "OR_Sub|" + (-LevelManager.Instance.level).ToString();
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
      string[][] l1 = Utils.LoadQuestions($"{gameName}/L1", randomization: false, offset: 2, numOpt: 3);
      string[][] l2 = Utils.LoadQuestions($"{gameName}/L2", randomization: false, offset: 2, numOpt: 4);
      QAList = (l1 ?? new string[0][]).Concat(l2 ?? new string[0][]).OrderBy(_ => UnityEngine.Random.value).ToArray();
    }

    sessionQuestionCount = (LevelManager.Instance != null && LevelManager.Instance.level < 0)
      ? (QAList != null ? QAList.Length : 0)
      : (isFreeMode ? (QAList != null ? QAList.Length : 0) : Mathf.Min(ChallengeQuestionCount, QAList != null ? QAList.Length : 0));

    if (LevelManager.Instance == null || LevelManager.Instance.level >= 0)
      adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);

    start_timer = Time.time;

    // Make buttons draggable
    foreach (var btn in new[] { Btn_1, Btn_2, Btn_3, Btn_4 })
    {
      if (btn != null && btn.gameObject.GetComponent<DraggableButtonOR_Sub>() == null)
      {
        var db = btn.gameObject.AddComponent<DraggableButtonOR_Sub>();
        db.parent = this;
      }
    }

    Debug.Log(string.Join("\n", QAList.Select((v, i) => $"{i}:\t" + string.Join("\t", v)).ToArray()));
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
    else if (qNum >= sessionQuestionCount)
    {
      Debug.Log("All questions completed.");
      if (!isFreeMode)
      {
        if (wrongAttemptList != null && wrongAttemptList.Length > 0)
        {
          AddWrongAttempt(wrongAttemptList);
        }
        else
        {
          RemoveWrongAttempt();
        }
      }
      modal.ShowText((float)totalScore / (sessionQuestionCount > 0 ? sessionQuestionCount : 1));
      SetBackendData(new JObject
            {
                { "completed", true },
                { "totalScore", totalScore },
                { "maxScore", sessionQuestionCount },
                { "totalTime", totalTime }
            });
      SendBackendData(!isFreeMode);
      yield break;
    }

    if (!isFreeMode) SelectNextAdaptiveQuestion();

    yield return new WaitForSeconds(1f);

    // Reset selection for new question
    currentSelectedButton = null;
    dragOperations.Clear(); // Clear operations for new question

    string[] currentQuestion = QAList[qNum];
    string position = currentQuestion[0];

    var positionBoxes = new Dictionary<string, GameObject>
        {
            { "LR5", LR5 },
            { "LR2", LR2 },
            { "LR3", LR3 },
            { "TB2", TB2 },
            { "TB3", TB3 },
            { "TB4", TB4 }
        };

    foreach (var kvp in positionBoxes)
    {
      kvp.Value.SetActive(kvp.Key == position);
      if (kvp.Key == position)
      {
        currentActiveBox = kvp.Value;

        foreach (var name in new[] { "a", "b", "c" })
        {
          var img = kvp.Value.transform.Find(name)?.Find("Image")?.GetComponent<Image>() ?? kvp.Value.transform.Find("side")?.Find(name)?.Find("Image")?.GetComponent<Image>();
          if (img != null)
          {
            img.gameObject.SetActive(true);
            img.sprite = null;
            img.color = new Color(1f, 1f, 1f, 0f);
          }
        }

        // pick 3 or 4 images from currentQuestion[1..4] and assign to Btn_1..Btn_4
        var allBtns = new[] { Btn_1, Btn_2, Btn_3, Btn_4 }.Where(b => b != null).ToList();
        foreach (var b in allBtns)
        {
          b.gameObject.SetActive(true);
          b.enabled = true;
          b.interactable = true;
        }

        // collect images from currentQuestion[1] .. currentQuestion[currentQuestion.Length - 2]
        var images = new List<string>();
        for (int i = 1; i <= currentQuestion.Length - 2; i++)
        {
          if (!string.IsNullOrEmpty(currentQuestion[i]))
            images.Add(currentQuestion[i]);
        }

        numOptions = images.Count;

        if (images.Count >= 4 && allBtns.Count >= 4)
        {
          // shuffle images and buttons, assign first 4 randomly
          var shuffledImages = images.OrderBy(_ => UnityEngine.Random.value).Take(4).ToList();
          var shuffledBtns = allBtns.OrderBy(_ => UnityEngine.Random.value).ToList();
          for (int i = 0; i < 4; i++)
          {
            var btn = shuffledBtns[i];
            var imgComp = btn.GetComponent<Image>();
            var drag = btn.gameObject.GetComponent<DraggableButtonOR_Sub>();
            setImage(btn.gameObject, shuffledImages[i]);
            if (imgComp != null && imgComp.sprite != null) imgComp.color = new Color(imgComp.color.r, imgComp.color.g, imgComp.color.b, 1f);
            if (drag != null) drag.enabled = true;
          }
        }
        else
        {
          // 3-image behavior: hide one random button, shuffle remaining buttons and images, then assign
          int excludeIndex = UnityEngine.Random.Range(0, allBtns.Count);
          var remainingBtns = allBtns.Where((b, idx) => idx != excludeIndex).OrderBy(_ => UnityEngine.Random.value).ToList();
          var shuffledImages = images.OrderBy(_ => UnityEngine.Random.value).ToList();

          // hide the excluded button
          var excludedBtn = allBtns[excludeIndex];
          var excludedDrag = excludedBtn.gameObject.GetComponent<DraggableButtonOR_Sub>();
          excludedBtn.gameObject.SetActive(false);
          excludedBtn.enabled = true;
          excludedBtn.interactable = true;
          if (excludedDrag != null) excludedDrag.enabled = false;

          // assign shuffled images to shuffled remaining buttons
          for (int i = 0; i < remainingBtns.Count && i < shuffledImages.Count; i++)
          {
            var btn = remainingBtns[i];
            var imgComp = btn.GetComponent<Image>();
            var drag = btn.gameObject.GetComponent<DraggableButtonOR_Sub>();
            setImage(btn.gameObject, shuffledImages[i]);
            if (imgComp != null && imgComp.sprite != null) imgComp.color = new Color(imgComp.color.r, imgComp.color.g, imgComp.color.b, 1f);
            if (drag != null) drag.enabled = true;
          }
        }

        // build assignOrder for Btn_1..Btn_4 in that exact order
        var orderedBtns = new[] { Btn_1, Btn_2, Btn_3, Btn_4 };
        var parts = new List<string>();
        foreach (var b in orderedBtns)
        {
          if (b == null || !b.gameObject.activeSelf)
          {
            parts.Add("empty");
            continue;
          }
          var bImg = b.GetComponent<Image>();
          parts.Add(bImg != null && bImg.sprite != null ? bImg.sprite.name : "empty");
        }
        assignOrder = string.Join("|", parts);
      }
    }

    qNumText.text = "第 " + (qNum + 1).ToString() + " / " + sessionQuestionCount.ToString() + " 題";
    qNumText.gameObject.SetActive(true);
    isHandlingAnswer = false;
    start_timer = Time.time;
    // Enable buttons
    foreach (var btn in new[] { Btn_1, Btn_2, Btn_3, Btn_4 })
    {
      UnityEngine.Debug.Log($"Button: {btn}, Has Image Component: {btn.GetComponent<Image>() != null}, Has Sprite: {btn.GetComponent<Image>()?.sprite != null}");
      if (btn != null && btn.GetComponent<Image>() != null && btn.GetComponent<Image>().sprite != null)
      {
        btn.enabled = true;
        btn.interactable = true;
        btn.GetComponent<Image>().enabled = true;
        var drag = btn.GetComponent<DraggableButtonOR_Sub>();
        if (drag != null) drag.enabled = true;
      }
    }
    // Enable slot draggables
    if (currentActiveBox != null)
    {
      var draggables = currentActiveBox.GetComponentsInChildren<DraggableButtonOR_Sub>();
      foreach (var d in draggables) d.enabled = true;
    }
  }

  public void setImage(GameObject go, string imgName, string imagePath = "RadicalComponent_Image/Unicode")
  {
    Sprite imgSprite = Resources.Load<Sprite>($"{imagePath}/{imgName}");
    if (imgSprite != null)
    {
      var img = go.GetComponent<Image>();
      if (img != null)
      {
        img.sprite = imgSprite;
        img.color = new Color(img.color.r, img.color.g, img.color.b, 1f);
        if (go.name == "Image" && (go.transform.parent.name == "a" || go.transform.parent.name == "b" || go.transform.parent.name == "c"))
        {
          var db = go.GetComponent<DraggableButtonOR_Sub>();
          if (db == null)
          {
            db = go.AddComponent<DraggableButtonOR_Sub>();
            db.parent = this;
          }
        }
      }
      else
      {
        Debug.LogWarning($"No Image component on {go.name}");
      }
    }
    else
    {
      Debug.LogWarning($"Image {imgName} not found in path {imagePath}");
    }
  }

  public void checkAnswer()
  {
    if (isHandlingAnswer || DraggableButtonBase.IsDragging) return;
    isHandlingAnswer = true;
    // Disable buttons
    foreach (var btn in new[] { Btn_1, Btn_2, Btn_3, Btn_4 })
    {
      if (btn != null) btn.interactable = false;
    }
    // Disable slot draggables
    if (currentActiveBox != null)
    {
      var draggables = currentActiveBox.GetComponentsInChildren<DraggableButtonOR_Sub>();
      foreach (var d in draggables) d.enabled = false;
    }
    StartCoroutine(CheckAnswerCoroutine());
  }

  private IEnumerator CheckAnswerCoroutine()
  {
    if (qNum >= sessionQuestionCount)
    {
      StartCoroutine(updateQuestion());
      yield break;
    }

    // First ensure all three slot images are present
    string[] slotNames = new[] { "a", "b", "c" };
    List<GameObject> imageObjects = new List<GameObject>();
    for (int i = 0; i < slotNames.Length; i++)
    {
      var slot = slotNames[i];
      Transform imgTransform =
          currentActiveBox.transform.Find(slot)?.Find("Image")
          ?? currentActiveBox.transform.Find(slot)?.Find("Image")
          ?? currentActiveBox.transform.Find("side")?.Find(slot)?.Find("Image")
          ?? currentActiveBox.transform.Find("side")?.Find(slot)?.Find("Image");

      var imgComp = imgTransform?.GetComponent<Image>();
      if (imgComp == null || imgComp.sprite == null)
      {
        StartCoroutine(ShowTextOnce(instructionText, "請先完成所有部件", 1f));
        // Re-enable buttons and draggables
        foreach (var btn in new[] { Btn_1, Btn_2, Btn_3, Btn_4 })
        {
          if (btn != null) btn.interactable = true;
        }
        if (currentActiveBox != null)
        {
          var draggables = currentActiveBox.GetComponentsInChildren<DraggableButtonOR_Sub>();
          foreach (var d in draggables) d.enabled = true;
        }
        isHandlingAnswer = false;
        yield break;
      }
      imageObjects.Add(imgTransform.gameObject);
    }

    string[] currentQuestion = QAList[qNum];

    string[] slotValues = new string[3];
    bool correct = true;

    for (int i = 0; i < slotNames.Length; i++)
    {
      var slot = slotNames[i];
      Transform imgTransform =
          currentActiveBox.transform.Find(slot)?.Find("Image")
          ?? currentActiveBox.transform.Find(slot)?.Find("Image")
          ?? currentActiveBox.transform.Find("side")?.Find(slot)?.Find("Image")
          ?? currentActiveBox.transform.Find("side")?.Find(slot)?.Find("Image");

      var imgComp = imgTransform?.GetComponent<Image>();
      string spriteName = imgComp != null && imgComp.sprite != null ? imgComp.sprite.name : "";
      slotValues[i] = spriteName;

      string expected = (currentQuestion.Length > (1 + i)) ? currentQuestion[1 + i] : "";

      Debug.Log($"checkAnswer - slot: {slot}, actual: '{spriteName}', expected: '{expected}'");

      if (spriteName != expected) correct = false;
    }

    feedback.SetActive(true);
    feedback.GetComponent<Feedback>().Show(correct);
    totalScore += correct ? 1 : 0;
    // yield return StartCoroutine(ShowTextOnce(correctText, currentQuestion[currentQuestion.Length - 1], 2f));


    string userChoice = $"{slotValues[0]}|{slotValues[1]}|{slotValues[2]}";

    string correctAnswer = "";
    correctAnswer = $"{currentQuestion[1]}|{currentQuestion[2]}|{currentQuestion[3]}|{currentQuestion[currentQuestion.Length - 1]}";

    float time = Time.time - start_timer;
    totalTime += time;

    AddBackendResult(new JObject
        {
        { "userChoice", userChoice },
        { "correctChoice", correctAnswer },
        { "score", correct ? 1 : 0 },
        { "time", time },
        { "question", string.Join("|", QAList[qNum]) },
        { "optionsOrder", assignOrder },
        { "choiceTrial", string.Join("|", dragOperations) }
        });
    if (adaptiveIrt != null && !isFreeMode)
      adaptiveIrt.RecordResponse(BuildAdaptiveItemId(QAList[qNum]), correct ? 1 : -1, time, GameName);

    yield return new WaitForSeconds(1.5f);

    for (int i = 0; i < slotNames.Length; i++)
    {
      var slot = slotNames[i];
      Transform imgTransform =
          currentActiveBox.transform.Find(slot)?.Find("Image")
          ?? currentActiveBox.transform.Find(slot)?.Find("Image")
          ?? currentActiveBox.transform.Find("side")?.Find(slot)?.Find("Image")
          ?? currentActiveBox.transform.Find("side")?.Find(slot)?.Find("Image");

      imgTransform.gameObject.SetActive(false);
    }


    setImage(correctText.gameObject, currentQuestion[currentQuestion.Length - 1], $"OR_Sub/Level {GetQuestionLevel(currentQuestion)}");

    if (!correct && !isFreeMode)
    {
      if (LevelManager.Instance == null || LevelManager.Instance.level >= 0)
      {
        if (wrongAttemptList == null)
          wrongAttemptList = new string[0][];
        var wrongList = wrongAttemptList.ToList();
        wrongList.Add(QAList[qNum]);
        wrongAttemptList = wrongList.ToArray();
      }
    }

    correctText.gameObject.SetActive(true);
    answerTitle.SetActive(true);
    yield return new WaitForSeconds(2f);
    correctText.gameObject.SetActive(false);
    answerTitle.SetActive(false);

    qNum++;

    foreach (var go in imageObjects)
    {
      var img = go.GetComponent<Image>();
      if (img != null) img.sprite = null;
      if (img != null) img.color = new Color(1f, 1f, 1f, 0f);
      go.SetActive(true);
    }
    StartCoroutine(updateQuestion());
  }

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length < 4) return "";
    int level = GetQuestionLevel(row);
    List<string> parts = new List<string>();
    int componentEnd = Math.Min(4, row.Length - 1);
    for (int i = 1; i < componentEnd; i++)
    {
      if (!string.IsNullOrEmpty(row[i])) parts.Add(row[i]);
    }
    parts.Sort(StringComparer.Ordinal);
    return $"{GameName}::L{level}::{row[0].Substring(0, Math.Min(3, row[0].Length))}::{string.Join("::", parts.ToArray())}";
  }

  private int GetQuestionLevel(string[] row) => (row != null && row.Length >= 6) ? 2 : 1;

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

    adaptiveIrt.ApplyToRows(
      gameName,
      selectedLevel,
      qNum,
      sessionQuestionCount,
      QAList,
      BuildAdaptiveItemId,
      GameName);
  }

  // show text for a short duration then hide
  private IEnumerator ShowTextOnce(Component textComponent, string text, float duration)
  {

    if (textComponent == null) yield break;
    if (textComponent is Text t) t.text = text;
    else if (textComponent is TextMeshProUGUI tmp) tmp.text = text;
    textComponent.gameObject.SetActive(true);
    yield return new WaitForSeconds(duration);
    textComponent.gameObject.SetActive(false);
  }

  void Update()
  {

  }

  public void RecordDragOperation(string sourceName, string targetSlot, float dragStartTime, bool isSwap = false, string swapWith = null)
  {
    float elapsedTime = dragStartTime - start_timer;
    string operation;
    if (isSwap && swapWith != null)
    {
      operation = $"{sourceName}<->{swapWith}@{elapsedTime:F2}s";
    }
    else
    {
      operation = $"{sourceName}->{targetSlot}@{elapsedTime:F2}s";
    }
    dragOperations.Add(operation);
    Debug.Log($"Drag recorded: {operation}");
  }
}
