using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public class SX_Order : LevelBehaviour
{
  public AudioSource audioSource;
  public UnityEngine.UI.Button oneWordBtn, twoWordBtn, threeWordBtn, fourWordBtn, resetBtn;
  public GameObject grassQuestionBox, answerBox, answerSlotPrefab, prefix, checkedHookImg, checkHook;
  public TextMeshProUGUI qNumText;
  public GameObject instructionText;
  public int totalScore = 0;
  public float totalTime = 0;
  public GameObject questionImage;
  private static readonly Color DimmedGrassOptionColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
  private static readonly Color ActiveGrassOptionColor = new Color(1f, 1f, 1f, 1f);
  private List<AudioClip> clips = new List<AudioClip>();

  // timing/recording
  public static float start_timer = 0f;
  public static string RecordedTime = "";
  public GameObject feedback, answerTitle;
  private string imagePathR;
  private JArray QAList;
  private JArray wrongAttemptList;
  private int qNum = 0;
  public GameObject currentActiveBox;
  public Button currentSelectedButton;
  private string assignOrder = ""; // added: records Btn_1..Btn_4 assignment order (name or "empty")
  private List<string> dragOperations = new List<string>(); // Track drag operations
  private bool isHandlingAnswer = false;
  private bool isQuestionReady = false;
  private bool hasShownInstructionText = false;
  private string[] shuffledWords;
  public CompleteModal modal;
  private static PlayerJson guest => PlayerJson.Instance;
  private string gameName = "SX_Order";
  private bool isFreeMode;

  protected override void Start()
  {
    base.Start();
    audioSource = gameObject.AddComponent<AudioSource>();
    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "SX_Order";
    clips = Resources.LoadAll<AudioClip>($"{gameName}/Audio")
        .Where(c => c != null).GroupBy(c => c.name).Select(g => g.First()).ToList();
  }
  protected override void StartGame()
  {
    Debug.Log("SX_Order StartGame");
    isFreeMode = LevelManager.Instance.isFreeMode;
    StartCoroutine(InitAndStart());
  }

  private IEnumerator InitAndStart()
  {
    imagePathR = $"{gameName}/Drawing";

    if (LevelManager.Instance.level < 0)
    {
      Dictionary<string, JArray> wrongAttemptDict = JsonConvert.DeserializeObject<Dictionary<string, JArray>>(guest["WrongAttemptData"]);
      QAList = wrongAttemptDict["SX_Order|" + (-LevelManager.Instance.level).ToString()]?.ToObject<JArray>();
    }
    else
    {
      QAList = new JArray();
      int firstLevel = isFreeMode ? 3 : 1;
      int lastLevel = isFreeMode ? 6 : 2;

      for (int levelNumber = firstLevel; levelNumber <= lastLevel; levelNumber++)
      {
        string resourcePath = $"{gameName}/L{levelNumber}";
        TextAsset jsonFile = Resources.Load<TextAsset>(resourcePath);
        if (jsonFile == null)
        {
          Debug.LogError($"SX_Order question file not found: Resources/{resourcePath}.json");
          yield break;
        }

        JArray levelQuestions = JArray.Parse(jsonFile.text);
        foreach (JToken question in levelQuestions)
        {
          QAList.Add(question.DeepClone());
        }
      }
    }
    start_timer = Time.time;
    SetBackendData(new JObject
    {
      { "completed", false },
      { "maxScore", QAList != null ? QAList.Count : 0 }
    });
    StartCoroutine(updateQuestion());
    yield return null;
  }

  IEnumerator updateQuestion()
  {
    isQuestionReady = false;
    resetBtn.interactable = false;

    if (QAList == null || QAList.Count == 0)
    {
      Debug.Log("No more questions or no questions loaded.");
      yield break;
    }
    if (isFreeMode && qNum >= QAList.Count)
    {
      qNum = 0;
    }
    if (qNum >= QAList.Count)
    {
      Debug.Log("All questions completed.");
      if (wrongAttemptList != null && wrongAttemptList.Count > 0)
      {
        AddWrongAttempt(wrongAttemptList);
      }
      else
      {
        RemoveWrongAttempt();
      }
      modal.ShowText((float)totalScore / (QAList != null ? QAList.Count : 1));
      SetBackendData(new JObject
            {
                { "completed", true },
                { "totalScore", totalScore },
                { "maxScore", QAList.Count },
                { "totalTime", totalTime }
            });
      SendBackendData();
      yield break;
    }

    SetOptionsInteractable(false);

    yield return new WaitForSeconds(1f);

    currentSelectedButton = null;
    dragOperations.Clear();

    JArray currentQuestion = (JArray)QAList[qNum];

    var prefixText = prefix.GetComponentInChildren<TextMeshProUGUI>();
    string prefixStr = currentQuestion[1].ToString();
    if (prefixText != null) prefixText.text = prefixStr;
    prefix.SetActive(currentQuestion[1] != null && prefixStr != "x" && prefixStr != "");
    questionImage.SetActive(true);

    JArray wordsArray = (JArray)currentQuestion[2];
    string[] words = wordsArray.Select(t => t.ToString()).ToArray();
    shuffledWords = words.OrderBy(_ => UnityEngine.Random.value).ToArray();
    assignOrder = string.Join("|", shuffledWords);

    setImage(questionImage, currentQuestion[0].ToString());

    resetOptions(true);
    SetOptionsInteractable(false);

    qNumText.text = "第 " + (qNum + 1).ToString() + " / " + QAList.Count.ToString() + " 題";

    string[] wordsForAudio;
    if (!string.IsNullOrEmpty(prefixStr) && prefixStr != "x")
    {
      wordsForAudio = (new string[] { prefixStr }).Concat(shuffledWords).ToArray();
    }
    else
    {
      wordsForAudio = shuffledWords;
    }
    for (int i = 0; i < wordsForAudio.Count(); i++)
    {
      string audioName = wordsForAudio[i];
      AudioClip clip = string.IsNullOrEmpty(audioName) ? null : clips.FirstOrDefault(c => c != null && c.name == audioName);
      yield return null; // Ensure UI updates before playing audi
      HighlightGrassOption(audioName);
      yield return StartCoroutine(LoadAudioR(clip, audioSource));
      yield return new WaitForSeconds(0.5f);
    }

    start_timer = Time.time;
    SetOptionsInteractable(true);
    resetBtn.interactable = true;
    isQuestionReady = true;
    yield return null;
  }
  public void resetOptionsFromButton()
  {
    resetOptions();
  }

  private void resetOptions(bool fromUpdateQuestion = false)
  {
    if (!fromUpdateQuestion && (!isQuestionReady || isHandlingAnswer || DraggableButtonBase.IsDragging))
    {
      UnityEngine.Debug.Log("Cannot reset options while question is not ready or while handling answer.");
      return;
    }
    foreach (Transform child in answerBox.transform)
    {
      Destroy(child.gameObject);
    }
    foreach (Transform child in grassQuestionBox.transform)
    {
      if (child.gameObject == prefix) continue;
      Destroy(child.gameObject);
    }
    if (qNum < QAList.Count)
    {
      JArray currentQuestion = (JArray)QAList[qNum];
      SetupOptions(currentQuestion, !fromUpdateQuestion);
    }
  }

  public void setImage(GameObject go, string imgName)
  {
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

  private void SetOptionsInteractable(bool isInteractable)
  {
    SetContainerInteractable(answerBox.transform, isInteractable);
    SetContainerInteractable(grassQuestionBox.transform, isInteractable, prefix);

  }

  private void SetContainerInteractable(Transform parentTransform, bool isInteractable, GameObject excludedObject = null)
  {
    foreach (Transform child in parentTransform)
    {
      if (excludedObject != null && child.gameObject == excludedObject) continue;

      var button = child.GetComponent<Button>();
      if (button != null)
      {
        button.interactable = isInteractable;
      }

      var draggable = child.GetComponent<DraggableButtonSX_Order>();
      if (draggable != null)
      {
        draggable.enabled = isInteractable;
      }

      if (child.childCount > 0)
      {
        draggable = child.GetChild(0).GetComponent<DraggableButtonSX_Order>();
        if (draggable != null)
        {
          draggable.enabled = isInteractable;
        }
      }
    }
  }

  private GameObject GetButtonPrefabForWord(string word)
  {
    switch (word.Length)
    {
      case 1: return oneWordBtn.gameObject;
      case 2: return twoWordBtn.gameObject;
      case 3: return threeWordBtn.gameObject;
      default: return fourWordBtn.gameObject;
    }
  }

  private void SetupOptions(JArray currentQuestion, bool isActive = false)
  {
    for (int i = 0; i < shuffledWords.Length; i++)
    {
      GameObject slotObj = Instantiate(answerSlotPrefab, answerBox.transform);
      // Clear slot text
      var slotTMP = slotObj.GetComponentInChildren<TextMeshProUGUI>();
      if (slotTMP != null) slotTMP.text = "";
    }

    grassQuestionBox.transform.GetComponent<HorizontalLayoutGroup>().enabled = true;
    foreach (string word in shuffledWords)
    {
      GameObject btnPrefab = GetButtonPrefabForWord(word);
      GameObject btnObj = Instantiate(btnPrefab, grassQuestionBox.transform);
      var textComp = btnObj.GetComponentInChildren<TextMeshProUGUI>();
      if (textComp != null)
      {
        textComp.text = word;
      }
      if (btnObj.GetComponent<DraggableButtonSX_Order>() == null)
      {
        var db = btnObj.AddComponent<DraggableButtonSX_Order>();
        db.parent = this;
      }

      SetGrassOptionVisualState(btnObj, isActive ? ActiveGrassOptionColor : DimmedGrassOptionColor);
    }

    StartCoroutine(DisableLayout());
  }

  private IEnumerator DisableLayout()
  {
    yield return null; // Wait for next tick to ensure layout is updated
    grassQuestionBox.transform.GetComponent<HorizontalLayoutGroup>().enabled = false;
  }

  private void HighlightGrassOption(string word)
  {
    if (string.IsNullOrEmpty(word))
    {
      return;
    }

    foreach (Transform child in grassQuestionBox.transform)
    {
      if (child.gameObject == prefix)
      {
        continue;
      }

      var textComp = child.GetComponentInChildren<TextMeshProUGUI>();
      if (textComp != null && textComp.text == word)
      {
        SetGrassOptionVisualState(child.gameObject, ActiveGrassOptionColor);
        return;
      }
    }
  }

  private void SetGrassOptionVisualState(GameObject buttonObject, Color color)
  {
    if (buttonObject == null)
    {
      return;
    }

    Image[] images = buttonObject.GetComponentsInChildren<Image>(true);
    foreach (Image image in images)
    {
      image.color = color;
    }
  }

  private IEnumerator HandleIncompleteAnswer()
  {
    if (!hasShownInstructionText)
    {
      hasShownInstructionText = true;
      instructionText.SetActive(true);
      yield return new WaitForSeconds(1f);
      instructionText.SetActive(false);
      hasShownInstructionText = false;

    }

    SetOptionsInteractable(true);
    isQuestionReady = true;
    isHandlingAnswer = false;
  }

  public void checkAnswer()
  {
    UnityEngine.Debug.Log(isQuestionReady + " " + isHandlingAnswer + " " + DraggableButtonBase.IsDragging);
    if (!isQuestionReady || isHandlingAnswer || DraggableButtonBase.IsDragging) return;
    isQuestionReady = false;
    SetOptionsInteractable(false);
    DraggableButtonBase.CancelCurrentDrag();
    isHandlingAnswer = true;
    StartCoroutine(CheckAnswerCoroutine());
  }

  private IEnumerator CheckAnswerCoroutine()
  {
    if (qNum >= QAList.Count)
    {
      StartCoroutine(updateQuestion());
      yield break;
    }

    // Ensure all answer slots are filled
    List<string> userWords = new List<string>();
    foreach (Transform slot in answerBox.transform)
    {
      // Look for a DraggableButtonSX_Order child (the placed button)
      string text = "";
      foreach (Transform child in slot)
      {
        var db = child.GetComponent<DraggableButtonSX_Order>();
        if (db != null)
        {
          var tmp = child.GetComponentInChildren<TextMeshProUGUI>();
          text = tmp != null ? tmp.text : "";
          break;
        }
      }
      if (string.IsNullOrEmpty(text))
      {
        yield return StartCoroutine(HandleIncompleteAnswer());
        yield break;
      }
      userWords.Add(text);
    }

    if (userWords.Count == 0)
    {
      yield return StartCoroutine(HandleIncompleteAnswer());
      yield break;
    }
    checkHook.SetActive(false);
    checkedHookImg.SetActive(true);

    JArray currentQuestion = (JArray)QAList[qNum];
    JArray correctArray = new JArray(currentQuestion.Skip(2));

    bool correct = false;
    foreach (JArray possible in correctArray)
    {
      string[] possibleWords = possible.Select(t => t.ToString()).ToArray();
      if (userWords.Count == possibleWords.Length && userWords.SequenceEqual(possibleWords))
      {
        correct = true;
        break;
      }
    }

    feedback.SetActive(true);
    feedback.GetComponent<Feedback>().Show(correct);
    totalScore += correct ? 1 : 0;

    string userChoice = string.Join("|", userWords);
    string correctAnswer = string.Join("|", correctArray.SelectMany(a => a.Select(t => t.ToString())));
    float time = Time.time - start_timer;
    totalTime += time;

    yield return new WaitForSeconds(1.5f);

    if (!correct && correctArray.Count > 0 && correctArray[0] is JArray firstCorrect)
    {
      answerTitle.SetActive(true);
      string[] firstCorrectWords = firstCorrect.Select(t => t.ToString()).ToArray();
      ShowCorrectAnswerInAnswerSlots(firstCorrectWords);
      yield return StartCoroutine(PlayAnswerAudio(currentQuestion, firstCorrectWords));

      if (LevelManager.Instance.level >= 0)
      {
        if (wrongAttemptList == null)
          wrongAttemptList = new JArray();
        wrongAttemptList.Add(QAList[qNum]);
      }
    }
    else if (correct)
    {
      yield return StartCoroutine(PlayAnswerAudio(currentQuestion, userWords));
    }

    AddBackendResult(new JObject
        {
        { "userChoice", userChoice },
        { "correctChoice", correctAnswer },
        { "score", correct ? 1 : 0 },
        { "time", time },
        { "question", string.Join("|", QAList[qNum][2]) },
        { "optionsOrder", shuffledWords != null ? string.Join("|", shuffledWords) : "" },
        { "choiceTrial", string.Join("|", string.Join("|", dragOperations)) }
        });

    qNum++;
    yield return new WaitForSeconds(1f);
    answerTitle.SetActive(false);
    checkHook.SetActive(true);
    checkedHookImg.SetActive(false);
    isHandlingAnswer = false;
    StartCoroutine(updateQuestion());
  }

  private IEnumerator PlayAnswerAudio(JArray currentQuestion, IEnumerable<string> words)
  {
    string prefixStr = currentQuestion != null && currentQuestion.Count > 1 && currentQuestion[1] != null
      ? currentQuestion[1].ToString()
      : "";
    string[] answerWords = words?.Where(word => !string.IsNullOrEmpty(word)).ToArray() ?? System.Array.Empty<string>();
    if (answerWords.Length == 0)
    {
      yield break;
    }

    bool hasPrefix = !string.IsNullOrEmpty(prefixStr) && prefixStr != "x";
    string combinedAudioName = hasPrefix
      ? prefixStr + string.Join("", answerWords)
      : string.Join("", answerWords);

    AudioClip combinedClip = clips.FirstOrDefault(c => c != null && c.name == combinedAudioName);
    if (combinedClip != null)
    {
      yield return StartCoroutine(LoadAudioR(combinedClip, audioSource));
      yield break;
    }

    if (hasPrefix)
    {
      AudioClip prefixClip = clips.FirstOrDefault(c => c != null && c.name == prefixStr);
      if (prefixClip != null)
      {
        yield return StartCoroutine(LoadAudioR(prefixClip, audioSource));
        yield return new WaitForSeconds(0.5f);
      }
    }

    foreach (string word in answerWords)
    {
      AudioClip wordClip = clips.FirstOrDefault(c => c != null && c.name == word);
      yield return StartCoroutine(LoadAudioR(wordClip, audioSource));
      yield return new WaitForSeconds(0.5f);
    }
  }

  private void ShowCorrectAnswerInAnswerSlots(string[] firstCorrectWords)
  {
    int slotCount = answerBox.transform.childCount;
    int fillCount = Mathf.Min(slotCount, firstCorrectWords.Length);

    for (int i = 0; i < slotCount; i++)
    {
      Transform slot = answerBox.transform.GetChild(i);

      if (slot.childCount > 0)
      {
        Destroy(slot.GetChild(0).gameObject);
      }

      string word = firstCorrectWords[i];

      GameObject prefab = GetButtonPrefabForWord(word);
      GameObject btnObj = Instantiate(prefab, slot);
      var textComp = btnObj.GetComponentInChildren<TextMeshProUGUI>();
      if (textComp != null) textComp.text = word;

      var btnRT = btnObj.GetComponent<RectTransform>();
      if (btnRT != null)
      {
        btnRT.anchorMin = new Vector2(0.5f, 0.5f);
        btnRT.anchorMax = new Vector2(0.5f, 0.5f);
        btnRT.localPosition = Vector3.zero;
        btnRT.localScale = Vector3.one;
      }
    }
  }

  void Update()
  {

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
