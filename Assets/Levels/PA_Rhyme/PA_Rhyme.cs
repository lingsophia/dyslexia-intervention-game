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

public class PA_Rhyme : LevelBehaviour
{
  private const int ChallengeQuestionCount = 23;
  private const int DifficultyCount = 7;
  private const float TargetSuccessProbability = 0.7f;
  private static readonly int[] QuestionsPerLevel = { 10, 12, 12, 28, 12, 16, 14 };

  public AudioSource audioSource;
  public TextMeshProUGUI qNumText;
  public int totalScore = 0;
  public float totalTime = 0;
  public GameObject feedback;
  public CompleteModal modal;
  public Panel panel;
  private int qNum = 0;
  private int AnsIdx;
  public GameObject btn_1, btn_2, onset1, vowel1, offset1, onset2, vowel2, offset2, answerTitle;
  private string slotSelection;
  private List<Question> questions = new List<Question>();
  private HashSet<string> askedQuestions = new HashSet<string>();
  private Question currentQuestion;
  private bool isFreeMode;
  public GameObject microphoneIcon, microphoneRedIcon, slider1, slider2, playButtonGlow, pauseButtonGlow;

  // Level Settings
  private List<AudioClip> clips = new List<AudioClip>();
  private float[] clipTime = new float[] { }; // to store clip durations per level
  private string soundPathR = "";
  private string imagePathR = "";
  private int lvl = 1;
  private string questionPathR = "";

  // Backend Answer Data
  private float start_timer = 0f;
  private float audioCompleteTime;

  public int attempt = 0;
  private string gameName = "PA_Rhyme";
  private AdaptiveIrtRuntimeBridge adaptiveIrt;

  private bool isHandlingAnswer = false;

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

    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "PA_Rhyme";

    var found = new List<AudioClip>();
    soundPathR = $"{gameName}/audio";
    found.AddRange(Resources.LoadAll<AudioClip>(soundPathR));

    var distinctClips = found.Where(c => c != null).GroupBy(c => c.name).Select(g => g.First()).ToList();

    foreach (var clip in distinctClips)
      clips.Add(clip);
  }

  protected override void StartGame()
  {
    Debug.Log("PA_Rhyme StartGame");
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
    yield return LevelManager.Instance.getAttempt();
    attempt = LevelManager.Instance.attempt + 1;
    string order = attempt % 2 == 0 ? "orderBA" : "orderAB";
    questionPathR = $"{gameName}/{order}/Data";

    string json = LoadJson(questionPathR);
    if (string.IsNullOrEmpty(json))
      throw new System.InvalidOperationException($"Unable to load question data from Resources/{questionPathR}.json.");

    string[][] rows = JsonConvert.DeserializeObject<string[][]>(json);
    int expectedQuestionCount = QuestionsPerLevel.Sum();
    if (rows == null
      || rows.Length != expectedQuestionCount
      || rows.Any(row => row == null || row.Length < 12))
      throw new System.InvalidOperationException($"{questionPathR}.json must contain {expectedQuestionCount} questions across seven level banks.");

    questions.Clear();
    askedQuestions.Clear();
    // Each combined order file concatenates the original L1-L7 banks, which have different sizes.
    int rowIndex = 0;
    for (int level = 1; level <= DifficultyCount; level++)
    {
      for (int i = 0; i < QuestionsPerLevel[level - 1]; i++)
      {
        questions.Add(new Question
        {
          row = rows[rowIndex++],
          level = level
        });
      }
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

  // Randomize fallback order; when available, IRT still chooses the next question.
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
      // Start a new free-play pass only after all questions from this order have been presented.
      askedQuestions.Clear();
      Shuffle(questions);
    }
    SelectCurrentQuestion();
    lvl = currentQuestion.level;
    yield return new WaitForSeconds(1f);
    string[] row = currentQuestion.row;
    slotSelection = (row[1] != row[6]) ? "onset" : (row[2] != row[7]) ? "vowel" : "offset";

    if (slotSelection == "onset")
    {
      setImage(onset1, $"onset_{row[1]}");
      setImage(onset2, $"onset_{row[6]}");
    }
    else if (slotSelection == "vowel")
    {
      setImage(vowel1, $"vowel_{row[2]}");
      setImage(vowel2, $"vowel_{row[7]}");
    }
    else if (slotSelection == "offset")
    {
      setImage(offset1, $"offset_{row[3]}");
      setImage(offset2, $"offset_{row[8]}");
    }

    qNumText.text = isFreeMode
      ? $"第 {askedQuestions.Count + 1} / {questions.Count} 題"
      : $"第 {qNum + 1} / {ChallengeQuestionCount} 題";
    qNumText.gameObject.SetActive(true);

    int[] playIndices = new[] { 0, 5, 10 };
    yield return StartCoroutine(PlayAudioSequence(row, playIndices));

    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, true);

    start_timer = Time.time;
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

    // Compare the best remaining candidate in each level because the bridge selects within one level per call.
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

    // Reapply for the selected level so the response is recorded against the correct adaptive history.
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
    imagePathR = $"{gameName}/Images";
    Sprite imgSprite = Resources.Load<Sprite>($"{imagePathR}/{imgName}");
    // The data uses "eo", while the existing sprite is named using the "oe" spelling.
    if (imgSprite == null && imgName == "vowel_eo")
      imgSprite = Resources.Load<Sprite>($"{imagePathR}/vowel_oe");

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
      // Image img = go.GetComponent<Image>();
      // if (img != null)
      //   img.sprite = null;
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
    string selectedOptName = selectedBtn == "btn_1" ? row[5] : row[10];
    string correctOptName = row[11];

    feedback.SetActive(true);
    feedback.GetComponent<Feedback>().Show(selectedOptName == correctOptName);
    totalScore += (selectedOptName == correctOptName) ? 1 : 0;

    var groups = new GameObject[][] {
            new GameObject[] { onset1, vowel1, offset1 },
            new GameObject[] { onset2, vowel2, offset2 }
        };
    int selectedIdx = slotSelection == "onset" ? 0 : slotSelection == "vowel" ? 1 : 2;
    // Show the coda with the vowel so the learner sees the complete rhyme (e.g. eoi vs. ui).
    // bool showRhymeEnding = slotSelection == "vowel";

    foreach (var group in groups)
    {
      if (group == null) continue;
      for (int i = 0; i < group.Length; i++)
      {
        var go = group[i];
        if (go == null) continue;
        go.SetActive(i == selectedIdx);
      }
    }

    float time = Time.time - start_timer;
    totalTime += time;

    yield return new WaitForSeconds(1.5f);

    int[] playIndices = new[] { 0, 5, 10 };
    answerTitle.SetActive(true);
    yield return StartCoroutine(PlayAudioSequence(row, playIndices));
    answerTitle.SetActive(false);

    AddBackendResult(new JObject
        {
        { "userChoice", selectedOptName },
        { "correctChoice", correctOptName },
        { "score", selectedOptName == correctOptName ? 1 : 0 },
        { "time", time },
        { "question", string.Join("|", row) },
        });

    string itemId = BuildAdaptiveItemId(row, currentQuestion.level);
    askedQuestions.Add(itemId);
    if (adaptiveIrt != null)
      adaptiveIrt.RecordResponse(itemId, selectedOptName == correctOptName ? 1 : -1, time, GameName);
    qNum++;

    foreach (var go in new GameObject[] { onset1, vowel1, offset1, onset2, vowel2, offset2 } ?? Enumerable.Empty<GameObject>())
      go?.SetActive(false);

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
        AnsIdx = clips.FindIndex(c => c != null && c.name == audioName);
        if (AnsIdx >= 0) clipToPlay = clips[AnsIdx];
      }

      if (clipToPlay == null)
      {
        Debug.LogWarning($"PA_Rhyme: no audio clips loaded for question index {idx} (slot: {slotSelection})");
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

      Vector3 slider1Start = Vector3.zero;
      Vector3 slider1End = Vector3.zero;
      bool useSlider1 = false;
      Vector3 slider2Start = Vector3.zero;
      Vector3 slider2End = Vector3.zero;
      bool useSlider2 = false;

      if (playCount == 0)
      {
        microphoneRedIcon?.SetActive(true);
        playButtonGlow?.SetActive(true);
        pauseButtonGlow?.SetActive(false);
      }
      else if (playCount == 1)
      {
        if (slider1 != null)
        {
          var t = slider1.transform.localPosition;
          slider1Start = new Vector3(-280f, t.y, t.z);
          slider1End = new Vector3(280f, t.y, t.z);
          slider1.transform.localPosition = slider1Start;
          slider1.SetActive(true);
          useSlider1 = true;
        }
      }
      else if (playCount == 2)
      {
        if (slider2 != null)
        {
          var t2 = slider2.transform.localPosition;
          slider2Start = new Vector3(-280f, t2.y, t2.z);
          slider2End = new Vector3(280f, t2.y, t2.z);
          slider2.transform.localPosition = slider2Start;
          slider2.SetActive(true);
          useSlider2 = true;
        }
      }

      if (waitTimePrePost > 0f) yield return new WaitForSeconds(waitTimePrePost);
      audioSource.clip = audioClip;
      audioSource.Play();
      // Animate slider(s) over the duration of the audio instead of a single WaitForSeconds
      if ((useSlider1 && slider1 != null) || (useSlider2 && slider2 != null))
      {
        float elapsed = 0f;
        while (elapsed < audioClipLength)
        {
          float t = Mathf.Clamp01(elapsed / audioClipLength);
          if (useSlider1 && slider1 != null)
            slider1.transform.localPosition = Vector3.Lerp(slider1Start, slider1End, t);
          if (useSlider2 && slider2 != null)
            slider2.transform.localPosition = Vector3.Lerp(slider2Start, slider2End, t);
          elapsed += Time.deltaTime;
          yield return null;
        }
        // ensure final positions
        if (useSlider1 && slider1 != null) slider1.transform.localPosition = slider1End;
        if (useSlider2 && slider2 != null) slider2.transform.localPosition = slider2End;
      }
      else
      {
        yield return new WaitForSeconds(audioClipLength);
      }
      yield return StartCoroutine(StopAudio());
      if (waitTimePrePost > 0f) yield return new WaitForSeconds(waitTimePrePost);

      // restore previous active states
      if (playCount == 0)
      {
        microphoneRedIcon?.SetActive(false);
        playButtonGlow?.SetActive(false);
        pauseButtonGlow?.SetActive(true);
      }
      else if (playCount == 1)
      {
        if (slider1 != null)
        {
          slider1.SetActive(false);
          slider1.transform.localPosition = slider1Start;
        }
      }
      else if (playCount == 2)
      {
        if (slider2 != null)
        {
          slider2.SetActive(false);
          slider2.transform.localPosition = slider2Start;
        }
      }
    }
    else
    {
      callback?.Invoke(audioClip);
    }
  }
  private string BuildAdaptiveItemId(string[] row, int level)
  {
    if (row == null) return "";
    return $"{GameName}::L{level}::{row[0]}::{row[5]}::{row[10]}";
  }
}
