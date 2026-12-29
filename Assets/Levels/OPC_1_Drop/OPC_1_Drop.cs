using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using AdaptiveIRT;

public class OPC_1_Drop : LevelBehaviour
{
  private const int DifficultyCount = 3;
  private const int ChallengeQuestionCount = 23;
  private const float TargetSuccessProbability = 0.7f;

  public AudioSource audioSource;
  public TextMeshProUGUI qNumText;
  public int totalScore = 0;
  public float totalTime = 0;
  public GameObject feedback;
  public Panel panel;
  public GameObject btn_1, btn_2, btn_3;
  public GameObject avatar, basket;
  public GameObject bird;

  private int qNum = 1;
  private float qStartTime;
  private float start_timer = 0f;
  private float audioCompleteTime;
  private bool isHandlingAnswer = false;
  private bool isFreeMode;

  private string imagePathR;
  private string[] currentOptions = new string[0];
  private GameObject[] buttons;
  private Vector3 btn_1_startPos, btn_2_startPos, btn_3_startPos;
  private string[] choiceTrial = new string[] { };
  private List<AudioClip> clips = new List<AudioClip>();
  private int lvl = 1;
  private string gameName = "OPC_1_Drop";
  private AdaptiveIrtRuntimeBridge adaptiveIrt;
  public CompleteModal modal;

  private List<Question> questions = new List<Question>();
  private HashSet<string> askedQuestions = new HashSet<string>();
  private HashSet<string> firstAttemptedQuestions = new HashSet<string>();
  private Question currentQuestion;

  private sealed class Question
  {
    public string[] row;
    public int level;
  }

  protected override void Start()
  {
    base.Start();
    audioSource = gameObject.AddComponent<AudioSource>();
    buttons = new[] { btn_1, btn_2, btn_3 };
    btn_1_startPos = btn_1.transform.localPosition;
    btn_2_startPos = btn_2.transform.localPosition;
    btn_3_startPos = btn_3.transform.localPosition;

    lvl = (LevelManager.Instance != null && LevelManager.Instance.level > 0) ? LevelManager.Instance.level + 1 : 1;
    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "OPC_1_Drop";
    imagePathR = $"{gameName}/image";

    clips = Resources.LoadAll<AudioClip>($"{gameName}/audio")
      .Where(c => c != null)
      .GroupBy(c => c.name)
      .Select(g => g.First())
      .ToList();
  }

  protected override void StartGame()
  {
    Debug.Log("OPC_1_Drop StartGame");
    isFreeMode = LevelManager.Instance != null && LevelManager.Instance.isFreeMode;
    BuildSessionQuestions();
    adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);
    SelectCurrentQuestion();

    SetBackendData(new JObject
    {
      { "completed", false },
      { "maxScore", isFreeMode ? questions.Count : ChallengeQuestionCount },
      { "mode", isFreeMode ? "free" : "challenge" }
    });

    StartCoroutine(updateQuestion());
  }

  private void BuildSessionQuestions()
  {
    questions.Clear();
    askedQuestions.Clear();
    firstAttemptedQuestions.Clear();

    // Data.json concatenates the original L1-L3 banks in order, so each contiguous block keeps its IRT level metadata.
    string[][] rows = JsonConvert.DeserializeObject<string[][]>(LoadJson($"{gameName}/Data"));
    if (rows == null
      || rows.Length == 0
      || rows.Length % DifficultyCount != 0
      || rows.Any(row => row == null || row.Length < 5))
      throw new System.InvalidOperationException($"{gameName}/Data.json must contain three equally sized level banks.");

    int questionsPerLevel = rows.Length / DifficultyCount;
    for (int index = 0; index < rows.Length; index++)
    {
      questions.Add(new Question
      {
        row = rows[index],
        level = index / questionsPerLevel + 1
      });
    }

    Shuffle(questions);
  }

  private void Shuffle<T>(IList<T> items)
  {
    for (int i = items.Count - 1; i > 0; i--)
    {
      int randomIndex = UnityEngine.Random.Range(0, i + 1);
      (items[i], items[randomIndex]) = (items[randomIndex], items[i]);
    }
  }

  IEnumerator updateQuestion()
  {
    Utils.SetButtonsEnabled(buttons, false);
    if (questions.Count == 0)
    {
      Debug.Log("No more questions or no questions loaded.");
      yield break;
    }
    if (!isFreeMode && qNum > ChallengeQuestionCount)
    {
      modal.ShowText((float)totalScore / ChallengeQuestionCount);
      SetBackendData(new JObject
      {
        { "completed", true },
        { "totalScore", totalScore },
        { "maxScore", ChallengeQuestionCount },
        { "totalTime", totalTime }
      });
      SendBackendData(!isFreeMode);
      yield break;
    }

    if (isFreeMode && askedQuestions.Count == questions.Count)
    {
      // Free play refreshes the pass only after every row in the combined bank has been shown once.
      askedQuestions.Clear();
      Shuffle(questions);
    }

    SelectCurrentQuestion();
    btn_1.transform.localPosition = btn_1_startPos;
    btn_2.transform.localPosition = btn_2_startPos;
    btn_3.transform.localPosition = btn_3_startPos;
    choiceTrial = new string[] { };

    string[] cur = currentQuestion.row;
    currentOptions = cur.Skip(2).Take(buttons.Length).ToArray();
    Shuffle(currentOptions);
    SetupOptions(currentOptions);

    qNumText.text = isFreeMode
      ? $"第 {askedQuestions.Count + 1} / {questions.Count} 題"
      : $"第 {qNum} / {ChallengeQuestionCount} 題";

    string audioName = cur[1];
    AudioClip clip = FindClip(audioName);
    if (clip == null)
    {
      Debug.LogWarning($"OPC_1_Drop: no audio for question {audioName}");
      yield break;
    }

    yield return StartCoroutine(LoadAudioR(clip, audioSource));
    Utils.SetButtonsEnabled(buttons, true);
    start_timer = Time.time;
  }

  private AudioClip FindClip(string name)
  {
    if (string.IsNullOrEmpty(name)) return null;
    int idx = clips.FindIndex(c => c != null && c.name == name);
    return idx >= 0 ? clips[idx] : null;
  }

  private void SelectCurrentQuestion()
  {
    Question fallbackQuestion = questions.FirstOrDefault(
      question => !askedQuestions.Contains(BuildAdaptiveItemId(question.row)));
    if (fallbackQuestion == null)
      throw new System.InvalidOperationException("OPC_1_Drop has no unanswered question to select.");

    if (adaptiveIrt == null)
    {
      currentQuestion = fallbackQuestion;
      return;
    }

    // The adaptive bridge decides within each level; compare the best per-level choice to the target success probability.
    float bestDistance = float.MaxValue;
    int selectedLevel = fallbackQuestion.level;
    string selectedItemId = BuildAdaptiveItemId(fallbackQuestion.row);
    for (int level = 1; level <= DifficultyCount; level++)
    {
      string[][] levelRows = GetUnaskedRows(level);
      if (levelRows.Length == 0) continue;

      AdaptiveItemDecision decision = adaptiveIrt.ApplyToRows(
        gameName,
        level,
        0,
        levelRows.Length,
        levelRows,
        BuildAdaptiveItemId,
        GameName);
      if (decision == null || string.IsNullOrEmpty(decision.itemId)) continue;

      float distance = Mathf.Abs(decision.predictedSuccess - TargetSuccessProbability);
      if (distance < bestDistance)
      {
        bestDistance = distance;
        selectedLevel = level;
        selectedItemId = decision.itemId;
      }
    }

    // Apply the chosen level once more so the bridge keeps the correct adaptive state for the next response.
    string[][] selectedRows = GetUnaskedRows(selectedLevel);
    AdaptiveItemDecision selectedDecision = adaptiveIrt.ApplyToRows(
      gameName,
      selectedLevel,
      0,
      selectedRows.Length,
      selectedRows,
      BuildAdaptiveItemId,
      GameName);
    if (selectedDecision != null && !string.IsNullOrEmpty(selectedDecision.itemId))
      selectedItemId = selectedDecision.itemId;

    currentQuestion = questions.FirstOrDefault(
      question => BuildAdaptiveItemId(question.row) == selectedItemId)
      ?? fallbackQuestion;
  }

  private string[][] GetUnaskedRows(int level)
  {
    return questions
      .Where(question => question.level == level && !askedQuestions.Contains(BuildAdaptiveItemId(question.row)))
      .Select(question => question.row)
      .ToArray();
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

  public void checkAnswer(string selectedBtn)
  {
    if (isHandlingAnswer) return;
    isHandlingAnswer = true;
    Utils.SetButtonsEnabled(buttons, false);
    StartCoroutine(HandleAnswerAndProceed(selectedBtn));
  }

  private IEnumerator HandleAnswerAndProceed(string selectedBtn)
  {
    if (currentQuestion == null || (!isFreeMode && qNum > ChallengeQuestionCount))
    {
      isHandlingAnswer = false;
      yield break;
    }

    string[] cur = currentQuestion.row;
    Utils.SetButtonsEnabled(buttons, false);
    foreach (var btn in buttons)
    {
      btn.transform.Find("optionImage")?.gameObject.SetActive(false);
      btn.transform.Find("optionText")?.gameObject.SetActive(false);
    }

    int selectedIdx = selectedBtn == "btn_1" ? 0 : selectedBtn == "btn_2" ? 1 : 2;
    GameObject selected = buttons[selectedIdx];
    string selectedOptText = currentOptions[selectedIdx];
    string correctOptText = cur[1];
    bool correct = selectedOptText == correctOptText;
    string itemId = BuildAdaptiveItemId(cur);
    bool isFirstAttempt = firstAttemptedQuestions.Add(itemId);
    if (isFirstAttempt && correct)
      totalScore += 1;

    feedback.SetActive(true);
    feedback.GetComponent<Feedback>().Show(correct);

    float time = Time.time - start_timer;
    totalTime += time;
    choiceTrial = choiceTrial.Append(selectedOptText).ToArray();

    askedQuestions.Add(itemId);
    if (adaptiveIrt != null)
      adaptiveIrt.RecordResponse(itemId, correct ? 1 : -1, time, GameName);

    AddBackendResult(new JObject
    {
      { "userChoice", selectedOptText },
      { "correctChoice", correctOptText },
      { "score", correct ? 1 : 0 },
      { "time", time },
      { "question", string.Join("|", cur) },
      { "choiceTrial", string.Join("|", choiceTrial) }
    });

    if (correct)
    {
      float startY = selected.transform.localPosition.y;
      float targetY = 0f;
      float avatarStartX = avatar.transform.localPosition.x;
      float basketStartX = basket.transform.localPosition.x;
      float targetX = selected.transform.localPosition.x + 45.8f;
      float duration = 1.5f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float newY = Mathf.Lerp(startY, targetY, t);
        float newAvatarX = Mathf.Lerp(avatarStartX, targetX, t);
        float newBasketX = Mathf.Lerp(basketStartX, targetX, t);
        avatar.transform.localPosition = new Vector3(newAvatarX, avatar.transform.localPosition.y, avatar.transform.localPosition.z);
        basket.transform.localPosition = new Vector3(newBasketX, basket.transform.localPosition.y, basket.transform.localPosition.z);
        selected.transform.localPosition = new Vector3(selected.transform.localPosition.x, newY, selected.transform.localPosition.z);
        yield return null;
      }

      avatar.transform.localPosition = new Vector3(targetX, avatar.transform.localPosition.y, avatar.transform.localPosition.z);
      basket.transform.localPosition = new Vector3(targetX, basket.transform.localPosition.y, basket.transform.localPosition.z);
      selected.transform.localPosition = new Vector3(selected.transform.localPosition.x, targetY, selected.transform.localPosition.z);

      qNum += 1;
      isHandlingAnswer = false;
      yield return new WaitForSeconds(0.5f);
      StartCoroutine(updateQuestion());
      yield break;
    }

    float wrongAvatarStartX = avatar.transform.localPosition.x;
    float wrongBasketStartX = basket.transform.localPosition.x;
    float wrongTargetX = selected.transform.localPosition.x + 45.8f;
    float wrongDuration = 1.5f;
    float wrongElapsed = 0f;
    while (wrongElapsed < wrongDuration)
    {
      wrongElapsed += Time.deltaTime;
      float t = Mathf.Clamp01(wrongElapsed / wrongDuration);
      float newAvatarX = Mathf.Lerp(wrongAvatarStartX, wrongTargetX, t);
      float newBasketX = Mathf.Lerp(wrongBasketStartX, wrongTargetX, t);
      avatar.transform.localPosition = new Vector3(newAvatarX, avatar.transform.localPosition.y, avatar.transform.localPosition.z);
      basket.transform.localPosition = new Vector3(newBasketX, basket.transform.localPosition.y, basket.transform.localPosition.z);
      yield return null;
    }

    avatar.transform.localPosition = new Vector3(wrongTargetX, avatar.transform.localPosition.y, avatar.transform.localPosition.z);
    basket.transform.localPosition = new Vector3(wrongTargetX, basket.transform.localPosition.y, basket.transform.localPosition.z);

    selected.GetComponent<Image>().color = new Color(0.8f, 1f, 0f, 1f);
    yield return new WaitForSeconds(0.5f);
    selected.GetComponent<Image>().color = new Color(1f, 1f, 1f, 1f);
    SetupOptions(currentOptions);
    yield return StartCoroutine(PlayQuestionAudio());
    isHandlingAnswer = false;
    Utils.SetButtonsEnabled(buttons, true);
  }

  private IEnumerator PlayQuestionAudio()
  {
    string audioName = currentQuestion.row[1];
    AudioClip clip = FindClip(audioName);
    if (clip == null)
    {
      Debug.LogWarning($"OPC_1_Drop: no audio for question audio {audioName}");
      yield break;
    }

    yield return StartCoroutine(LoadAudioR(clip, audioSource));
  }

  private IEnumerator StopAudio()
  {
    audioCompleteTime = Time.time;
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
    if (audioClip == null)
    {
      Debug.LogWarning("LoadAudioR: audioClip is null");
      yield break;
    }

    float len = audioClip.length;
    yield return new WaitForSeconds(1f);

    audioSource.clip = audioClip;
    audioSource.Play();
    if (bird != null)
    {
      bird.GetComponent<Animation>().enabled = true;
      bird.SetActive(false);
      bird.SetActive(true);
    }

    yield return new WaitForSeconds(len);
    yield return StartCoroutine(StopAudio());
    if (bird != null)
      bird.GetComponent<Animation>().enabled = false;
  }

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length == 0) return "";
    return $"{GameName}::{row[0]}";
  }

  private void SetupOptions(string[] options)
  {
    for (int i = 0; i < buttons.Length; i++)
    {
      string opt = options[i];
      var optionTextObj = buttons[i].transform.Find("optionText")?.gameObject;
      var btnText = optionTextObj != null ? optionTextObj.GetComponent<Text>() : null;
      var optionImageObj = buttons[i].transform.Find("optionImage")?.gameObject;
      Sprite optionSprite = string.IsNullOrEmpty(opt)
        ? null
        : Resources.Load<Sprite>($"{imagePathR}/{opt}_b");

      if (optionSprite != null && optionImageObj != null)
      {
        Image optionImage = optionImageObj.GetComponent<Image>();
        if (optionImage != null)
        {
          optionImage.sprite = optionSprite;
          optionImage.color = new Color(optionImage.color.r, optionImage.color.g, optionImage.color.b, 1f);
          optionImageObj.SetActive(true);
          if (optionTextObj != null) optionTextObj.SetActive(false);
          continue;
        }
      }

      if (optionImageObj != null) optionImageObj.SetActive(false);
      if (optionTextObj != null)
      {
        if (btnText != null) btnText.text = opt;
        optionTextObj.SetActive(true);
      }
    }
  }
}
