using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using AdaptiveIRT;

public class OR_Radical : LevelBehaviour
{
  public UnityEngine.UI.Button Btn_1, Btn_2, Btn_3, Btn_4;
  public GameObject QABox_B, QABox_L, QABox_R, QABox_T, answerTitle, correctAnswer;
  public TextMeshProUGUI qNumText;
  public CompleteModal modal;

  // timing/recording
  public static float start_timer = 0f;
  public int totalScore = 0;
  public float totalTime = 0;
  public GameObject feedback;
  private string questionPathR = "";
  private string[][] QAList;
  private string[][] wrongAttemptList;
  private int qNum = 0;
  public GameObject currentActiveBox;
  public Button currentSelectedButton;
  private List<string> dragOperations = new List<string>(); // Track drag operations
  private bool isHandlingAnswer = false; // Flag to prevent multiple answer handling
  private int lvl;
  private string gameName;
  private AdaptiveIrtRuntimeBridge adaptiveIrt;
  private bool isFreeMode = false;
  private static PlayerJson guest => PlayerJson.Instance;

  private void ResetOptionButtonState(Button button)
  {
    if (button == null) return;

    button.enabled = true;
    button.interactable = true;

    var image = button.GetComponent<Image>();
    if (image != null)
    {
      image.enabled = true;
      image.color = Color.white;
    }

    var draggable = button.GetComponent<DraggableButtonOR_Radical>();
    if (draggable == null)
    {
      draggable = button.gameObject.AddComponent<DraggableButtonOR_Radical>();
    }

    draggable.parent = this;
    draggable.enabled = true;
  }

  private void ResetAnswerSlotState(GameObject slot)
  {
    if (slot == null) return;

    slot.SetActive(true);

    var image = slot.GetComponent<Image>();
    if (image != null)
    {
      image.enabled = true;
      image.sprite = null;
      image.color = new Color(1f, 1f, 1f, 0f);
    }

    var button = slot.GetComponent<Button>();
    if (button != null)
    {
      button.enabled = true;
      button.interactable = true;
    }

    var draggable = slot.GetComponent<DraggableButtonOR_Radical>();
    if (draggable == null)
    {
      draggable = slot.AddComponent<DraggableButtonOR_Radical>();
    }

    draggable.parent = this;
    draggable.enabled = true;
  }

  protected override void StartGame()
  {
    Debug.Log("OR_Radical StartGame");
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
    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "OR_Radical";
    lvl = LevelManager.Instance != null
      ? (LevelManager.Instance.level < 0 ? -LevelManager.Instance.level : LevelManager.Instance.level + 1)
      : 1;
    questionPathR = string.Format("{0}/L{1}", gameName, lvl);

    if (LevelManager.Instance != null && LevelManager.Instance.level < 0)
    {
      var wrongAttemptDict = !string.IsNullOrEmpty(guest["WrongAttemptData"])
        ? JsonConvert.DeserializeObject<Dictionary<string, JArray>>(guest["WrongAttemptData"])
        : null;
      var key = "OR_Radical|" + (-LevelManager.Instance.level).ToString();
      if (wrongAttemptDict != null && wrongAttemptDict.ContainsKey(key))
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
      QAList = Utils.LoadQuestions(questionPathR);
    }
    if (isFreeMode && QAList != null)
    {
      QAList = QAList.OrderBy(_ => UnityEngine.Random.value).ToArray();
    }
    QAList = Utils.Permutate(QAList, 2, 4);
    if (!isFreeMode && LevelManager.Instance != null && LevelManager.Instance.level >= 0)
      adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);
    start_timer = Time.time;

    Debug.Log(string.Join("\n", QAList.Select((v, i) => $"{i}:\t" + string.Join("\t", v)).ToArray()));

    SetBackendData(new JObject { { "maxScore", QAList != null ? QAList.Length : 0 } });
    // start first question
    StartCoroutine(updateQuestion());
    yield break;
  }

  IEnumerator updateQuestion()
  {
    if (QAList == null || QAList.Length == 0)
    {
      Debug.Log("No more questions or no questions loaded.");
      yield break;
    }
    else if (qNum >= QAList.Length)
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

    // Reset selection for new question
    currentSelectedButton = null;
    answerTitle.SetActive(false);
    correctAnswer.SetActive(false);
    dragOperations.Clear(); // Clear operations for new question

    string[] currentQuestion = QAList[qNum];
    string position = currentQuestion[0];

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
        setImage(kvp.Value.transform.Find("Q")?.gameObject, currentQuestion[1]);
        ResetAnswerSlotState(kvp.Value.transform.Find("A")?.gameObject);
        setImage(Btn_1.gameObject, currentQuestion[2]);
        setImage(Btn_2.gameObject, currentQuestion[3]);
        setImage(Btn_3.gameObject, currentQuestion[4]);
        setImage(Btn_4.gameObject, currentQuestion[5]);
      }
    }
    qNumText.text = "第 " + (qNum + 1).ToString() + " / " + QAList.Length.ToString() + " 題";
    qNumText.gameObject.SetActive(true);
    isHandlingAnswer = false;
    start_timer = Time.time;
    // Reset option buttons so they are visible, interactable, and draggable for the new question.
    foreach (var btn in new[] { Btn_1, Btn_2, Btn_3, Btn_4 })
    {
      ResetOptionButtonState(btn);
    }
  }

  public void setImage(GameObject go, string imgName, string imagePath = "RadicalComponent_Image/NTNU")
  {
    if (string.IsNullOrEmpty(imgName))
    {
      var img = go.GetComponent<Image>();
      if (img != null)
      {
        img.sprite = null;
        img.color = new Color(1f, 1f, 1f, 0f);
      }
      return;
    }
    Sprite imgSprite = Resources.Load<Sprite>($"{imagePath}/{imgName}");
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
      Debug.LogWarning($"Image {imgName} not found in path {imagePath}");
    }
  }

  public void RecordDragOperation(string buttonName, string targetSlot, float dragStartTime)
  {
    float elapsedTime = dragStartTime - start_timer;
    string operation = $"{buttonName}->{targetSlot}@{elapsedTime:F2}s";
    dragOperations.Add(operation);
    Debug.Log($"Drag recorded: {operation}");
  }

  public void checkAnswer()
  {
    if (isHandlingAnswer || currentSelectedButton == null || DraggableButtonBase.IsDragging) return;
    var slotAImage = currentActiveBox?.transform.Find("A")?.GetComponent<Image>();
    if (slotAImage == null || slotAImage.sprite == null) return;
    isHandlingAnswer = true;
    // Disable buttons
    foreach (var btn in new[] { Btn_1, Btn_2, Btn_3, Btn_4 })
    {
      if (btn != null)
      {
        btn.interactable = false;
        btn.enabled = false;
      }
    }
    // Disable slot draggable
    var slotA = currentActiveBox?.transform.Find("A")?.gameObject;
    if (slotA != null)
    {
      var drag = slotA.GetComponent<DraggableButtonOR_Radical>();
      if (drag != null) drag.enabled = false;
    }
    StartCoroutine(HandleAnswerAndProceed());
  }

  private IEnumerator HandleAnswerAndProceed()
  {
    if (qNum >= QAList.Length)
    {
      StartCoroutine(updateQuestion());
      yield break;
    }

    var slotAImage = currentActiveBox?.transform.Find("A")?.GetComponent<Image>();
    string selectedImgName = slotAImage != null && slotAImage.sprite != null ? slotAImage.sprite.name : "";
    if (string.IsNullOrEmpty(selectedImgName))
    {
      isHandlingAnswer = false;
      yield break;
    }
    string correctImgName = QAList[qNum][6];

    bool isCorrect = string.Equals(selectedImgName, correctImgName, System.StringComparison.OrdinalIgnoreCase);



    feedback.SetActive(true);
    feedback.GetComponent<Feedback>().Show(isCorrect);
    totalScore += isCorrect ? 1 : 0;
    float time = Time.time - start_timer;
    totalTime += time;


    yield return new WaitForSeconds(1.5f);
    if (lvl == 1)
    {
      setImage(correctAnswer, QAList[qNum][7], "OR_Radical/Level 1");
      setImage(currentActiveBox.transform.Find("A")?.gameObject, "");
      setImage(currentActiveBox.transform.Find("Q")?.gameObject, "");
      correctAnswer.SetActive(true);
    }
    else
    {
      setImage(currentActiveBox.transform.Find("A")?.gameObject, correctImgName);
    }

    if (!isCorrect && !isFreeMode)
    {
      if (LevelManager.Instance != null && LevelManager.Instance.level >= 0)
      {
        if (wrongAttemptList == null)
          wrongAttemptList = new string[0][];
        var wrongList = wrongAttemptList.ToList();
        wrongList.Add(QAList[qNum]);
        wrongAttemptList = wrongList.ToArray();
      }
    }

    answerTitle.SetActive(true);

    AddBackendResult(new JObject
        {
        { "userChoice", selectedImgName },
        { "correctChoice", correctImgName },
        { "score", isCorrect ? 1 : 0 },
        { "time", time },
        { "question", string.Join("|", QAList[qNum]) },
        { "choiceTrial", string.Join("|", dragOperations) }
        });

    if (adaptiveIrt != null && !isFreeMode) adaptiveIrt.RecordResponse(BuildAdaptiveItemId(QAList[qNum]), isCorrect ? 1 : -1, time, GameName);
    qNum++;
    yield return new WaitForSeconds(1f); // Wait for feedback to show before proceeding
    StartCoroutine(updateQuestion());
  }

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null) return "";
    return $"{GameName}::L{lvl}::{row[0]}::{row[1]}";
  }
}
