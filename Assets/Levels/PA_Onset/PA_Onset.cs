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

public class PA_Onset : LevelBehaviour
{
  private const int DifficultyCount = 10;
  private const int ChallengeQuestionCount = 23;
  private const float TargetSuccessProbability = 0.7f;

  public AudioSource audioSource;
  public TextMeshProUGUI qNumText;
  public int totalScore = 0;
  public float totalTime = 0;
  public GameObject feedback;
  public Panel panel;
  private int qNum = 0;
  private int AnsIdx;
  public GameObject btn_1, btn_2;
  private List<Question> questions = new List<Question>();
  private HashSet<string> askedQuestions = new HashSet<string>();
  private Question currentQuestion;
  private bool isFreeMode;
  public GameObject microphoneRedIcon, arm1, arm2, answerTitle;
  public CompleteModal modal;

  // Level Settings
  private List<AudioClip> clips = new List<AudioClip>();
  private List<AudioClip> clipsSeparated = new List<AudioClip>();
  private float[] clipTime = new float[] { }; // to store clip durations per level
  private string soundPathR = "";
  private string sepPathR = "";
  private string imagePathR = "";
  private int lvl = 1;
  private AdaptiveIrtRuntimeBridge adaptiveIrt;
  private bool isHandlingAnswer = false;

  // Backend Answer Data
  private float start_timer = 0f;
  private float audioCompleteTime;
  private string gameName = "PA_Onset";

  private sealed class Question
  {
    public string[] row;
    public int level;
  }


  protected override void Start()
  {
    base.Start();
    audioSource = gameObject.AddComponent<AudioSource>();

    lvl = (LevelManager.Instance != null && LevelManager.Instance.level > 0) ? LevelManager.Instance.level + 1 : 1;

    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "PA_Onset";

    var found1 = new List<AudioClip>();
    var found2 = new List<AudioClip>();
    soundPathR = $"{gameName}/audio";
    sepPathR = $"{gameName}/separate";
    found1.AddRange(Resources.LoadAll<AudioClip>(soundPathR));
    found2.AddRange(Resources.LoadAll<AudioClip>(sepPathR));

    var distinctClips1 = found1.Where(c => c != null).GroupBy(c => c.name).Select(g => g.First()).ToList();
    var distinctClips2 = found2.Where(c => c != null).GroupBy(c => c.name).Select(g => g.First()).ToList();

    foreach (var clip in distinctClips1)
      clips.Add(clip);
    foreach (var clip in distinctClips2)
      clipsSeparated.Add(clip);
  }

  protected override void StartGame()
  {
    Debug.Log("PA_Onset StartGame");
    isFreeMode = LevelManager.Instance.isFreeMode;
    SetBackendData(new JObject
    {
      { "completed", false },
      { "mode", isFreeMode ? "free" : "challenge" }
    });
    StartCoroutine(InitAndStart());
  }

  private IEnumerator InitAndStart()
  {
    string json = LoadJson($"{gameName}/Data");
    string[][] rows = JsonConvert.DeserializeObject<string[][]>(json);
    if (rows == null
      || rows.Length == 0
      || rows.Length % DifficultyCount != 0
      || rows.Any(row => row == null || row.Length < 6))
      throw new System.InvalidOperationException($"{gameName}/Data.json must contain ten equally sized level banks.");

    questions.Clear();
    askedQuestions.Clear();
    // Data.json concatenates the original L1-L10 banks, preserving each row's IRT level by position.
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

    if (LevelManager.Instance.level >= 0) adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);
    start_timer = Time.time;

    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, false);
    btn_1.SetActive(true);
    btn_2.SetActive(true);
    SetBackendData(new JObject
    {
      { "maxScore", isFreeMode ? questions.Count : ChallengeQuestionCount }
    });
    StartCoroutine(updateQuestion());
    yield return null;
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
    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, false);
    if (questions.Count == 0)
    {
      Debug.Log("No more questions or no questions loaded.");
      yield break;
    }
    if (!isFreeMode && qNum >= ChallengeQuestionCount)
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
      // Start a fresh free-play pass only after every question in the combined bank was used.
      askedQuestions.Clear();
      Shuffle(questions);
    }
    SelectCurrentQuestion();
    lvl = currentQuestion.level;
    UpdateLevelImages();
    yield return new WaitForSeconds(1f);
    string[] row = currentQuestion.row;

    btn_1.transform.Find("ButtonText").GetComponent<TextMeshProUGUI>().text = row[2];
    btn_2.transform.Find("ButtonText").GetComponent<TextMeshProUGUI>().text = row[4];


    qNumText.text = isFreeMode
      ? $"第 {askedQuestions.Count + 1} / {questions.Count} 題"
      : $"第 {qNum + 1} / {ChallengeQuestionCount} 題";
    qNumText.gameObject.SetActive(true);
    AudioClip clipToPlay = null;
    string audioName = row[1];
    if (!string.IsNullOrEmpty(audioName))
    {
      AnsIdx = clips.FindIndex(c => c != null && c.name == audioName);
      if (AnsIdx >= 0) clipToPlay = clips[AnsIdx];
    }
    Debug.Log($"PA_Onset: updateQuestion qNum={qNum}, audioName={audioName}, AnsIdx={AnsIdx}, clipToPlay={(clipToPlay != null ? clipToPlay.name : "null")}");

    yield return StartCoroutine(LoadAudioR(clipToPlay, 0f, audioSource, true, null, 1, 0));

    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, true);

    start_timer = Time.time;
  }

  private void UpdateLevelImages()
  {
    var listOfColors = new List<string> { "Purple", "Yellow", "Green", "Blue", "Pink" };
    string colorSelected = listOfColors[(lvl - 1) % listOfColors.Count];
    string body = lvl <= 4 ? $"{colorSelected} Bear Body" : $"{colorSelected} Rabbit Body";
    setImage(btn_1, body);
    setImage(btn_2, body);
    setImage(arm1, $"{colorSelected} Arm 1");
    setImage(arm2, $"{colorSelected} Arm 1");
  }

  private void SelectCurrentQuestion()
  {
    Question fallbackQuestion = questions.FirstOrDefault(
      question => !askedQuestions.Contains(BuildAdaptiveItemId(question.row, question.level)));
    if (fallbackQuestion == null)
      throw new System.InvalidOperationException($"{gameName} has no unanswered question to select.");

    if (adaptiveIrt == null)
    {
      currentQuestion = fallbackQuestion;
      return;
    }

    // The bridge searches one level at a time; compare each level's best item against the target probability.
    float bestDistance = float.MaxValue;
    int selectedLevel = fallbackQuestion.level;
    string selectedItemId = BuildAdaptiveItemId(fallbackQuestion.row, fallbackQuestion.level);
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
        row => BuildAdaptiveItemId(row, level),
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

    // Restore the chosen level in the bridge so the response updates the right adaptive history.
    string[][] selectedRows = GetUnaskedRows(selectedLevel);
    AdaptiveItemDecision selectedDecision = adaptiveIrt.ApplyToRows(
      gameName,
      selectedLevel,
      0,
      selectedRows.Length,
      selectedRows,
      row => BuildAdaptiveItemId(row, selectedLevel),
      GameName);
    if (selectedDecision != null && !string.IsNullOrEmpty(selectedDecision.itemId))
      selectedItemId = selectedDecision.itemId;

    currentQuestion = questions.FirstOrDefault(
      question => BuildAdaptiveItemId(question.row, question.level) == selectedItemId)
      ?? fallbackQuestion;
  }

  private string[][] GetUnaskedRows(int level)
  {
    return questions
      .Where(question =>
        question.level == level &&
        !askedQuestions.Contains(BuildAdaptiveItemId(question.row, question.level)))
      .Select(question => question.row)
      .ToArray();
  }

  public void setImage(GameObject go, string imgName)
  {
    imagePathR = $"{gameName}/BearAndRabbit";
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
    StartCoroutine(HandleAnswerAndProceed(selectedBtn));
  }

  private IEnumerator HandleAnswerAndProceed(string selectedBtn)
  {
    if (currentQuestion == null || (!isFreeMode && qNum >= ChallengeQuestionCount))
    {
      isHandlingAnswer = false;
      yield break;
    }

    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, false);

    string[] row = currentQuestion.row;
    string selectedOptName = selectedBtn == "btn_1" ? row[3] : row[5];
    string correctOptName = row[1];

    feedback.SetActive(true);
    feedback.GetComponent<Feedback>().Show(selectedOptName == correctOptName);
    totalScore += (selectedOptName == correctOptName) ? 1 : 0;



    float time = Time.time - start_timer;
    totalTime += time;

    AddBackendResult(new JObject
        {
        { "userChoice", selectedOptName },
        { "correctChoice", correctOptName },
        { "score", (selectedOptName == correctOptName) ? 1 : 0 },
        { "time", time },
        { "question", string.Join("|", row) },
        });

    yield return new WaitForSeconds(1.5f);
    int[] playIndices = new[] { 1, 3, 5 };
    // Wait for the audio sequence to finish before proceeding
    answerTitle.SetActive(true);
    yield return StartCoroutine(PlayAudioSequence(row, playIndices));
    answerTitle.SetActive(false);

    string itemId = BuildAdaptiveItemId(row, currentQuestion.level);
    askedQuestions.Add(itemId);
    if (adaptiveIrt != null)
      adaptiveIrt.RecordResponse(itemId, selectedOptName == correctOptName ? 1 : -1, time, GameName);
    qNum++;

    isHandlingAnswer = false;
    StartCoroutine(updateQuestion());
  }

  private IEnumerator PlayAudioSequence(string[] currentQuestion, int[] playIndices)
  {
    int playCount = 0;
    foreach (var idx in playIndices)
    {
      AudioClip clipToPlay = null;
      string audioName = (currentQuestion != null && currentQuestion.Length > idx) ? currentQuestion[idx] : null;
      if (!string.IsNullOrEmpty(audioName))
      {
        // AnsIdx = clipsSeparated.FindIndex(c => c != null && c.name == audioName);
        // if (AnsIdx >= 0) clipToPlay = clipsSeparated[AnsIdx];
        if (playCount > 0)
        {
          AnsIdx = clipsSeparated.FindIndex(c => c != null && c.name == audioName);
          if (AnsIdx >= 0) clipToPlay = clipsSeparated[AnsIdx];
        }
        else
        {
          AnsIdx = clips.FindIndex(c => c != null && c.name == audioName);
          if (AnsIdx >= 0) clipToPlay = clips[AnsIdx];
        }
      }

      if (clipToPlay == null)
      {
        break;
      }

      yield return new WaitForSeconds(1f);
      yield return StartCoroutine(LoadAudioR(clipToPlay, 0f, audioSource, true, null, 1, playCount));
      playCount++;
    }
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

  public IEnumerator LoadAudioR(AudioClip audioClip, float waitTimePrePost, AudioSource audioSource, bool playNow = true, System.Action<AudioClip> callback = null, int verbose = 1, int playCount = -1)
  {
    if (audioClip == null)
    {
      Debug.LogWarning("LoadAudioR: audioClip is null");
      yield break;
    }

    float audioClipLength = audioClip.length;
    if (LevelManager.Instance != null)
    {
      int lvlIndex = LevelManager.Instance.level;
      if (clipTime != null && lvlIndex >= 0 && lvlIndex < clipTime.Length)
      {
        clipTime[lvlIndex] = audioClipLength;
      }
    }

    if (playNow)
    {
      if (verbose > 0) Debug.Log($"PlayClip | Total wait: {audioClipLength + waitTimePrePost * 2}, audioClipLength: {audioClipLength}, waitTimePrePost: {waitTimePrePost}");

      if (playCount == 0)
      {
        microphoneRedIcon?.SetActive(true);
      }
      else if (playCount == 1)
      {
        arm1.GetComponent<Animation>().enabled = true;
      }
      else if (playCount == 2)
      {
        arm2.GetComponent<Animation>().enabled = true;
      }
    }

    if (waitTimePrePost > 0f) yield return new WaitForSeconds(waitTimePrePost);
    audioSource.clip = audioClip;
    audioSource.Play();
    // Animate slider(s) over the duration of the audio instead of a single WaitForSeconds
    yield return new WaitForSeconds(audioClipLength);
    yield return StartCoroutine(StopAudio());
    if (waitTimePrePost > 0f) yield return new WaitForSeconds(waitTimePrePost);

    // restore previous active states
    if (playCount == 0)
    {
      microphoneRedIcon?.SetActive(false);
    }
    else if (playCount == 1)
    {
      if (arm1 != null)
      {
        arm1.GetComponent<Animation>().enabled = false;
        arm1.transform.localRotation = Quaternion.Euler(0, 0, 0);
      }
    }
    else if (playCount == 2)
    {
      if (arm2 != null)
      {
        arm2.GetComponent<Animation>().enabled = false;
        arm2.transform.localRotation = Quaternion.Euler(0, 0, 0);
      }
    }
  }
  private string BuildAdaptiveItemId(string[] row, int level)
  {
    if (row == null) return "";
    return $"{GameName}::L{level}::{row[1]}::{row[3]}::{row[5]}";
  }
}
