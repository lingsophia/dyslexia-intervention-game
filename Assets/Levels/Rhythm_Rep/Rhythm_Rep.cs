using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using Newtonsoft.Json;
using TMPro;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine.EventSystems;
using AdaptiveIRT;
using System.Linq;

public class Rhythm_Rep : LevelBehaviour
{
  private const int DifficultyCount = 4;
  private const int ChallengeQuestionCount = 23;
  private const float TargetSuccessProbability = 0.7f;

  public TextMeshProUGUI flagText, qText, countdownText;
  public Transform container;
  public Sprite[] MochiList; // 0 is correct, 1 is wrong
  public Image HammerAnim;
  public Sprite[] AnimSpriteList;
  public GameObject mochiPrefab;
  public Button raycastCatcher;
  public CompleteModal modal;

  private int qNum = 1, correctCount = 0, totalCount = 0, totalLength = 0;
  private float firstMochiTime = 0, mochiTime = 0, totalTime = 0;

  private bool allowInput = false, isWrong = true, isCountDown = false;
  private bool isFreeMode = false;
  private List<Question> questions = new List<Question>();
  private HashSet<string> askedQuestions = new HashSet<string>();
  private Image currentMochi;
  private int mochiCount = 0;
  private List<Image> renderedMochis = new List<Image>();
  private AdaptiveIrtRuntimeBridge adaptiveIrt;
  private int questionCorrectTaps;
  private int questionScoredTaps;
  private float questionStartTime;

  private sealed class Question
  {
    public string pattern;
    public int level;
  }

  private void Awake()
  {
    ConfigureImmediateTapInput();
  }

  private void ConfigureImmediateTapInput()
  {
    if (raycastCatcher == null) return;

    EventTrigger trigger = raycastCatcher.GetComponent<EventTrigger>();
    if (trigger == null) trigger = raycastCatcher.gameObject.AddComponent<EventTrigger>();

    trigger.triggers ??= new List<EventTrigger.Entry>();
    trigger.triggers.RemoveAll(entry => entry.eventID == EventTriggerType.PointerDown);

    EventTrigger.Entry pointerDownEntry = new EventTrigger.Entry
    {
      eventID = EventTriggerType.PointerDown
    };
    pointerDownEntry.callback.AddListener(_ => HandleTap());
    trigger.triggers.Add(pointerDownEntry);

    raycastCatcher.transition = Selectable.Transition.None;
    raycastCatcher.enabled = false;
  }

  protected override void StartGame()
  {
    isFreeMode = LevelManager.Instance.isFreeMode;
    BuildSessionQuestions();
    adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);
    SelectCurrentPattern();

    int count = questions
      .OrderByDescending(question => question.pattern.Length + 1)
      .Take(isFreeMode ? questions.Count : ChallengeQuestionCount)
      .Sum(question => question.pattern.Length + 1);

    SetBackendData(new JObject
    {
      { "completed", false },
      { "maxScore", count },
      { "mode", isFreeMode ? "free" : "challenge" }
    });
    RenderMochi();
    StartCoroutine(PlayRhythm());
  }

  private void BuildSessionQuestions()
  {
    questions.Clear();
    askedQuestions.Clear();
    string[] patterns = JsonConvert.DeserializeObject<string[]>(LoadJson("Rhythm_Rep/Data"));
    if (patterns == null || patterns.Length == 0 || patterns.Length % DifficultyCount != 0)
      throw new System.InvalidOperationException("Rhythm_Rep/Data.json must contain four equally sized difficulty banks.");

    int questionsPerDifficulty = patterns.Length / DifficultyCount;

    for (int level = 1; level <= DifficultyCount; level++)
    {
      List<string> bank = patterns
        .Skip((level - 1) * questionsPerDifficulty)
        .Take(questionsPerDifficulty)
        .ToList();
      foreach (string pattern in bank)
        questions.Add(new Question { pattern = pattern, level = level });
    }

    Shuffle(questions);
  }

  private void Shuffle<T>(IList<T> items)
  {
    for (int i = items.Count - 1; i > 0; i--)
    {
      int randomIndex = Random.Range(0, i + 1);
      (items[i], items[randomIndex]) = (items[randomIndex], items[i]);
    }
  }

  private void RenderMochi()
  {
    renderedMochis.Clear();

    // Clear previous mochi
    foreach (Transform child in container)
      Destroy(child.gameObject);

    totalLength = 0;
    foreach (char c in "0" + questions[CurrentQuestionIndex].pattern)
    {
      GameObject mochi = Instantiate(mochiPrefab, container);

      RectTransform rectTransform = mochi.GetComponent<RectTransform>();
      rectTransform.anchorMin = new Vector2(1, 0.5f);
      rectTransform.anchorMax = new Vector2(1, 0.5f);
      rectTransform.pivot = new Vector2(0, 0.5f);

      totalLength += int.Parse(c.ToString());
      totalCount += 1;

      renderedMochis.Add(mochi.GetComponent<Image>());

      // 240 is the mochi prefab width, 30 is the spacing
      rectTransform.anchoredPosition = new Vector2(totalLength * 270, 0);
    }
  }

  private IEnumerator PlayRhythm()
  {
    isCountDown = true;
    qText.text = isFreeMode
      ? "第 " + qNum.ToString() + " 題"
      : "第 " + qNum.ToString() + " / " + ChallengeQuestionCount + " 題";
    allowInput = false;
    for (int i = 0; i < 4; i++)
    {
      container.parent.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
      container.parent.localPosition = new Vector3(0, container.parent.localPosition.y, container.parent.localPosition.z);

      flagText.text = i == 3 ? "到你啦!" : "第 " + (i + 1).ToString() + " 次";

      for (int j = 0; j < 3; j++)
      {
        countdownText.text = (3 - j).ToString();
        yield return new WaitForSeconds(1f);
      }
      countdownText.text = "";
      isCountDown = false;

      // Allow input after played for 3 times
      if (i == 3)
      {
        mochiCount = 0;
        currentMochi = null;
        mochiTime = 0;
        isWrong = true; // If user click before mochi appear, count as wrong
        allowInput = true;
        questionStartTime = Time.time;
      }

      firstMochiTime = 0;

      // Each beat will be spaced by 0.25 second, so total time is totalLength * 0.25 second
      container.parent.GetComponent<Rigidbody2D>().linearVelocity = new Vector3(-2000, 0, 0);
      yield return new WaitForSeconds(totalLength * 0.25f + 1f);
    }
    NextQuestion();
  }

  private void NextQuestion()
  {
    RecordFreeModeQuestion();
    allowInput = false;
    totalTime += Mathf.Max(0f, Time.time - questionStartTime);
    int currentQuestionIndex = CurrentQuestionIndex;
    Question answeredQuestion = questions[currentQuestionIndex];
    askedQuestions.Add(BuildAdaptiveItemId(
      new[] { answeredQuestion.level.ToString(), answeredQuestion.pattern }));
    if (adaptiveIrt != null)
    {
      bool correctPattern = questionScoredTaps > 0
        && (float)questionCorrectTaps / questionScoredTaps >= 0.5f;
      adaptiveIrt.RecordResponse(
        BuildAdaptiveItemId(new[] { answeredQuestion.level.ToString(), answeredQuestion.pattern }),
        correctPattern ? 1 : -1,
        Mathf.Max(0f, Time.time - questionStartTime),
        GameName);
    }
    qNum += 1;
    if (!isFreeMode && qNum > ChallengeQuestionCount)
    {
      modal.ShowText((float)correctCount / totalCount);
      SetBackendData(new JObject
      {
        { "completed", true },
        { "totalScore", correctCount },
        { "maxScore", totalCount },
        { "totalTime", totalTime }
      });
      SendBackendData(!isFreeMode);
      return;
    }
    if (isFreeMode && askedQuestions.Count == questions.Count)
    {
      askedQuestions.Clear();
      Shuffle(questions);
    }
    SelectCurrentPattern();
    RenderMochi();
    StartCoroutine(PlayRhythm());
  }


  public void Triggered(Trigger trigger, Transform other)
  {
    trigger.GetComponent<AudioSource>().Play();
    firstMochiTime = firstMochiTime == 0 ? Time.time : firstMochiTime;
    mochiTime = Time.time;
    if (!allowInput) return;
    // Store the mochi being hit, allow when user click to change image
    currentMochi = other.GetComponent<Image>();
    isWrong = false; // Only First click will be count is not wrong
    mochiCount += 1;
  }

  public void FailedTriggered(Transform other)
  {
    if (!allowInput) return;
    if (currentMochi == other.GetComponent<Image>()) currentMochi = null;
    if (other.GetComponent<Image>().sprite == MochiList[0]) return;
    other.GetComponent<Image>().sprite = MochiList[1];
  }

  public void OnClicked()
  {
    HandleTap();
  }

  private void HandleTap()
  {
    if (isCountDown) return;
    float correctChoice = firstMochiTime == 0 ? -1 : Mathf.Round((mochiTime - firstMochiTime) * 4) / 4;
    float responseTime = Time.time - mochiTime;
    string order = "", accumOrder = "";
    int accum = 0;

    foreach (char c in "0" + questions[CurrentQuestionIndex].pattern)
    {
      accum += int.Parse(c.ToString());
      order += c + ",";
      accumOrder += accum.ToString() + ",";
    }
    order = order.Substring(0, order.Length - 1);
    accumOrder = accumOrder.Substring(0, accumOrder.Length - 1);

    JObject result = new JObject
    {
      { "time", responseTime },
      { "correctChoice", correctChoice },
      { "userChoice", correctChoice + responseTime},
      { "qNum", qNum },
      { "order", $"{order}|{accumOrder}" },
      { "isPractice", allowInput ? "Q" : "P" },
      { "score", 0 }
    };

    if (!allowInput)
    {
      AddBackendResult(result, false);
      return;
    }

    questionScoredTaps += 1;
    if (isWrong)
    {
      // If user click the mochi before it reach the line, count as wrong
      if (mochiCount < renderedMochis.Count) // Ignore Last mochi, which is the end line
        renderedMochis[mochiCount].sprite = MochiList[1];
    }
    else if (currentMochi != null && currentMochi.sprite != MochiList[1])
    {
      currentMochi.sprite = MochiList[0];
      correctCount += 1;
      questionCorrectTaps += 1;
      result["score"] = 1;
      currentMochi = null;
    }

    isWrong = true; // Only first click will be count is not wrong, change back to true after click
    AddBackendResult(result, false);

    // Play hammer animation
    HammerAnim.GetComponent<Animation>().Play();
    StartCoroutine(ChangeSprite());
  }

  private void SelectCurrentPattern()
  {
    int currentQuestionIndex = CurrentQuestionIndex;
    Question fallbackQuestion = questions.FirstOrDefault(
      question => !askedQuestions.Contains(BuildAdaptiveItemId(
        new[] { question.level.ToString(), question.pattern })));

    if (fallbackQuestion == null)
      throw new System.InvalidOperationException("Rhythm_Rep has no unanswered question to select.");

    if (adaptiveIrt == null)
    {
      MoveQuestionToCurrent(fallbackQuestion, currentQuestionIndex);
      questionCorrectTaps = 0;
      questionScoredTaps = 0;
      return;
    }

    float bestDistance = float.MaxValue;
    int selectedLevel = fallbackQuestion.level;
    Question selectedQuestion = fallbackQuestion;
    for (int level = 1; level <= DifficultyCount; level++)
    {
      string[][] levelRows = GetUnaskedRows(level);
      if (levelRows.Length == 0) continue;

      AdaptiveItemDecision decision = adaptiveIrt.ApplyToRows(
        GameName,
        level,
        0,
        levelRows.Length,
        levelRows,
        BuildAdaptiveItemId,
        GameName);
      if (decision == null || string.IsNullOrEmpty(decision.itemId)) continue;

      Question candidateQuestion = questions.FirstOrDefault(
        question => BuildAdaptiveItemId(new[] { question.level.ToString(), question.pattern }) == decision.itemId);
      if (candidateQuestion == null) continue;

      float distance = Mathf.Abs(decision.predictedSuccess - TargetSuccessProbability);
      if (distance < bestDistance)
      {
        bestDistance = distance;
        selectedLevel = level;
        selectedQuestion = candidateQuestion;
      }
    }

    string[][] selectedRows = GetUnaskedRows(selectedLevel);
    AdaptiveItemDecision selectedDecision = adaptiveIrt.ApplyToRows(
      GameName,
      selectedLevel,
      0,
      selectedRows.Length,
      selectedRows,
      BuildAdaptiveItemId,
      GameName);
    if (selectedDecision != null && !string.IsNullOrEmpty(selectedDecision.itemId))
    {
      Question adaptiveQuestion = questions.FirstOrDefault(
        question => BuildAdaptiveItemId(new[] { question.level.ToString(), question.pattern }) == selectedDecision.itemId);
      if (adaptiveQuestion != null)
        selectedQuestion = adaptiveQuestion;
    }
    MoveQuestionToCurrent(selectedQuestion, currentQuestionIndex);

    questionCorrectTaps = 0;
    questionScoredTaps = 0;
  }

  private string[][] GetUnaskedRows(int level)
  {
    return questions
      .Where(question => question.level == level && !askedQuestions.Contains(
        BuildAdaptiveItemId(new[] { question.level.ToString(), question.pattern })))
      .Select(question => new[] { question.level.ToString(), question.pattern })
      .ToArray();
  }

  private void MoveQuestionToCurrent(Question question, int currentQuestionIndex)
  {
    if (question == null) return;
    int selectedQuestionIndex = questions.IndexOf(question);
    if (selectedQuestionIndex >= 0 && selectedQuestionIndex != currentQuestionIndex)
      (questions[currentQuestionIndex], questions[selectedQuestionIndex]) = (questions[selectedQuestionIndex], questions[currentQuestionIndex]);
  }

  private int CurrentQuestionIndex => isFreeMode ? (qNum - 1) % questions.Count : qNum - 1;

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length < 2 || string.IsNullOrEmpty(row[1])) return "";
    int accumulated = 0;
    List<string> order = new List<string>();
    List<string> cumulative = new List<string> { "0" };
    foreach (char value in row[1])
    {
      int interval = value - '0';
      accumulated += interval;
      order.Add(interval.ToString());
      cumulative.Add(accumulated.ToString());
    }
    return $"{GameName}::L{row[0]}::{string.Join(",", order)}|{string.Join(",", cumulative)}";
  }

  // Unity bug, animation clip cannot change sprite
  private IEnumerator ChangeSprite()
  {
    yield return new WaitForSeconds(0.02f);
    HammerAnim.sprite = AnimSpriteList[1];
    yield return new WaitForSeconds(0.06f);
    HammerAnim.sprite = AnimSpriteList[0];
  }
}
